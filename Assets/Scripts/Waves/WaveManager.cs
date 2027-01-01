using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// BRYN-50: Správca vlny. Určuje, koľko hostí vlna privezie a v akom tempe vystupujú z lode.
// Hostia neprídu naraz, ale rovnomerne: medzi dvoma hosťami je vždy rovnaký odstup (ArrivalInterval).
// BRYN-92: celý príchod hostí z lode na ostrov musí trvať najviac 90 sekúnd.
// BRYN-52: vlna sa skončí, keď hostia už nepribúdajú (všetci došli na ostrov) a všetky rady sú prázdne.
// BRYN-54: po skončení vlny sa zobrazí výsledok (ResultScreen). Start Wave sa odomkne až po jeho zavretí.
// BRYN-80/81/83/84: pri štarte vlny sa vynuluje hodnotenie (WaveRating), pri konci sa doplní do výsledku.
// Loď (BoatController) si od správcu vlny berie počet hostí a odstup medzi nimi.
// Skript patrí na prázdny objekt WaveManager v scéne.
public class WaveManager : MonoBehaviour
{
    // BRYN-92: horný limit pre príchod hostí (od kliknutia na Start Wave po posledného hosťa na ostrove).
    public const float MaxArrivalSeconds = 90f;

    public static WaveManager Instance { get; private set; }

    [Header("Vlna")]
    [Tooltip("Koľko hostí privezie jedna vlna.")]
    [Min(1)][SerializeField] private int guestsPerWave = 10;

    [Tooltip("Za koľko sekúnd vystúpia z lode všetci hostia (od prvého po posledného). " +
             "Zvyšok do 90 s je rezerva na plavbu lode a chôdzu po móle.")]
    [Range(0f, 75f)][SerializeField] private float arrivalSpread = 60f;

    // Fázy vlny: nič sa nedeje / hostia prichádzajú / hostia už nepribúdajú, čakáme na prázdne rady /
    // všetci sú vybavení, nespokojní hostia odchádzajú na loď (BRYN-85).
    private enum WaveState
    {
        Idle,
        Arriving,
        WaitingForQueues,
        Departing
    }

    private BoatController boat;
    private float serviceEndTime; // kedy bol vybavený posledný hosť (odchod lode sa do trvania vlny nepočíta)
    private WaveState state = WaveState.Idle;
    private int waveGuests;
    private int arrivedGuests;
    private float waveStartTime;
    private int servedGuestsAtStart;
    private StartWaveButton startWaveButton;
    private ResultScreen resultScreen;

    // BRYN-52: rady pri budovách. Každý rad sa prihlási funkciou, ktorá vráti true, keď je prázdny.
    private readonly List<Func<bool>> queues = new List<Func<bool>>();

    public int GuestsPerWave => guestsPerWave;

    // Rovnomerný odstup: prvý hosť vystúpi hneď, posledný po arrivalSpread sekundách.
    public float ArrivalInterval => guestsPerWave > 1 ? arrivalSpread / (guestsPerWave - 1) : 0f;

    // Beží vlna? (od kliknutia na Start Wave po jej skončenie)
    public bool IsWaveRunning => state != WaveState.Idle;
    public bool IsAwaitingWave => !IsWaveRunning && (resultScreen == null || !resultScreen.IsShown);

    // BRYN-52: hostia už nepribúdajú (všetci hostia vlny sú na ostrove).
    public bool ArrivalFinished => state == WaveState.WaitingForQueues;

    // BRYN-56/57: herný čas vlny od štartu (pauza ho zastaví, po obnove vlny pokračuje).
    public float ElapsedSeconds => IsWaveRunning ? Time.time - waveStartTime : 0f;

    // BRYN-56/57: hostia navyše mimo plánu (Sudden rush). Sú zarátaní vo waveGuests (výsledok, odmena,
    // koniec vlny), ale neberú potreby z plánu a loď ich nevozí.
    private int extraGuests;   // koľko hostí navyše vlna má
    private int extraArrived;  // koľko z nich už došlo na ostrov
    private readonly HashSet<GuestController> extraViews = new HashSet<GuestController>(); // hostia navyše na móle

    // Hostia navyše, ktorí ešte nedošli na ostrov (na móle alebo sa ešte neobjavili).
    public int ExtraGuestsPending => extraGuests - extraArrived;

