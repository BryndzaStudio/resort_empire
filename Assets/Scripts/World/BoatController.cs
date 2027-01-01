using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// BRYN-20: Hostia medzi palubou a ostrovom prejdú cez PierStart a PierEnd.
[RequireComponent(typeof(BoatMotion))]
public class BoatController : MonoBehaviour
{
    [Header("Hostia")]
    [SerializeField] private GuestController guestPrefab;
    [SerializeField] private Sprite[] guestSprites;
    [SerializeField] private Sprite[] vipSprites;
    public Sprite VipPortrait(int index) =>
        vipSprites != null && index >= 0 && index < vipSprites.Length ? vipSprites[index] : null;
    [Range(1, 3)][SerializeField] private int arrivingGuests = 2;   // koľko hostí vystúpi z lode (mimo vlny; počas vlny určuje WaveManager)
    [Range(1, 3)][SerializeField] private int departingGuests = 2;  // decorative guests in non-wave mode only
    [SerializeField] private float guestInterval = 0.8f;   // odstup medzi hosťami (s)
    [SerializeField] private float guestSpeed = 2f;        // rýchlosť chôdze po móle

    [Header("Loď")]
    [SerializeField] private float dockPause = 1f;         // pauza pri móle (po zastavení, medzi príchodom a odchodom, po nastúpení)
    [SerializeField] private float cycleInterval = 10f;    // pauza po odplávaní, kým sa cyklus zopakuje
    // BRYN-49: true = loď čaká mimo záberu na WaveEvents.StartWaveRequested a prebehne jeden cyklus.
    // false = správa sa ako predtým (cyklus sa spustí sám a opakuje).
    [SerializeField] private bool startOnWaveRequest = true;

    [Header("Mólo")]
    [SerializeField] private Transform pierStart;
    [SerializeField] private Transform pierEnd;

    private BoatMotion motion;
    private VipVisitController vipVisit;
    public VipGuest? VipPassenger { get; private set; }
    private Sprite[] Passengers => motion.Vip ? vipSprites : guestSprites;
    private bool ready;
    private bool running;
    // BRYN-52: ďalšia vlna bola spustená, kým loď ešte odchádzala z predošlej. Loď ju odplaví hneď potom.
    private bool waveQueued;
    // BRYN-85: loď čaká pri móle, kým nie sú všetci hostia vybavení. Potom nastúpia nespokojní a loď odpláva.
    private bool departureRequested;
    private readonly List<DepartingGuest> unhappyGuests = new List<DepartingGuest>();
    private readonly List<GuestController> leavingGuests = new List<GuestController>();
    // Hostia na móle. Po príchode pokračujú k budovám bez toho, aby blokovali loď.
    private readonly List<GuestController> guests = new List<GuestController>();

    private void Start()
    {
        motion = GetComponent<BoatMotion>();
        if (pierStart == null || pierEnd == null || guestPrefab == null)
        {
            Debug.LogWarning("BoatController: Chýba mólo alebo prefab hosťa.");
            gameObject.SetActive(false);
            return;
        }

        motion.Prepare(FlatPosition(pierStart), FlatPosition(pierEnd));
        vipVisit = gameObject.AddComponent<VipVisitController>();
        vipVisit.Initialize(this, guestPrefab, FlatPosition(pierEnd), guestSpeed);
        ready = true;

        if (startOnWaveRequest) TryStartTrips();
        else StartCoroutine(Run());
    }

    // Pri opätovnom zapnutí lode sa cyklus spustí znova (pri prvom zapnutí to robí Start).
    // V režime vlny sa len prihlásime na udalosť a loď čaká mimo záberu.
    private void OnEnable()
    {
        if (startOnWaveRequest)
        {
            WaveEvents.StartWaveRequested += OnStartWaveRequested;
        }
        else if (ready)
        {
            StartCoroutine(Run());
        }
    }

    // Pri vypnutí alebo zničení lode zastavíme všetky coroutines a odhlásime sa z udalosti (je statická).
    private void OnDisable()
    {
        WaveEvents.StartWaveRequested -= OnStartWaveRequested;
        StopAllCoroutines();
        if (ready && motion != null) motion.Hide();
#if UNITY_EDITOR
        if (hiddenButton != null) hiddenButton.SetInteractable(true);
        previewIndex = -1;
#endif
        running = false;
        waveQueued = false;
        departureRequested = false;
        IsDeparting = false;
        unhappyGuests.Clear();
        foreach (GuestController guest in leavingGuests)
            if (guest != null) Destroy(guest.gameObject);
        leavingGuests.Clear();
        // Only pier travellers belong to this animation; arrived guests belong to GuestManager.
        foreach (GuestController guest in guests)
            if (guest != null && !guest.HasFinishedPierJourney) Destroy(guest.gameObject);
        guests.Clear();
    }

