
using System;
using System.Collections.Generic;

[Serializable]
public class GameState
{
    public const int StartingBuildingLevel = 1;

    public int coins;
    public int materials;
    public int energy;
    public int resortValue;
    // BRYN-129: cumulative XP. Older saves start at zero.
    public int reputationXp;
    public List<BuildingState> buildings;
    public int workerCount;
    // BRYN-140/141: only paid hires raise the price. Legacy saves start at zero.
    public int hiredWorkerCount;
    // One entry per worker. Repeated building IDs represent workers sharing a building.
    public List<BuildingType> workerAssignments;
    // BRYN-38: managers and VIP specialists never occupy worker slots.
    public List<StaffRole> hiredRoles = new List<StaffRole>();

    public bool HasRole(StaffRole role) => hiredRoles.Contains(role);

    // BRYN-26: počet dokončených vĺn (míľnik na odomknutie budov). Starý save ho nemá, preto začína na 0.
    public int wavesCompleted;

    // BRYN-143: old saves start with the first invitation.
    public VipInvitation vip = new VipInvitation();

    public bool TrySupplyVipRequest(int index, int quotedCost)
    {
        if (vip.decision != VipDecision.Accepted || index < 0 || index >= vip.requests.Length)
            return false;
        var request = vip.requests[index];
        int cost = VipOffer.For(vip.guest).requests[index].materials;
        if (request.status != VipRequestStatus.Missing || cost != quotedCost || materials < cost)
            return false;

        materials -= cost;
        request.status = VipRequestStatus.Ready;
        return true;
    }

    // BRYN-51: priebeh rozbehnutej vlny (po vypnutí a zapnutí hry vlna pokračuje). Starý save ho nemá = žiadna vlna.
    public WaveSnapshot wave = new WaveSnapshot();

    public GameState(int startingCoins, int startingEnergy, int startingResortValue)
    {
        coins = startingCoins;
        energy = startingEnergy;
        resortValue = startingResortValue;

        // BRYN-11: the three starting buildings are active and at level 1.
        buildings = new List<BuildingState>
        {
            new BuildingState(BuildingType.Restaurant),
            new BuildingState(BuildingType.BeachBar),
            new BuildingState(BuildingType.Reception)
        };

        // BRYN-21: ostatné budovy (bazén, bungalovy) ešte nie sú dokončené, zobrazia sa ako stavenisko.
        EnsureAllBuildings();
        EnsureStaffing();
    }

    public int WorkersAt(BuildingState building)
    {
        if (building == null || !building.isActive || !buildings.Contains(building) || workerAssignments == null)
            return 0;

        int count = 0;
        foreach (BuildingType type in workerAssignments)
            if (type == building.type) count++;
        return count;
    }

    public bool IsStaffed(BuildingState building) => WorkersAt(building) > 0;

    public int TotalWorkerSlots
    {
        get
        {
            int slots = 0;
            foreach (BuildingState building in buildings)
                if (building != null && building.isActive) slots += building.workerSlots;
            return slots;
        }
    }

    // BRYN-35: repair legacy saves once, preserving valid assignments and all resources.
    public void EnsureStaffing()
    {
        if (workerAssignments == null) workerAssignments = new List<BuildingType>();
        int activeCount = buildings.FindAll(b => b != null && b.isActive).Count;
        int baseWorkers = Math.Max(0, activeCount - 1);
        // Keep paid workers on unlock even when the rounded hiring limit hasn't risen.
        // The editor can also lower levels, so always leave at least one slot free.
        hiredWorkerCount = Math.Clamp(hiredWorkerCount, 0, TotalWorkerSlots - activeCount);
        workerCount = baseWorkers + hiredWorkerCount;
        // Keep assignments in save order, including valid second and third workers.
        var freeSlots = new Dictionary<BuildingType, int>();
        foreach (BuildingState building in buildings)
            if (building != null && building.isActive) freeSlots[building.type] = building.workerSlots;

        workerAssignments.RemoveAll(type =>
        {
            if (!freeSlots.TryGetValue(type, out int remaining) || remaining == 0) return true;
            freeSlots[type] = remaining - 1;
            return false;
        });
        while (workerAssignments.Count > workerCount)
        {
            workerAssignments.RemoveAt(workerAssignments.Count - 1);
        }
        foreach (BuildingState building in buildings)
        {
            if (workerAssignments.Count >= workerCount) break;
            if (building != null && building.isActive && !workerAssignments.Contains(building.type))
            {
                workerAssignments.Add(building.type);
                freeSlots[building.type]--;
            }
        }
        // Paid hires may need a second or third slot after repairing assignments.
        foreach (var slot in freeSlots)
        {
            for (int i = 0; i < slot.Value && workerAssignments.Count < workerCount; i++)
                workerAssignments.Add(slot.Key);
        }
    }

    public bool CanTransferWorker(BuildingState source, BuildingState target, bool paused)
    {
        return !paused && source != target && IsStaffed(source) && target != null &&
            target.isActive && buildings.Contains(target) && WorkersAt(target) < target.workerSlots;
    }

    // BRYN-33/34/36: move exactly one worker between unlocked buildings for free.
    public bool TryTransferWorker(BuildingState source, BuildingState target, bool paused)
    {
        if (!CanTransferWorker(source, target, paused)) return false;
        workerAssignments[workerAssignments.IndexOf(source.type)] = target.type;
        return true;
    }

    // New unlocks bring their worker; the previous empty building stays empty.
    public void ActivateBuilding(BuildingState building)
    {
        if (building == null || building.isActive || !buildings.Contains(building)) return;
        building.isActive = true;
        if (workerAssignments == null) workerAssignments = new List<BuildingType>();
        workerAssignments.Add(building.type);
        EnsureStaffing();
    }

    // BRYN-21: doplní budovy, ktoré v zozname chýbajú (napr. starý save), ako nedokončené (isActive = false).
    // Existujúce budovy sa nemenia.
    public void EnsureAllBuildings()
    {
        if (buildings == null)
        {
            buildings = new List<BuildingState>();
        }

        foreach (BuildingType type in Enum.GetValues(typeof(BuildingType)))
        {
            if (!buildings.Exists(b => b.type == type))
            {
                buildings.Add(new BuildingState(type) { isActive = false });
            }
        }
    }
}
