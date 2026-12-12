using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// BRYN-20: Animácia lode pri ľavom móle: príchod hostí, odchod hostí a odplávanie.
// Pohyb je len medzi bodmi (waypointy), bez fyziky. Hostí k budovám nepriraďuje.
// Dráha hostí vedie presne medzi objektmi PierStart a PierEnd pod Pier_Left (prefab Island),
// miesto zastavenia lode sa odvodzuje z veľkosti a polohy móla.
public class BoatController : MonoBehaviour
{
    [Header("Hostia")]
    [SerializeField] private GuestController guestPrefab;
    [SerializeField] private Sprite[] guestSprites;
    [Range(1, 3)][SerializeField] private int arrivingGuests = 2;   // koľko hostí vystúpi z lode (mimo vlny; počas vlny určuje WaveManager)
    [Range(1, 3)][SerializeField] private int departingGuests = 2;  // decorative guests in non-wave mode only
    [SerializeField] private float guestInterval = 0.8f;   // odstup medzi hosťami (s)
    [SerializeField] private float guestSpeed = 2f;        // rýchlosť chôdze po móle
    [SerializeField] private Vector2 guestBoardOffset = new Vector2(0.6f, 0.9f); // kde na lodi hosť nastupuje/vystupuje (od stredu lode, smerom k móle)

    [Header("Loď")]
    [SerializeField] private float boatSpeed = 4f;
    [SerializeField] private float dockPause = 1f;         // pauza pri móle (po zastavení, medzi príchodom a odchodom, po nastúpení)
    [SerializeField] private float cycleInterval = 10f;    // pauza po odplávaní, kým sa cyklus zopakuje
    // Smer plavby (provou dopredu): loď príde zľava hore a odpláva doprava dole.
    // Spawn aj odchod sa nájdu automaticky tak, aby bola loď celá mimo záberu kamery (aj po zmene jej veľkosti).
    [SerializeField] private Vector2 approachDirection = new Vector2(0.87f, -0.49f);
    [SerializeField] private float offscreenMargin = 1f;   // rezerva za okrajom záberu
    // BRYN-49: true = loď čaká mimo záberu na WaveEvents.StartWaveRequested a prebehne jeden cyklus.
    // false = správa sa ako predtým (cyklus sa spustí sám a opakuje).
    [SerializeField] private bool startOnWaveRequest = true;

    [Header("Mólo")]
    [SerializeField] private string pierName = "Pier_Left";
    // Dráha hostí po móle: presne z pozícií týchto dvoch prázdnych objektov pod Pier_Left (v prefabe Island).
    // Posúvaj ich v Scene view, hosť pôjde presne po nich (pri odchode opačne). Žiadne ďalšie offsety.
    [SerializeField] private Transform pierStart; // vonkajší koniec móla pri lodi
    [SerializeField] private Transform pierEnd;   // koniec móla pri ostrove

    // Dokovanie lode: bod v relatívnych súradniciach obrázka móla ((0,0) = ľavý dolný roh, (1,1) = pravý horný),
    // takže sa mení spolu s veľkosťou a polohou móla.
    [SerializeField] private Vector2 dockPoint = new Vector2(0.108f, 0.161f);      // stred ľavej dolnej hrany vonkajšieho konca móla
    // Vzdialenosť stredu lode od dockPoint v jednotkách sveta (nezávisí od veľkosti móla, len od lode).
    // Smeruje von z móla do mora, takže loď mólo neprekrýva.
    [SerializeField] private Vector2 dockOffset = new Vector2(-1f, -1.75f);

    private const float FallbackDistance = 40f; // keď nie je ortografická kamera

    private SpriteRenderer boatRenderer;
    private SpriteRenderer pier;

    // BRYN-94: body sa spočítajú vopred v Start(), po kliknutí sa už nič nepočíta.
    private Vector3 dockPosition;
    private Vector3 offscreenStart;
    private Vector3 offscreenExit;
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
        boatRenderer = GetComponent<SpriteRenderer>();
        pier = FindPier();
        if (pier == null || pierStart == null || pierEnd == null)
        {
            Debug.LogWarning($"BoatController: Chýba objekt '{pierName}' alebo nie sú priradené Pier Start / Pier End, loď sa nespustí.");
            gameObject.SetActive(false);
            return;
        }

        dockPosition = DockPosition();
        offscreenStart = OffscreenPoint(dockPosition, -approachDirection);
        offscreenExit = OffscreenPoint(dockPosition, approachDirection);
        ready = true;