    // BRYN-49/94: handler kliknutia. Nič ťažké: len spustí cyklus, prvý pohyb lode sa vykoná hneď.
    private void OnStartWaveRequested()
    {
#if UNITY_EDITOR
        EndPreview();
#endif
        // Freeze the passenger list at wave start, before the boat starts sailing.
        // Accepting an invitation while it is underway reserves the next trip.
        VipInvitation vip = GameManager.Instance?.CurrentState?.vip;
        VipPassenger = vip != null && vip.decision == VipDecision.Accepted && !vip.arrived
            ? vip.guest : (VipGuest?)null;
        waveQueued = true;
        TryStartTrips();
    }

    // Kým je true, nespokojní hostia nastupujú alebo loď odpláva. WaveManager s vyhodnotením vlny čaká.
    public bool IsDeparting { get; private set; }

    // BRYN-85: všetci hostia sú vybavení (volá WaveManager): nastúpia nespokojní a loď odpláva.
    public void StartDeparture(List<DepartingGuest> unhappy)
    {
        if (!isActiveAndEnabled || !running) return;
        unhappyGuests.Clear();
        unhappyGuests.AddRange(unhappy);
        departureRequested = true;
        IsDeparting = true;
    }

    private void TryStartTrips()
    {
        if (!ready || running || !waveQueued) return;
        running = true;
        StartCoroutine(WaveRoutine());
    }

    // Jedna vlna: loď privezie hostí, čaká pri móle, kým nie sú vybavení, vezme nespokojných a odpláva.
    private IEnumerator WaveRoutine()
    {
        while (waveQueued)
        {
            waveQueued = false;
            departureRequested = false;
            PrepareWaveBoat();

            int count = arrivingGuests;
            float interval = guestInterval;

            if (WaveManager.Instance != null)
            {
                count = WaveManager.Instance.GuestsPerWave;
                interval = WaveManager.Instance.ArrivalInterval;
            }

            yield return BringGuests(count, interval);
            yield return WaitAndLeave();
        }

        running = false;
    }

    private void PrepareWaveBoat()
    {
        int index = VipPassenger.HasValue ? motion.VipVesselIndex : 0;
        motion.Prepare(FlatPosition(pierStart), FlatPosition(pierEnd), index);
    }

    private void DisembarkVip()
    {
        if (VipPassenger.HasValue)
            vipVisit.Disembark(VipPassenger.Value, motion.BoardingPoint, FlatPosition(pierStart));
    }

    private IEnumerator BringGuests(int count, float interval)
    {
        yield return motion.Sail(true);
        // Use the existing pause to give the VIP a head start on the pier.
        DisembarkVip();
        yield return new WaitForSeconds(dockPause);
        yield return SendGuests(count, false, interval);
    }

    // BRYN-85: nespokojní hostia vyjdú z budov, prejdú na mólo a nastúpia. Až potom loď odpláva a vlna sa vyhodnotí.
    private IEnumerator WaitAndLeave()
    {
        while (!departureRequested && WaveManager.Instance != null)
        {
            yield return null;
        }

        foreach (DepartingGuest data in unhappyGuests.ToArray())
        {
            SpawnUnhappyGuest(data);
            yield return new WaitForSeconds(guestInterval);
        }
        unhappyGuests.Clear();

        while (leavingGuests.Exists(guest => guest != null))
        {
            yield return null;
        }
        leavingGuests.Clear();

        yield return new WaitForSeconds(dockPause);
        yield return motion.Sail(false);
        IsDeparting = false;
    }

    private void SpawnUnhappyGuest(DepartingGuest data)
    {
        GuestController guest = SpawnOnIsland(data.position, data.spriteName);
        GuestNeedIcon icon = guest.GetComponent<GuestNeedIcon>();
        if (icon != null) icon.ShowUnhappy();

        Vector3[] pierPath = { FlatPosition(pierStart), motion.BoardingPoint };
        guest.MoveTo(FlatPosition(pierEnd), () => guest.BoardBoat(pierPath));
        leavingGuests.Add(guest);
    }

    // Jeden cyklus: loď priplaví, hostia vystúpia, hostia nastúpia, loď odpláva, pauza a znova.
    private IEnumerator Run()
    {
        while (this != null)
        {
            yield return RunCycle(arrivingGuests, guestInterval);
            yield return new WaitForSeconds(cycleInterval);
        }
    }

