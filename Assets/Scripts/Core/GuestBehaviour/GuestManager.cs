using System;
using System.Collections.Generic;
using UnityEngine;

public class GuestManager : MonoBehaviour
{
    public static GuestManager Instance { get; private set; }

    // BRYN-81: hosť vošiel do budovy a začína sa jeho obsluha. Posiela hosťa, budovu
    // a čas čakania v sekundách (od príchodu na ostrov po začiatok obsluhy, bez času obsluhy).
    public static event Action<GuestState, BuildingState, float> GuestServiceStarted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        GuestServiceStarted = null;
    }

    private sealed class BuildingRuntime
    {
        public BuildingGuestQueue queue;
        public BuildingView view;
    }

    private sealed class Visit
    {
        public GuestState state;
        public GuestController view;
        public BuildingRuntime building;
        public bool serving;
        public float serviceProgress;
        public bool waitingLogged; // BRYN-46: varovanie o chýbajúcej budove sa vypíše len raz
    }

    private readonly List<GuestState> guests = new List<GuestState>();
    private readonly List<Visit> visits = new List<Visit>();
    private readonly List<BuildingRuntime> buildings = new List<BuildingRuntime>();
    private int nextGuestId = 1;
    private WaveManager registeredWave;

    public IReadOnlyList<GuestState> Guests => guests;
    public int WaitingGuestCount
    {
        get
        {
            int count = 0;
            foreach (BuildingRuntime building in buildings)
                count += building.queue.WaitingCount;
            return count;
        }
    }

    // BRYN-63: Get the number of waiting guests
    // in a specific building.
    public int GetWaitingGuestCount(BuildingState state)
    {
        BuildingRuntime building =
            buildings.Find(b => b.queue.Building == state);

        return building != null
            ? building.queue.WaitingCount
            : 0;
    }

    // BRYN-62: Get the view of a registered building.
    public BuildingView GetBuildingView(BuildingState state)
    {
        BuildingRuntime building =
            buildings.Find(b => b.queue.Building == state);

        return building != null ? building.view : null;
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
        RegisterWithWave();
    }

    private void Start()
    {
        RegisterWithWave();
        SyncQueueCount();
    }

    private void RegisterWithWave()
    {
        if (Instance != this || registeredWave == WaveManager.Instance) return;
        if (registeredWave != null) registeredWave.UnregisterQueue(AreVisitsComplete);
        registeredWave = WaveManager.Instance;
        if (registeredWave != null) registeredWave.RegisterQueue(AreVisitsComplete);
    }

    private bool AreVisitsComplete()
    {
        // The waiting counter excludes occupants, but the wave must finish their service too.
        return visits.Count == 0;
    }

    private void OnDisable()
    {
        if (registeredWave != null) registeredWave.UnregisterQueue(AreVisitsComplete);
        registeredWave = null;
        if (Instance != this) return;

        // Release only places owned by these visits; unrelated saved occupancy is untouched.
        foreach (BuildingRuntime building in buildings) building.queue.Clear();
        foreach (Visit visit in visits)
            if (visit.view != null) Destroy(visit.view.gameObject);
        visits.Clear();
        guests.Clear();
        SyncQueueCount();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // IslandView creates and configures building views before the first guest arrives.
    public void RegisterBuilding(BuildingView view)
    {
        if (view == null || view.State == null) return;
        BuildingRuntime existing = buildings.Find(b => b.queue.Building == view.State);
        if (existing != null)
        {
            existing.view = view;
            return;
        }
        buildings.Add(new BuildingRuntime { queue = new BuildingGuestQueue(view.State), view = view });
    }

    // BRYN-41/43: the boat assigns a need at spawn, but a place is reserved only at the island.
    public void RegisterGuest(GuestController guest)
    {
        if (guest == null || FindVisit(guest) != null) return;
        GameManager manager = GameManager.Instance;
        if (manager == null || manager.CurrentState == null)
        {
            Debug.LogWarning("Guest registration failed: no game state.");
            return;
        }
        // BRYN-47: počas vlny sa potreby berú z plánu vlny (také, aké ukázal panel pred štartom).
        // BRYN-45: inak má hosť 1 až MaxNeedsPerGuest náhodných potrieb a vybavuje ich postupne.
        List<GuestNeed> needs = null;
        bool planned = WaveManager.Instance != null && WaveManager.Instance.TryTakePlannedNeeds(out needs);
        if (!planned && !GuestNeedAssigner.TryAssignNeeds(manager.CurrentState, out needs))
        {
            Debug.LogWarning("No compatible building for guest need.");
            return;
        }

        var state = new GuestState(nextGuestId++, needs);
        guests.Add(state);
        visits.Add(new Visit { state = state, view = guest });
        GuestNeedIcon icon = guest.GetComponent<GuestNeedIcon>();
        if (icon != null) icon.ShowNeed(state.need);
        else Debug.LogWarning("Guest prefab is missing GuestNeedIcon.");
        Debug.Log($"BRYN-41/43/45: Guest {state.id} needs {string.Join(", ", needs)}");
    }

    // Called before OnGuestArrived so the wave sees the last arrival's queue membership.
    public bool ArriveGuest(GuestController guest)
    {
        if (!isActiveAndEnabled) return false;
        Visit visit = FindVisit(guest);
        if (visit == null) return false;
        if (visit.building != null) return true;
        if (visit.state.arrivedAt < 0f) visit.state.arrivedAt = Time.time; // BRYN-81

        // BRYN-46: hosť, ktorému sa zatiaľ nenašla budova, neodíde. Ostane čakať a Update to skúša znova.
        AssignToBuilding(visit);
        return true;
    }

    // BRYN-45: vyberie budovu pre práve riešenú potrebu hosťa a zaradí ho tam (do budovy alebo do radu).
    // Používa sa pri príchode na ostrov aj pri prechode na ďalšiu potrebu.
    private bool AssignToBuilding(Visit visit)
    {
        BuildingRuntime destination = null;
        foreach (BuildingRuntime building in buildings)
        {
            BuildingState state = building.queue.Building;
            if (building.view == null || !state.isActive ||
                !BuildingGuestQueue.SupportsNeed(state.type, visit.state.need)) continue;
            if (destination == null) destination = building;
            if (state.occupied < state.capacity && building.queue.WaitingCount == 0)
            {
                destination = building;
                break;
            }
        }
        if (destination == null)
        {
            if (!visit.waitingLogged)
            {
                visit.waitingLogged = true;
                Debug.LogWarning($"Guest {visit.state.id}: no active building view for {visit.state.need}, guest waits.");
            }
            return false;
        }

        GuestAdmission admission = destination.queue.Assign(visit.state);
        if (admission == GuestAdmission.Rejected) return false;
        visit.waitingLogged = false;
        visit.building = destination;
        if (admission == GuestAdmission.Entered) SendIntoBuilding(visit);
        else PositionQueue(destination);
        SyncQueueCount();
        return true;
    }

    private void SendIntoBuilding(Visit visit)
    {
        if (visit.view == null || visit.building.view == null) return;
        visit.view.MoveTo(visit.building.view.GuestEntrancePosition, () =>
        {
            if (!isActiveAndEnabled || visit.view == null || visit.building.view == null) return;
            visit.serving = true;
            visit.serviceProgress = 0f;
            visit.view.gameObject.SetActive(false);
            // BRYN-81: čakanie končí začiatkom obsluhy (čas obsluhy sa do spokojnosti nepočíta).
            float wait = visit.state.arrivedAt >= 0f ? Time.time - visit.state.arrivedAt : 0f;
            GuestServiceStarted?.Invoke(visit.state, visit.building.queue.Building, wait);
        });
    }

    private void PositionQueue(BuildingRuntime building)
    {
        if (building.view == null) return;
        for (int i = 0; i < building.queue.WaitingGuests.Count; i++)
        {
            Visit visit = FindVisit(building.queue.WaitingGuests[i]);
            if (visit != null && visit.view != null)
                visit.view.MoveTo(building.view.GetQueuePosition(i));
        }
    }

    private void Update()
    {
        for (int i = visits.Count - 1; i >= 0; i--)
        {
            Visit visit = visits[i];
            if (visit.view == null || (visit.building != null && visit.building.view == null))
            {
                CancelVisit(visit);
                continue;
            }

            // BRYN-46: hosť, ktorý došiel na ostrov a ešte nemá budovu, to skúša znova a nikdy neodíde.
            if (visit.building == null)
            {
                if (visit.state.arrivedAt >= 0f) AssignToBuilding(visit);
                continue;
            }

            if (!visit.serving) continue;
            visit.serviceProgress += Time.deltaTime / visit.building.view.ServiceSeconds;
            if (visit.serviceProgress >= 1f) CompleteVisit(visit);
        }

        // Also handles a capacity increase while guests are already waiting.
        foreach (BuildingRuntime building in buildings)
        {
            if (building.view == null) continue;
            bool moved = false;
            while (building.queue.TryAdmitNext(out GuestState next))
            {
                Visit visit = FindVisit(next);
                if (visit != null) SendIntoBuilding(visit);
                moved = true;
            }
            if (moved) PositionQueue(building);
        }
        SyncQueueCount();
    }

    private void CompleteVisit(Visit visit)
    {
        BuildingRuntime finished = visit.building;
        if (!finished.queue.CompleteService(visit.state, out GuestState next)) return;

        // BRYN-45: ak má hosť ďalšiu potrebu, ide k ďalšej budove a nepočíta sa ako vybavený.
        if (AdvanceToNextNeed(visit))
        {
            PromoteNext(finished, next);
            return;
        }

        visits.Remove(visit);
        guests.Remove(visit.state);
        if (GuestStatistics.Instance != null) GuestStatistics.Instance.GuestServed();
        if (visit.view != null) Destroy(visit.view.gameObject);
        PromoteNext(finished, next);
    }

    // BRYN-45: hosť, ktorému práve skončila obsluha, sa objaví pri budove a ide za ďalšou potrebou.
    // BRYN-46: potrebu nikdy nepreskočí. Ak sa budova nenájde hneď, hosť čaká a Update to skúša znova.
    // Vráti false, ak už nemá čo vybavovať.
    private bool AdvanceToNextNeed(Visit visit)
    {
        if (visit.view == null || !visit.state.NextNeed()) return false;

        visit.building = null;
        visit.serving = false;
        visit.serviceProgress = 0f;
        visit.state.arrivedAt = Time.time; // BRYN-81: čakanie sa počíta od novej potreby

        visit.view.gameObject.SetActive(true);
        GuestNeedIcon icon = visit.view.GetComponent<GuestNeedIcon>();
        if (icon != null) icon.ShowNeed(visit.state.need);

        AssignToBuilding(visit);
        return true;
    }

    // Destroying a waiting/arriving guest cannot strand a queue or inflate "served".
    public void UnregisterGuest(GuestController guest)
    {
        Visit visit = FindVisit(guest);
        if (visit != null) CancelVisit(visit);
    }

    private void CancelVisit(Visit visit)
    {
        GuestState next = null;
        if (visit.building != null) visit.building.queue.Cancel(visit.state, out next);
        visits.Remove(visit);
        guests.Remove(visit.state);
        if (visit.view != null) Destroy(visit.view.gameObject);
        if (visit.building != null) PromoteNext(visit.building, next);
    }

    private void PromoteNext(BuildingRuntime building, GuestState next)
    {
        Visit visit = next != null ? FindVisit(next) : null;
        if (visit != null) SendIntoBuilding(visit);
        PositionQueue(building);
        SyncQueueCount();
    }

    private Visit FindVisit(GuestController guest)
    {
        return visits.Find(v => ReferenceEquals(v.view, guest));
    }

    private Visit FindVisit(GuestState state)
    {
        return visits.Find(v => v.state == state);
    }

    private void SyncQueueCount()
    {
        if (GuestStatistics.Instance != null)
            GuestStatistics.Instance.SetQueueCount(WaitingGuestCount);
    }
}