        if (startOnWaveRequest)
        {
            transform.position = offscreenStart;
        }
        else
        {
            StartCoroutine(Run());
        }
    }

    // Pri opätovnom zapnutí lode sa cyklus spustí znova (pri prvom zapnutí to robí Start).
    // V režime vlny sa len prihlásime na udalosť a loď čaká mimo záberu.
    private void OnEnable()
    {
        if (startOnWaveRequest)
        {
            WaveEvents.StartWaveRequested += OnStartWaveRequested;
            if (ready)
            {
                transform.position = offscreenStart;
            }
        }
        else if (pier != null)
        {
            StartCoroutine(Run());
        }
    }

    // Pri vypnutí alebo zničení lode zastavíme všetky coroutines a odhlásime sa z udalosti (je statická).
    private void OnDisable()
    {
        WaveEvents.StartWaveRequested -= OnStartWaveRequested;
        StopAllCoroutines();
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

    private void OnDestroy()
    {
        StopAllCoroutines();
    }

    // BRYN-49/94: handler kliknutia. Nič ťažké: len spustí cyklus, prvý pohyb lode sa vykoná hneď.
    private void OnStartWaveRequested()
    {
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

    private IEnumerator BringGuests(int count, float interval)
    {
        transform.position = offscreenStart;
        yield return MoveTo(dockPosition);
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
        yield return MoveTo(offscreenExit);
        IsDeparting = false;
    }

    private void SpawnUnhappyGuest(DepartingGuest data)
    {
        GuestController guest = SpawnOnIsland(data.position, data.spriteName);
        GuestNeedIcon icon = guest.GetComponent<GuestNeedIcon>();
        if (icon != null) icon.ShowUnhappy();

        Vector3[] pierPath = { FlatPosition(pierStart), transform.position + (Vector3)guestBoardOffset };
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
        transform.position = offscreenStart;

        yield return MoveTo(dockPosition);
        yield return new WaitForSeconds(dockPause);

        yield return SendGuests(arrivingCount, false, arrivingInterval);
        yield return new WaitForSeconds(dockPause);

        yield return SendGuests(departingGuests, true, guestInterval);
        yield return new WaitForSeconds(dockPause);

        yield return MoveTo(offscreenExit);
    }

    // Pohyb lode k cieľu konštantnou rýchlosťou.
    private IEnumerator MoveTo(Vector3 target)
    {
        while (this != null && transform.position != target)
        {
            transform.position = Vector3.MoveTowards(transform.position, target, boatSpeed * Time.deltaTime);
            yield return null;
        }
    }

    // Pošle hostí jedného po druhom a počká, kým všetci dokončia cestu po móle.
    // Sprity sa miešajú, takže v jednej skupine sa neopakuje ten istý hosť (kým sú k dispozícii).
    private IEnumerator SendGuests(int count, bool departing, float interval)
    {
        List<Sprite> sprites = ShuffledSprites();

        for (int i = 0; i < count; i++)
        {
            Sprite sprite = sprites.Count > 0 ? sprites[i % sprites.Count] : null;
            SpawnGuest(sprite, departing);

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
    private void SpawnGuest(Sprite sprite, bool departing)
    {
        Vector3 boardPoint = transform.position + (Vector3)guestBoardOffset;
        Vector3 start = FlatPosition(pierStart);
        Vector3 end = FlatPosition(pierEnd);

        Vector3 spawnPoint = departing ? end : boardPoint;
        Vector3[] path = departing ? new[] { start, boardPoint } : new[] { start, end };


        GuestController guest = Instantiate(guestPrefab, spawnPoint, Quaternion.identity);
        guest.Setup(sprite, path, guestSpeed, departing);

        // BRYN-43: Assign a need and show its icon when the guest spawns.
        // Departing guests do not receive new needs.
        if (!departing && GuestManager.Instance != null)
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
    public void ResumeWave(int remainingGuests)
    {
        if (!ready || running)
        {
            return;
        }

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
            transform.position = dockPosition; // všetci už došli, loď len čaká pri móle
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
        if (guestSprites != null)
        {
            foreach (Sprite sprite in guestSprites)
            {
                if (sprite != null && sprite.name == spriteName) return sprite;
            }
        }
        return null;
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
        List<Sprite> list = new List<Sprite>();
        if (guestSprites != null)
        {
            list.AddRange(guestSprites);
        }

        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }

    private SpriteRenderer FindPier()
    {
        GameObject pierObject = GameObject.Find(pierName);
        return pierObject != null ? pierObject.GetComponent<SpriteRenderer>() : null;
    }

    // Stred lode pri móle: bod na hrane móla posunutý do mora o pevný odstup.
    private Vector3 DockPosition()
    {
        return BoundsPoint(pier, dockPoint) + (Vector3)dockOffset;
    }

    // Pozícia objektu vo svete, kde z = 0 (všetko je v rovine 2D).
    private static Vector3 FlatPosition(Transform target)
    {
        return new Vector3(target.position.x, target.position.y, 0f);
    }

    // Prepočíta relatívny bod na obrázku móla na súradnice vo svete.
    private static Vector3 BoundsPoint(SpriteRenderer pierRenderer, Vector2 relative)
    {
        Bounds bounds = pierRenderer.bounds;
        return new Vector3(
            bounds.min.x + bounds.size.x * relative.x,
            bounds.min.y + bounds.size.y * relative.y,
            0f
        );
    }

    // Prvý bod na priamke od "from" v danom smere, v ktorom je loď celá mimo záberu kamery.
    private Vector3 OffscreenPoint(Vector3 from, Vector2 direction)
    {
        Vector2 step = direction.normalized;
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic)
        {
            return from + (Vector3)(step * FallbackDistance);
        }

        Vector3 extents = boatRenderer.bounds.extents;
        float halfWidth = cam.orthographicSize * cam.aspect + extents.x + offscreenMargin;
        float halfHeight = cam.orthographicSize + extents.y + offscreenMargin;
        Vector3 center = cam.transform.position;

        Vector3 point = from;
        for (int i = 0; i < 300; i++)
        {
            if (Mathf.Abs(point.x - center.x) > halfWidth || Mathf.Abs(point.y - center.y) > halfHeight)
            {
                break;
            }

            point += (Vector3)step;
        }

        return point;
    }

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

    // Pri označenej lodi ukáže aj miesto zastavenia a smer plavby.
    private void OnDrawGizmosSelected()
    {
        SpriteRenderer pierRenderer = FindPier();
        if (pierRenderer == null)
        {
            return;
        }

        Vector3 edge = BoundsPoint(pierRenderer, dockPoint);
        Vector3 dock = edge + (Vector3)dockOffset;
        Vector3 along = (Vector3)approachDirection.normalized * 10f;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(dock, 0.4f);
        Gizmos.DrawLine(dock - along, dock + along);
        Gizmos.DrawLine(edge, dock);
    }
}