    // Jeden cyklus: príchod lode, vystúpenie hostí, nastúpenie hostí, odplávanie.
    private IEnumerator RunCycle(int arrivingCount, float arrivingInterval)
    {
        yield return motion.Sail(true);
        yield return new WaitForSeconds(dockPause);

        yield return SendGuests(arrivingCount, false, arrivingInterval);
        yield return new WaitForSeconds(dockPause);

        yield return SendGuests(departingGuests, true, guestInterval);
        yield return new WaitForSeconds(dockPause);

        yield return motion.Sail(false);
    }

    // Pošle hostí jedného po druhom a počká, kým všetci dokončia cestu po móle.
    // Sprity sa miešajú, takže v jednej skupine sa neopakuje ten istý hosť (kým sú k dispozícii).
    private IEnumerator SendGuests(int count, bool departing, float interval, bool preview = false)
    {
        // Náhľad ukáže všetky postavy v pevnom poradí a nemení náhodný plán hry.
        List<Sprite> sprites = preview ? new List<Sprite>(Passengers) : ShuffledSprites();

        for (int i = 0; i < count; i++)
        {
            Sprite sprite = sprites.Count > 0 ? sprites[i % sprites.Count] : null;
            SpawnGuest(sprite, departing, preview);

            // Po poslednom hosťovi už nečakáme, aby sa príchod zbytočne nepredlžoval.
            if (i < count - 1)
            {
                yield return new WaitForSeconds(interval);
            }
        }

        while (AnyGuestOnPier())
        {
            yield return null;
        }
    }

    // Príchod: hosť začne na lodi a ide na koniec móla pri ostrove.
    // Odchod: hosť začne na konci móla pri ostrove a ide k lodi.
    private void SpawnGuest(Sprite sprite, bool departing, bool preview)
    {
        Vector3 boardPoint = motion.BoardingPoint;
        Vector3 start = FlatPosition(pierStart);
        Vector3 end = FlatPosition(pierEnd);

        Vector3 spawnPoint = departing ? end : boardPoint;
        Vector3[] path = departing ? new[] { start, boardPoint } : new[] { start, end };


        GuestController guest = Instantiate(guestPrefab, spawnPoint, Quaternion.identity);
        guest.Setup(sprite, path, guestSpeed, departing, preview);

        // BRYN-43: Assign a need and show its icon when the guest spawns.
        // Departing guests do not receive new needs.
        if (!preview && !departing && GuestManager.Instance != null)
        {
            GuestManager.Instance.RegisterGuest(guest);
        }

        guests.Add(guest);

    }

    // BRYN-56/57: hosť navyše (Sudden rush). Neprichádza loďou: objaví sa na vonkajšom konci móla (PierStart)
    // a ide na ostrov (PierEnd) ako ostatní hostia. Loď naňho nečaká, preto nie je v zozname guests.
    public GuestController SpawnPierGuest(List<GuestNeed> needs)
    {
        if (!ready || guestPrefab == null || GuestManager.Instance == null)
        {
            return null;
        }

        Sprite sprite = guestSprites != null && guestSprites.Length > 0
            ? guestSprites[Random.Range(0, guestSprites.Length)]
            : null;

        GuestController guest = Instantiate(guestPrefab, FlatPosition(pierStart), Quaternion.identity);
        guest.Setup(sprite, new[] { FlatPosition(pierEnd) }, guestSpeed, false);
        if (!GuestManager.Instance.RegisterGuest(guest, needs))
        {
            Destroy(guest.gameObject);
            return null;
        }

        return guest;
    }

    // BRYN-51: pokračovanie rozbehnutej vlny po načítaní hry: loď privezie hostí, ktorí ešte nedošli na ostrov.
    public void ResumeWave(int remainingGuests, bool carriesVip)
    {
        if (!ready || running)
        {
            return;
        }

#if UNITY_EDITOR
        EndPreview();
#endif
        VipPassenger = carriesVip ? GameManager.Instance.CurrentState.vip.guest : (VipGuest?)null;
        PrepareWaveBoat();
        running = true;
        StartCoroutine(ResumeRoutine(remainingGuests));
    }

    private IEnumerator ResumeRoutine(int remainingGuests)
    {
        departureRequested = false;
        if (remainingGuests > 0)
        {
            float interval = WaveManager.Instance != null ? WaveManager.Instance.ArrivalInterval : guestInterval;
            yield return BringGuests(remainingGuests, interval);
        }
        else
        {
            motion.Dock(); // všetci už došli, loď len čaká pri móle
            DisembarkVip();
        }

        yield return WaitAndLeave();
        yield return WaveRoutine();
    }

