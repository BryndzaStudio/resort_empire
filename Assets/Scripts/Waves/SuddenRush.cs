using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// BRYN-56/57: Mini-event "Sudden rush" (build dokument §4.6, AC8).
// Vo vlne RushWave, TriggerSeconds sekúnd od štartu vlny, príde GuestCount hostí navyše do budovy,
// ktorá je práve bez personálu. Hostia sa objavia na móle (nie z lode) a rovnomerne počas SpreadSeconds.
// Plán vlny ani predpoveď (WaveRequestPanel) sa nemenia, hostia navyše sa však zarátajú do vlny (WaveManager).
// Čas sa meria z času vlny (Time.time), takže pauza (BRYN-51) ho zastaví. Pri uložení a obnove vlny
// sa rush nestratí ani nezopakuje (WaveSnapshot.rushDone / extraGuests).
// Vytvorí sa sám pri štarte hry (ako WaveProgressTracker), do scény ho netreba pridávať.
public class SuddenRush : MonoBehaviour
{
    // Parametre eventu na jednom mieste.
    public const int RushWave = 2;            // číslo vlny (prebiehajúca vlna = wavesCompleted + 1)
    public const float TriggerSeconds = 45f;  // kedy od štartu vlny nastane
    public const int GuestCount = 6;          // koľko hostí navyše príde
    public const float SpreadSeconds = 10f;   // za koľko sekúnd prídu všetci (od prvého po posledného)

    public static SuddenRush Instance { get; private set; }

    private bool rushDone;            // rush tejto vlny už prebehol alebo bol preskočený
    private BuildingType rushTarget;  // budova, do ktorej idú hostia navyše
    private int pendingSpawns;        // koľko hostí navyše sa ešte len objaví na móle
    private Coroutine spawnRoutine;

    // Rovnomerný odstup: prvý hosť hneď, posledný po SpreadSeconds (rovnako ako WaveManager.ArrivalInterval).
    private static float SpawnInterval => GuestCount > 1 ? SpreadSeconds / (GuestCount - 1) : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (FindAnyObjectByType<SuddenRush>() != null)
        {
            return;
        }

        GameObject rush = new GameObject("SuddenRush");
        rush.AddComponent<SuddenRush>();
        DontDestroyOnLoad(rush);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnEnable()
    {
        WaveEvents.WaveFinished += OnWaveFinished;
    }

    private void OnDisable()
    {
        WaveEvents.WaveFinished -= OnWaveFinished;

        // Hostia, ktorí sa už neobjavia, sa odrátajú z vlny, inak by na nich vlna čakala navždy.
        if (pendingSpawns > 0 && WaveManager.Instance != null)
        {
            WaveManager.Instance.CancelExtraGuests(pendingSpawns);
        }
        pendingSpawns = 0;
        spawnRoutine = null;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (rushDone || spawnRoutine != null)
        {
            return;
        }

        WaveManager wave = WaveManager.Instance;
        if (wave == null || !wave.IsWaveRunning || wave.ElapsedSeconds < TriggerSeconds)
        {
            return;
        }

        GameManager manager = GameManager.Instance;
        if (manager == null || manager.CurrentState == null ||
            manager.CurrentState.wavesCompleted + 1 != RushWave)
        {
            return;
        }

        Trigger();
    }

    // Debug (GameStateTester, kláves R): rush hneď v ľubovoľnej bežiacej vlne.
    public void TriggerNow()
    {
        WaveManager wave = WaveManager.Instance;
        if (wave == null || !wave.IsWaveRunning)
        {
            Debug.Log("Sudden rush: no wave is running.");
            return;
        }

        // Kým predošlý rush ešte nedoviedol všetkých hostí na ostrov, ďalší sa nespustí
        // (pri uložení majú všetci čakajúci hostia navyše jeden cieľ).
        if (spawnRoutine != null || wave.ExtraGuestsPending > 0)
        {
            Debug.Log("Sudden rush: previous rush is still in progress.");
            return;
        }

        Trigger();
    }