    // Pridá hostí navyše do bežiacej vlny. Volá sa pred ich objavením, aby vlna medzitým neskončila.
    public bool AddExtraGuests(int count)
    {
        if (!IsWaveRunning || state == WaveState.Departing || count <= 0)
        {
            return false;
        }

        waveGuests += count;
        extraGuests += count;
        state = WaveState.Arriving; // ak už všetci lodní hostia došli, vlna znova čaká na príchody
        return true;
    }

    // Hosť navyše sa objavil na móle. Jeho príchod na ostrov sa zaráta do extraArrived.
    public void TrackExtraGuest(GuestController guest)
    {
        if (IsWaveRunning && guest != null)
        {
            extraViews.Add(guest);
        }
    }

    // Hostia navyše, ktorí na ostrov neprídu (nepodarilo sa ich vytvoriť alebo zanikli na móle),
    // sa z vlny odrátajú, aby sa nezasekla.
    public void CancelExtraGuests(int count)
    {
        count = Mathf.Min(count, ExtraGuestsPending);
        if (!IsWaveRunning || count <= 0)
        {
            return;
        }

        waveGuests -= count;
        extraGuests -= count;
        if (state == WaveState.Arriving && arrivedGuests >= waveGuests)
        {
            LogArrivalDuration(Time.time - waveStartTime);
            state = WaveState.WaitingForQueues;
            TryFinishWave();
        }
    }

    // BRYN-47: Plán vlny. Potreby každého hosťa sa určia vopred, aby ich panel mohol ukázať pred štartom
    // a hostia ich potom dostali presne takéto. Plán sa drží, kým sa vlna nespustí ("Neprijať" ho nemení).
    // Prepočíta sa len keď sa zmení počet hostí alebo sa odomkne budova (zmenia sa dostupné potreby).
    private List<List<GuestNeed>> plan = new List<List<GuestNeed>>();
    private int planBuildingMask = -1;
    private int nextPlannedGuest = -1;

    // Plán nadchádzajúcej vlny: pre každého hosťa zoznam jeho potrieb. Počas vlny sa nemení.
    public IReadOnlyList<List<GuestNeed>> GetPlan()
    {
        int mask = ActiveBuildingMask();
        if (!IsWaveRunning && (plan.Count != guestsPerWave || planBuildingMask != mask))
        {
            GameManager manager = GameManager.Instance;
            GameState gameState = manager != null ? manager.CurrentState : null;

            plan = new List<List<GuestNeed>>();
            for (int i = 0; i < guestsPerWave; i++)
            {
                if (!GuestNeedAssigner.TryAssignNeeds(gameState, out List<GuestNeed> needs)) break;
                plan.Add(needs);
            }

            planBuildingMask = mask;
        }

        return plan;
    }

    // GuestManager si pri objavení hosta z lode berie potreby z plánu vlny. Mimo vlny vráti false.
    public bool TryTakePlannedNeeds(out List<GuestNeed> needs)
    {
        needs = null;
        if (!IsWaveRunning || nextPlannedGuest < 0 || nextPlannedGuest >= plan.Count)
        {
            return false;
        }

        needs = plan[nextPlannedGuest++];
        return true;
    }

