
using UnityEngine;

public class GameStateTester : MonoBehaviour
{
#if UNITY_EDITOR
    public static bool TestingUpgrades { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetUpgradeTest() => TestingUpgrades = false;

    private static void EnableUpgradeTest(bool maxLevel)
    {
        var state = GameManager.Instance.CurrentState;
        TestingUpgrades = true;
        state.coins = Mathf.Max(state.coins, 20000);
        foreach (var building in state.buildings)
        {
            building.isActive = true;
            if (maxLevel) building.level = 5;
        }
        state.EnsureStaffing();
        Debug.Log("Test vylepšení do LV5. Ukladanie je vypnuté do konca Play Mode.");
    }

    private void Update()
    {
        int boat = Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1) ? 0
            : Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2) ? 1
            : Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3) ? 2 : -1;
        bool sail = Input.GetKeyDown(KeyCode.T);
        if (boat >= 0 || sail || Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0))
        {
            var controller = FindAnyObjectByType<BoatController>();
            if (controller != null) controller.PreviewBoat(boat, sail);
        }

        // F9 uses the same save guard as F8 and jumps straight to three worker slots.
        bool maxLevel = Input.GetKeyDown(KeyCode.F9);
        if (Input.GetKeyDown(KeyCode.F8) || maxLevel)
            EnableUpgradeTest(maxLevel);

        if (Input.GetKeyDown(KeyCode.C))
        {
            GameManager.Instance.CurrentState.coins += 100;
            Debug.Log("Added 100 coins.");
        }

        if (Input.GetKeyDown(KeyCode.Q))
        {
            GameManager.Instance.CurrentState.energy -= 10;
            Debug.Log("Removed 10 energy.");
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            GameManager.Instance.CurrentState.energy -= 10;
            Debug.Log("Removed 10 energy.");
        }

        if (Input.GetKeyDown(KeyCode.S))
        {
            GameManager.Instance.SaveGame();
            Debug.Log("Saved game manually.");
        }

        // L cyklicky prepína dostupné úrovne.
        if (Input.GetKeyDown(KeyCode.L))
        {
            var buildings = GameManager.Instance.CurrentState.buildings;
            int current = buildings.Find(b => b.type == BuildingType.Reception)?.level ?? 1;
            foreach (var building in buildings)
            {
                building.level = TestingUpgrades ? current % 5 + 1 : building.level % 3 + 1;
            }
            // Cycling back to a lower level can remove occupied worker slots.
            GameManager.Instance.CurrentState.EnsureStaffing();
            Debug.Log("Changed level of all buildings.");
        }

        // BRYN-21: testovanie staveniska: B prepne bazén a bungalovy medzi stavenisko a hotovú budovu.
        if (Input.GetKeyDown(KeyCode.B))
        {
            foreach (var building in GameManager.Instance.CurrentState.buildings)
            {
                if (building.type == BuildingType.Pool || building.type == BuildingType.Bungalows)
                {
                    building.isActive = !building.isActive;
                }
            }
            GameManager.Instance.CurrentState.EnsureStaffing();
            Debug.Log("Toggled pool and bungalows.");
        }

        // Test a legal transfer without hiring a worker.
        if (Input.GetKeyDown(KeyCode.W))
        {
            var state = GameManager.Instance.CurrentState;
            var source = state.buildings.Find(b => state.IsStaffed(b));
            var target = state.buildings.Find(b => state.CanTransferWorker(source, b, false));
            GameManager.Instance.TryTransferStaff(source, target);
        }

        // BRYN-51: simulácia zatvorenia hry v Editore: K prepne pozastavenie / obnovenie (ako na Androide).
        if (Input.GetKeyDown(KeyCode.K))
        {
            GameManager manager = GameManager.Instance;
            manager.SetPaused(!manager.IsPaused);
            Debug.Log(manager.IsPaused ? "Hra pozastavená (timeScale = 0)." : "Hra obnovená.");
        }

        // F zrýchli hru 10x a späť, aby sa pri testovaní nemuselo čakať na koniec vlny.
        if (Input.GetKeyDown(KeyCode.F) && !GameManager.Instance.IsPaused)
        {
            Time.timeScale = Time.timeScale > 1f ? 1f : 10f;
            Debug.Log($"Rýchlosť hry: {Time.timeScale}x");
        }

        // BRYN-26: dočasné testovanie odomykania: N pridá jednu dokončenú vlnu.
        if (Input.GetKeyDown(KeyCode.N))
        {
            var state = GameManager.Instance.CurrentState;
            state.wavesCompleted++;
            Debug.Log($"Waves completed: {state.wavesCompleted}");
        }

        // BRYN-56/57: R spustí Sudden rush hneď (počas bežiacej vlny).
        if (Input.GetKeyDown(KeyCode.R))
        {
            if (SuddenRush.Instance != null)
            {
                SuddenRush.Instance.TriggerNow();
            }
        }

        // BRYN-147: material rewards are a separate story. Only grant test stock in no-save mode.
        if (TestingUpgrades && Input.GetKeyDown(KeyCode.M))
        {
            GameState state = GameManager.Instance.CurrentState;
            state.materials += 10;
            Debug.Log($"Materials: {state.materials}");
        }

        // BRYN-82: test reputation thresholds without changing the saved game.
        if (TestingUpgrades && Input.GetKeyDown(KeyCode.X))
        {
            var state = GameManager.Instance.CurrentState;
            state.reputationXp += 50;
            Debug.Log($"Reputation: {state.reputationXp} XP");
        }

        // BRYN-143: cycle unlocked offers only in the existing no-save test mode.
        if (Input.GetKeyDown(KeyCode.V) && TestingUpgrades)
        {
            var state = GameManager.Instance.CurrentState;
            state.vip.decision = VipDecision.Pending;
            state.vip.OnWaveCompleted(state.reputationXp, GameManager.Instance.Config);
        }

        if (Input.GetKeyDown(KeyCode.P))
        {
            var state = GameManager.Instance.CurrentState;

            Debug.Log(
                $"Coins: {state.coins}, " +
                $"Materials: {state.materials}, " +
                $"Energy: {state.energy}, " +
                $"Resort Value: {state.resortValue}, " +
                $"Reputation: {state.reputationXp} XP, " +
                $"Workers: {state.workerCount}/{GameManager.Instance.WorkerLimit}, " +
                $"Paid hires: {state.hiredWorkerCount}, next cost: {GameManager.Instance.NextWorkerCost}, " +
                $"Managers and VIP specialists: {string.Join(", ", state.hiredRoles)}, " +
                $"VIP: {state.vip.guest} ({state.vip.decision}), " +
                $"Waves completed: {state.wavesCompleted}"
            );

            foreach (var building in state.buildings)
            {
                Debug.Log(
                    $"Building: {building.type}, " +
                    $"Level: {building.level}, " +
                    $"Workers: {state.WorkersAt(building)}/{building.workerSlots}, " +
                    $"Active: {building.isActive}"
                );
            }
        }
    }
#endif
}