    // BRYN-51: vytvorí hosťa, ktorý už bol na ostrove (z uloženej vlny). Po móle nejde, rovno pokračuje.
    public GuestController SpawnRestoredGuest(SavedGuest data)
    {
        return SpawnOnIsland(data.position, data.spriteName);
    }

    private GuestController SpawnOnIsland(Vector2 position, string spriteName)
    {
        GuestController guest = Instantiate(guestPrefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
        guest.Setup(FindSprite(spriteName), null, guestSpeed, false);
        guest.MarkArrived(FlatPosition(pierEnd));
        return guest;
    }

    private Sprite FindSprite(string spriteName)
    {
        // Pri obnovení aj odchode môže byť na ostrove hosť z inej lode.
        return System.Array.Find(guestSprites, s => s != null && s.name == spriteName)
            ?? System.Array.Find(vipSprites, s => s != null && s.name == spriteName);
    }

    // Obsluha v budovách pokračuje nezávisle od odplávania lode.
    private bool AnyGuestOnPier()
    {
        guests.RemoveAll(g => g == null || g.HasFinishedPierJourney);
        return guests.Count > 0;
    }

    // Náhodne zamiešaný zoznam spritov hostí.
    private List<Sprite> ShuffledSprites()
    {
        // Only the editor preview replaces the entire passenger list with VIP art.
        var list = new List<Sprite>(guestSprites);

        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }

    // Pozícia objektu vo svete, kde z = 0 (všetko je v rovine 2D).
    private static Vector3 FlatPosition(Transform target)
    {
        return new Vector3(target.position.x, target.position.y, 0f);
    }

#if UNITY_EDITOR
    private int previewIndex = -1;
    private StartWaveButton hiddenButton;

    // 1–3 ukážu loď pri móle, T prehrá jazdu, 0 obnoví pôvodnú hru.
    public void PreviewBoat(int index, bool sail)
    {
        if (!ready || !startOnWaveRequest || running ||
            (WaveManager.Instance != null && WaveManager.Instance.IsWaveRunning)) return;

        if (index < 0 && !sail)
        {
            EndPreview();
            return;
        }

        if (Time.timeScale <= 0f) return;
        if (previewIndex < 0)
        {
            var result = FindAnyObjectByType<ResultScreen>();
            if (result != null && result.IsShown) return;
            if (WaveRequestPanel.Instance != null) WaveRequestPanel.Instance.Hide();
            hiddenButton = FindAnyObjectByType<StartWaveButton>();
            if (hiddenButton != null) hiddenButton.SetInteractable(false);
        }
        else CancelPreviewTrip();

        previewIndex = sail ? Mathf.Max(0, previewIndex) : index;
        motion.Prepare(FlatPosition(pierStart), FlatPosition(pierEnd), previewIndex);
        if (sail) StartCoroutine(PreviewTrip());
        else motion.Dock();
    }

    private void OnGUI()
    {
        if (previewIndex < 0) return;
        GUI.Box(new Rect(12f, Screen.height - 42f, 340f, 30f),
            $"Loď {previewIndex + 1}     |     1–3 výber     |     T plavba     |     0 späť do hry");
    }

    private IEnumerator PreviewTrip()
    {
        yield return motion.Sail(true);
        yield return new WaitForSeconds(dockPause);
        yield return SendGuests(Passengers.Length, false, guestInterval, true);
        yield return new WaitForSeconds(dockPause);
        yield return motion.Sail(false);
    }

    private void CancelPreviewTrip()
    {
        StopAllCoroutines();
        foreach (GuestController guest in guests)
            if (guest != null) Destroy(guest.gameObject);
        guests.Clear();
    }

    private void EndPreview()
    {
        if (previewIndex < 0) return;
        CancelPreviewTrip();
        previewIndex = -1;
        motion.Prepare(FlatPosition(pierStart), FlatPosition(pierEnd));
        if (hiddenButton != null) hiddenButton.SetInteractable(true);
        hiddenButton = null;
    }
#endif

    // V Scene view je stále vidieť dráhu hostí: PierStart (zelená guľa) a PierEnd (červená guľa).
    // Dajú sa podľa nich pohodlne posúvať.
    private void OnDrawGizmos()
    {
        if (pierStart == null || pierEnd == null)
        {
            return;
        }

        Vector3 start = FlatPosition(pierStart);
        Vector3 end = FlatPosition(pierEnd);

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(start, end);

        Gizmos.color = Color.green;
        Gizmos.DrawSphere(start, 0.25f);

        Gizmos.color = Color.red;
        Gizmos.DrawSphere(end, 0.25f);
    }
}