    // Maska odomknutých budov (bit na typ). Keď sa zmení, plán vlny sa vygeneruje nanovo.
    private static int ActiveBuildingMask()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager.CurrentState == null || manager.CurrentState.buildings == null)
        {
            return 0;
        }

        int mask = 0;
        foreach (BuildingState building in manager.CurrentState.buildings)
        {
            if (building != null && building.isActive)
            {
                mask |= 1 << (int)building.type;
            }
        }

        return mask;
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

    private void Start()
    {
        boat = FindAnyObjectByType<BoatController>();
        startWaveButton = FindAnyObjectByType<StartWaveButton>(FindObjectsInactive.Include);
        resultScreen = FindAnyObjectByType<ResultScreen>(FindObjectsInactive.Include);

        // BRYN-51: ak bola pri vypnutí hry rozbehnutá vlna, pokračuje sa v nej.
        restoreChecked = true;
        GameManager manager = GameManager.Instance;
        if (manager != null && manager.CurrentState != null && manager.CurrentState.wave != null &&
            manager.CurrentState.wave.running)
        {
            pendingRestore = manager.CurrentState.wave;
            StartCoroutine(RestoreSavedWave());
        }
    }

    // BRYN-51: uložená vlna, ktorá sa ešte len obnoví (kým sa neobnoví, ukladá sa nezmenená).
    private WaveSnapshot pendingRestore;
    private bool restoreChecked; // Start už rozhodol, či sa obnovuje uložená vlna

    // BRYN-51: zachytí priebeh vlny do savu (volá GameManager.SaveGame). Mimo vlny je running = false.
    public WaveSnapshot CaptureSnapshot()
    {
        // Kým sa uložená vlna neobnoví (alebo Start ešte nebežal), uloží sa tak, ako bola načítaná.
        if (pendingRestore != null) return pendingRestore;
        if (!restoreChecked)
        {
            GameManager manager = GameManager.Instance;
            return manager != null && manager.CurrentState != null && manager.CurrentState.wave != null
                ? manager.CurrentState.wave
                : new WaveSnapshot();
        }

        var snapshot = new WaveSnapshot();
        if (!IsWaveRunning) return snapshot;

        snapshot.running = true;
        snapshot.carriesVip = boat != null && boat.VipPassenger.HasValue;
        snapshot.waveGuests = waveGuests;
        snapshot.arrivedGuests = arrivedGuests;
        snapshot.servedGuests = CurrentServed() - servedGuestsAtStart;
        snapshot.elapsedSeconds = Time.time - waveStartTime;
        snapshot.extraGuests = extraGuests;   // BRYN-56/57
        snapshot.extraArrived = extraArrived;
        if (SuddenRush.Instance != null)
        {
            SuddenRush.Instance.CaptureInto(snapshot);
        }
        foreach (List<GuestNeed> needs in plan)
        {
            snapshot.plan.Add(new NeedList { needs = new List<GuestNeed>(needs) });
        }
        if (GuestManager.Instance != null)
        {
            snapshot.guests = GuestManager.Instance.CaptureGuests();
        }
        snapshot.unhappyGuests = WaveRating.CaptureUnhappyGuests(); // BRYN-85
        return snapshot;
    }

    // BRYN-51: obnovenie vlny po načítaní. Čaká jeden frame, kým sa zaregistrujú budovy a loď je pripravená.
    // Čas vlny pokračuje od uloženej hodnoty, čas mimo hry sa nepripočíta (BRYN-90).
    private IEnumerator RestoreSavedWave()
    {
        yield return null;

        WaveSnapshot saved = pendingRestore;
        pendingRestore = null;
        if (saved == null || state != WaveState.Idle) yield break;

        plan = new List<List<GuestNeed>>();
        foreach (NeedList entry in saved.plan)
        {
            plan.Add(entry.needs);
        }
        planBuildingMask = ActiveBuildingMask();
        // Hostia, čo ešte nedošli, dostanú potreby z plánu znova. BRYN-56/57: hostia navyše plán neberú,
        // preto sa počítajú len lodní hostia.
        nextPlannedGuest = saved.arrivedGuests - saved.extraArrived;

        waveGuests = saved.waveGuests;
        arrivedGuests = saved.arrivedGuests;
        extraGuests = saved.extraGuests;
        extraArrived = saved.extraArrived;
        extraViews.Clear();
        waveStartTime = Time.time - saved.elapsedSeconds;
        servedGuestsAtStart = CurrentServed() - saved.servedGuests;
        WaveRating.BeginWave();
        WaveRating.RestoreUnhappyGuests(saved.unhappyGuests); // BRYN-85
        state = arrivedGuests < waveGuests ? WaveState.Arriving : WaveState.WaitingForQueues;

        if (boat != null && GuestManager.Instance != null)
        {
            GuestManager.Instance.RestoreGuests(saved.guests, boat.SpawnRestoredGuest);
        }
        // Loď privezie len lodných hostí, hostí navyše dopustí SuddenRush. Ak už došli všetci, loď len čaká pri móle.
        int boatRemaining = (waveGuests - extraGuests) - (arrivedGuests - extraArrived);
        if (boat != null)
        {
            boat.ResumeWave(boatRemaining, saved.carriesVip);
        }
        if (SuddenRush.Instance != null)
        {
            SuddenRush.Instance.RestoreFrom(saved);
        }
        else
        {
            CancelExtraGuests(ExtraGuestsPending);
        }

        if (startWaveButton != null)
        {
            startWaveButton.SetInteractable(false);
        }

        Debug.Log($"BRYN-51: vlna pokračuje po načítaní: na ostrove {saved.guests.Count} hostí, " +
                  $"ešte príde {waveGuests - arrivedGuests}, uplynulo {saved.elapsedSeconds:0.0} s.");
    }

    private static int CurrentServed()
    {
        return GuestStatistics.Instance != null ? GuestStatistics.Instance.ServedGuests : 0;
    }

    private void OnEnable()
    {
        WaveEvents.StartWaveRequested += OnStartWaveRequested;
        GuestController.OnGuestArrived += OnGuestArrived;
        WaveEvents.ResultScreenClosed += UnlockStartWaveButton;
    }

    private void OnDisable()
    {
        WaveEvents.StartWaveRequested -= OnStartWaveRequested;
        GuestController.OnGuestArrived -= OnGuestArrived;
        WaveEvents.ResultScreenClosed -= UnlockStartWaveButton;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // BRYN-52: rad (napr. pri budove) sa prihlási, aby vlna počkala, kým sa vyprázdni.
    // Príklad: WaveManager.Instance.RegisterQueue(() => guestsInQueue.Count == 0);
    // Kým sa žiadny rad neprihlási, považujú sa všetky rady za prázdne.
    public void RegisterQueue(Func<bool> isEmpty)
    {
        if (isEmpty != null && !queues.Contains(isEmpty))
        {
            queues.Add(isEmpty);
        }
    }

    public void UnregisterQueue(Func<bool> isEmpty)
    {
        queues.Remove(isEmpty);
    }

    private void OnStartWaveRequested()
    {
        if (state != WaveState.Idle)
        {
            return;
        }

        // BRYN-47: plán sa vygeneruje (ak ešte nie je) ešte pred štartom a hostia z neho berú potreby.
        GetPlan();
        nextPlannedGuest = 0;

        state = WaveState.Arriving;
        waveGuests = guestsPerWave;
        arrivedGuests = 0;
        extraGuests = 0; // BRYN-56/57
        extraArrived = 0;
        extraViews.Clear();
        waveStartTime = Time.time;

        // BRYN-69: Remember the served guest count at wave start.
        servedGuestsAtStart = GuestStatistics.Instance != null
            ? GuestStatistics.Instance.ServedGuests
            : 0;

        // BRYN-80/81: Reset guest satisfaction tracking for the new wave.
        WaveRating.BeginWave();


        Debug.Log($"Vlna začala: {waveGuests} hostí, odstup {ArrivalInterval:0.0} s.");
    }

    // Hosť došiel po móle na ostrov. Keď dôjde posledný, hostia už nepribúdajú.
    private void OnGuestArrived(GuestController guest)
    {
        if (state != WaveState.Arriving)
        {
            return;
        }

        arrivedGuests++;
        if (extraViews.Remove(guest))
        {
            extraArrived++; // BRYN-56/57: hosť navyše
        }
        if (arrivedGuests < waveGuests)
        {
            return;
        }

        LogArrivalDuration(Time.time - waveStartTime);
        state = WaveState.WaitingForQueues;
        TryFinishWave();
    }

    // Rady sa môžu vyprázdniť kedykoľvek, preto to kontrolujeme každý frame.
    private void Update()
    {
        // BRYN-56/57: hosť navyše zanikol na móle skôr, než došiel na ostrov: vlna naňho nečaká.
        if (extraViews.Count > 0)
        {
            int lost = extraViews.RemoveWhere(guest => guest == null);
            if (lost > 0)
            {
                CancelExtraGuests(lost);
            }
        }

        TryFinishWave();
    }

    // BRYN-52: koniec vlny = hostia už nepribúdajú a všetky rady sú prázdne.
    private void TryFinishWave()
    {
        if (state == WaveState.WaitingForQueues && AllQueuesEmpty())
        {
            // BRYN-85: pred vyhodnotením ešte odídu nespokojní hostia a loď odpláva. Bez lode sa vlna vyhodnotí hneď.
            serviceEndTime = Time.time;
            state = WaveState.Departing;
            boat = FindAnyObjectByType<BoatController>();
            if (boat != null)
            {
                boat.StartDeparture(WaveRating.CaptureUnhappyGuests());
            }
        }

        if (state == WaveState.Departing && (boat == null || !boat.IsDeparting))
        {
            FinishWave();
        }
    }

    private bool AllQueuesEmpty()
    {
        // Rady zo zničených objektov vyhodíme, inak by vlna nikdy neskončila.
        queues.RemoveAll(q => q.Target is UnityEngine.Object owner && owner == null);

        foreach (Func<bool> isEmpty in queues)
        {
            if (!isEmpty())
            {
                return false;
            }
        }

        return true;
    }




    private void FinishWave()
    {
        // Prevent this wave from being completed more than once.
        state = WaveState.Idle;

        // BRYN-47: plán tejto vlny je použitý, ďalšia vlna dostane nový.
        plan = new List<List<GuestNeed>>();
        nextPlannedGuest = -1;
        extraViews.Clear(); // BRYN-56/57 (počty sa vynulujú pri štarte ďalšej vlny)

        // BRYN-69: Count guests served during this wave.
        int totalServed = GuestStatistics.Instance != null
            ? GuestStatistics.Instance.ServedGuests
            : 0;

        int servedThisWave = Mathf.Max(
            0,
            totalServed - servedGuestsAtStart
        );

        WaveResult result = new WaveResult
        {
            guestsArrived = arrivedGuests,
            guestsServed = servedThisWave,
            durationSeconds = serviceEndTime - waveStartTime,
            finishedAtRealtime = Time.realtimeSinceStartup
        };

        // BRYN-80/81: Calculate satisfaction and wave rating.
        WaveRating.Complete(result);

        // BRYN-69: Calculate the reward using the wave rating.
        result.calculatedCoinReward =
            WaveRewardCalculator.CalculateCoins(
                servedThisWave,
                result.stars
            );


        // BRYN-70/71/122/129: Credit all rewards once at the end of the wave.
        GameManager manager = GameManager.Instance;

        if (manager != null && manager.CurrentState != null)
        {
            // BRYN-70: Calculate the actual coin award.
            int coinReward = Mathf.Max(
                0,
                result.calculatedCoinReward
            );

            // BRYN-71: Read the energy multiplier from GameConfig.
            // Use 5 as fallback when no configuration is assigned.
            int energyPerStar = manager.Config != null
                ? Mathf.Max(0, manager.Config.energyPerStar)
                : 5;

            int energyReward =
                Mathf.Clamp(result.stars, 0, 5) * energyPerStar;

            int valueGain = WaveRewardCalculator.CalculateResortValue(result.stars, manager.Config);
            int xpGain = WaveRewardCalculator.CalculateReputationXp(result.stars, manager.Config);

            manager.CurrentState.coins += coinReward;
            manager.CurrentState.energy += energyReward;
            manager.CurrentState.resortValue += valueGain;
            manager.CurrentState.reputationXp += xpGain;

            // Store the actual awarded amounts.
            result.coinsEarned = coinReward;
            result.energyEarned = energyReward;
            result.resortValueEarned = valueGain;
            result.resortValueTotal = manager.CurrentState.resortValue;
            result.reputationXpEarned = xpGain;

            // Save all rewards together.
            manager.SaveGame();

            Debug.Log(
                $"BRYN-70: Awarded {coinReward} coins | " +
                $"New balance: {manager.CurrentState.coins}"
            );

            Debug.Log(
                $"BRYN-71: Awarded {energyReward} energy | " +
                $"Rating: {result.stars}/5 | " +
                $"New energy: {manager.CurrentState.energy} | " +
                $"BRYN-122: Resort value +{valueGain} (total {manager.CurrentState.resortValue})"
            );
        }
        else
        {
            result.coinsEarned = 0;
            result.energyEarned = 0;

            Debug.LogError(
                "BRYN-70/71: Cannot award rewards. " +
                "GameManager or GameState is missing."
            );
        }


        Debug.Log(
            $"BRYN-69: Wave finished | " +
            $"Served: {servedThisWave}/{arrivedGuests} | " +
            $"Rating: {result.stars}/5 | " +
            $"Calculated reward: {result.calculatedCoinReward} coins"
        );

        // Notify the result screen and other listeners.
        WaveEvents.RaiseWaveFinished(result);

        // Unlock the next wave if there is no result screen.
        if (resultScreen == null)
        {
            UnlockStartWaveButton();
        }
    }




    private void UnlockStartWaveButton()
    {
        if (startWaveButton != null)
        {
            startWaveButton.SetInteractable(true);
        }
    }


    // BRYN-92: kontrola, že príchod hostí trval najviac 90 sekúnd.
    private void LogArrivalDuration(float duration)
    {
        if (duration <= MaxArrivalSeconds)
        {
            Debug.Log($"Všetci hostia vlny sú na ostrove ({arrivedGuests}), príchod trval {duration:0.0} s (limit {MaxArrivalSeconds:0} s).");
        }
        else
        {
            Debug.LogWarning($"Príchod hostí trval {duration:0.0} s, čo je viac ako {MaxArrivalSeconds:0} s (BRYN-92). Zníž Arrival Spread alebo počet hostí.");
        }
    }
}
