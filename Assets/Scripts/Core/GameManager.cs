
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Config")]
    [SerializeField] private GameConfig config;
    public GameConfig Config => config;

    [Header("Starting Values")]
    [SerializeField] private int startingResortValue = 5000;

    // Fallback values used only when no GameConfig asset is assigned.
    private const int DefaultStartingCoins = 1000;
    private const int DefaultStartingEnergy = 100;

    public GameState CurrentState { get; private set; }

    // BRYN-121: level 1 is the initial purchase. Only confirmed purchases call this.
    public void AddBuildingValue(int purchasedLevel)
    {
        int gain = purchasedLevel switch
        {
            1 => config?.buildingPurchaseValue ?? 500,
            2 => config?.upgradeToLevel2Value ?? 750,
            3 => config?.upgradeToLevel3Value ?? 1000,
            4 => config?.upgradeToLevel4Value ?? 1500,
            5 => config?.upgradeToLevel5Value ?? 2000,
            _ => 0
        };
        CurrentState.resortValue += Mathf.Max(0, gain);
    }

    private bool applicationPaused;
    public bool CanTransferStaff => !applicationPaused && Time.timeScale > 0f;
    public bool CanHireStaff => CurrentState != null && CanTransferStaff &&
        WaveManager.Instance != null && WaveManager.Instance.IsAwaitingWave;

    // BRYN-38: each manager belongs to one building. Specialists are resort-wide.
    public float ManagerSpeedMultiplier => config != null ? config.managerSpeedMultiplier : 1.2f;

    private static bool IsSpecialist(StaffRole role) =>
        role == StaffRole.Butler || role == StaffRole.Captain;

    public int RoleCost(StaffRole role)
    {
        if (IsSpecialist(role)) return config != null ? config.specialistCost : 1000;
        return config != null ? config.managerCost : 800;
    }

    public bool CanHireRole(StaffRole role)
    {
        if (!CanHireStaff || role == StaffRole.None || CurrentState.HasRole(role) ||
            CurrentState.coins < RoleCost(role)) return false;

        if (IsSpecialist(role)) return true;
        foreach (BuildingState building in CurrentState.buildings)
            if (building != null && building.isActive && building.ManagerRole == role) return true;
        return false;
    }

    public bool TryHireRole(StaffRole role, int quotedCost)
    {
        if (!CanHireRole(role) || quotedCost != RoleCost(role)) return false;

        CurrentState.coins -= quotedCost;
        CurrentState.hiredRoles.Add(role);
        SaveGame();
        return true;
    }

    // BRYN-140/141: the resort limit counts both free and paid workers.
    public int WorkerLimit
    {
        get
        {
            int slots = CurrentState.TotalWorkerSlots;
            float ratio = config != null ? config.workerCapRatio : 0.8f;
            return Mathf.Clamp(Mathf.FloorToInt(slots * ratio), 0, Mathf.Max(0, slots - 1));
        }
    }

    public int NextWorkerCost => (config != null ? config.firstWorkerCost : 400)
        + CurrentState.hiredWorkerCount * (config != null ? config.workerCostIncrease : 200);

    public bool CanHireWorker(BuildingState target)
    {
        return CanHireStaff && target != null && target.isActive &&
            CurrentState.buildings.Contains(target) && CurrentState.WorkersAt(target) < target.workerSlots &&
            CurrentState.workerCount < WorkerLimit && CurrentState.coins >= NextWorkerCost;
    }

    public bool TryHireWorker(BuildingState target, int quotedCost)
    {
        if (!CanHireWorker(target) || quotedCost != NextWorkerCost) return false;

        CurrentState.coins -= quotedCost;
        CurrentState.workerAssignments.Add(target.type);
        CurrentState.hiredWorkerCount++;
        CurrentState.workerCount++;
        SaveGame();
        return true;
    }

    public bool TryTransferStaff(BuildingState source, BuildingState target)
    {
        if (CurrentState == null || !CurrentState.TryTransferWorker(source, target, !CanTransferStaff))
        {
            return false;
        }
        SaveGame();
        return true;
    }

    // BRYN-80/81: nastavenia hry pre ostatné skripty (môže byť null, ak config nie je priradený).

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (SaveSystem.HasSave())
        {
            CurrentState = SaveSystem.Load();
            CurrentState?.vip.ValidateOffer(CurrentState.reputationXp, config);
        }

        if (CurrentState == null)
        {
            InitializeNewGame();
        }

        Debug.Log(
            $"Game loaded: Coins={CurrentState.coins}, " +
            $"Energy={CurrentState.energy}, " +
            $"ResortValue={CurrentState.resortValue}, " +
            $"Buildings={CurrentState.buildings.Count}, " +
            $"Workers={CurrentState.workerCount}"
        );
    }

    public void InitializeNewGame()
    {
        if (config == null)
        {
            Debug.LogWarning("GameManager: GameConfig is not assigned, using default starting values.");
        }

        int startingCoins = config != null ? config.startingCoins : DefaultStartingCoins;
        int startingEnergy = config != null ? config.startingEnergy : DefaultStartingEnergy;

        CurrentState = new GameState(
            startingCoins,
            startingEnergy,
            startingResortValue
        );

        SaveGame();
        Debug.Log("New game initialized.");
    }

    public void SaveGame()
    {
        if (CurrentState != null)
        {
            // BRYN-51: spolu so stavom hry sa uloží aj priebeh rozbehnutej vlny.
            if (WaveManager.Instance != null)
            {
                CurrentState.wave = WaveManager.Instance.CaptureSnapshot();
            }
            SaveSystem.Save(CurrentState);
        }
    }

    // BRYN-51: pauza hry. Pri zatvorení alebo skrytí hry sa zastaví herný čas (timeScale = 0), takže stoja
    // všetky časovače na Time.deltaTime, Time.time a WaitForSeconds: vlna, hostia, vybavovanie, loď.
    // Po návrate hra pokračuje od miesta, kde skončila, a čas na pozadí sa nepripočíta (žiadny offline príjem).
    // Ukladanie ani časovače na realtime (hudba, animácia počítadiel) to nerozbije, tie od timeScale nezávisia.
    private float timeScaleBeforePause = 1f;

    public bool IsPaused => applicationPaused;

    public void SetPaused(bool paused)
    {
        if (paused == applicationPaused)
        {
            return;
        }

        applicationPaused = paused;
        if (paused)
        {
            SaveGame(); // uloženie sa pri pozastavení vykoná vždy
            timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }
        else
        {
            Time.timeScale = timeScaleBeforePause;
        }

        AudioListener.pause = paused;
    }

    private void OnApplicationPause(bool paused)
    {
        SetPaused(paused);
    }

#if !UNITY_EDITOR
    // Na zariadení: strata fokusu (napr. Android) pauzuje rovnako. V Editore by pauzovalo pri každom
    // kliknutí mimo okna Game, preto sa tam testuje klávesou (GameStateTester).
    private void OnApplicationFocus(bool hasFocus)
    {
        SetPaused(!hasFocus);
    }
#endif

    // Pri zničení manažéra (napr. zastavenie Play počas pauzy) vrátime čas a zvuk do normálu.
    private void OnDestroy()
    {
        if (Instance == this && applicationPaused)
        {
            Time.timeScale = timeScaleBeforePause;
            AudioListener.pause = false;
        }
    }

    private void OnApplicationQuit()
    {
        SaveGame();
    }
}