    // Budova sa vyberá až teraz (nie vopred): aktívna, má potrebu a je bez personálu.
    private void Trigger()
    {
        rushDone = true;

        if (FindAnyObjectByType<BoatController>() == null)
        {
            Debug.Log("Sudden rush skipped: no boat / pier to spawn guests on.");
            return;
        }

        if (!TryPickTarget(out BuildingType target))
        {
            Debug.Log("Sudden rush skipped: no active unstaffed building with a guest need.");
            return;
        }

        // Hostia sa zarátajú do vlny hneď, ešte pred prvým, aby vlna medzitým neskončila.
        if (!WaveManager.Instance.AddExtraGuests(GuestCount))
        {
            return;
        }

        rushTarget = target;
        Debug.Log($"Sudden rush at {target}!");
        SuddenRushEvents.RaiseStarted(target);
        StartSpawning(GuestCount);
    }

    private static bool TryPickTarget(out BuildingType target)
    {
        target = default;
        GameManager manager = GameManager.Instance;
        if (manager == null || manager.CurrentState == null || manager.CurrentState.buildings == null)
        {
            return false;
        }

        GameState state = manager.CurrentState;
        var candidates = new List<BuildingType>();
        foreach (BuildingState building in state.buildings)
        {
            if (building == null || !building.isActive || state.IsStaffed(building)) continue;
            if (!GuestNeeds.TryGetNeed(building.type, out GuestNeed need) ||
                !BuildingGuestQueue.SupportsNeed(building.type, need)) continue;
            // Budova musí byť na ostrove (má view), inak by hostia nemali kam ísť.
            if (GuestManager.Instance == null || GuestManager.Instance.GetBuildingView(building) == null) continue;
            candidates.Add(building.type);
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        target = candidates[Random.Range(0, candidates.Count)];
        return true;
    }

    private void StartSpawning(int count)
    {
        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
        }

        pendingSpawns = count;
        spawnRoutine = StartCoroutine(SpawnRoutine());
    }

    // WaitForSeconds beží na hernom čase, pri pauze (timeScale = 0) stojí.
    private IEnumerator SpawnRoutine()
    {
        GuestNeeds.TryGetNeed(rushTarget, out GuestNeed need);
        while (pendingSpawns > 0)
        {
            pendingSpawns--;
            SpawnGuest(need);
            if (pendingSpawns > 0)
            {
                yield return new WaitForSeconds(SpawnInterval);
            }
        }

        spawnRoutine = null;
        SuddenRushEvents.RaiseEnded();
    }

    // Hosť sa objaví na móle a ide na ostrov ako lodní hostia, ale s jedinou potrebou cieľovej budovy.
    private static void SpawnGuest(GuestNeed need)
    {
        WaveManager wave = WaveManager.Instance;
        BoatController boat = FindAnyObjectByType<BoatController>();
        GuestController guest = boat != null ? boat.SpawnPierGuest(new List<GuestNeed> { need }) : null;

        if (wave == null)
        {
            return;
        }

        if (guest != null)
        {
            wave.TrackExtraGuest(guest);
        }
        else
        {
            // Hosť sa neobjavil: odráta sa z vlny, aby sa nezasekla.
            wave.CancelExtraGuests(1);
        }
    }

    private void OnWaveFinished(WaveResult result)
    {
        // Vlna skončí až keď prišli všetci hostia navyše, takže tu už nič nečaká. Ďalšia vlna začína odznova.
        if (spawnRoutine != null)
        {
            StopCoroutine(spawnRoutine);
            spawnRoutine = null;
        }
        pendingSpawns = 0;
        rushDone = false;
    }

    // BRYN-51: zapíše stav rushu do savu (volá WaveManager.CaptureSnapshot).
    public void CaptureInto(WaveSnapshot snapshot)
    {
        snapshot.rushDone = rushDone;
        snapshot.rushTarget = rushTarget;
    }

    // BRYN-51: obnova po načítaní (volá WaveManager.RestoreSavedWave). Hostia navyše, ktorí ešte
    // nedošli na ostrov (boli na móle alebo sa ešte neobjavili), sa dopustia znova. Do vlny už sú zarátaní.
    public void RestoreFrom(WaveSnapshot saved)
    {
        rushDone = saved.rushDone;
        rushTarget = saved.rushTarget;

        int missing = saved.extraGuests - saved.extraArrived;
        if (missing <= 0)
        {
            return;
        }

        Debug.Log($"Sudden rush at {rushTarget} continues after load: {missing} guests left.");
        SuddenRushEvents.RaiseStarted(rushTarget);
        StartSpawning(missing);
    }
}
