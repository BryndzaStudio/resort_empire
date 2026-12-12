
using System.Collections.Generic;
using UnityEngine;

public static class GuestNeedAssigner
{
    // BRYN-45: Najviac potrieb na hosťa v jednej vlne. Hosť dostane 1 až toľko rôznych potrieb,
    // nie však viac, než je potrieb odomknutých budov. Hodnota sa mení len tu.
    public const int MaxNeedsPerGuest = 3;

    // BRYN-41: Assign a random need supported by an active building.
    public static bool TryAssignNeed(GameState gameState, out GuestNeed need)
    {
        need = default;

        List<GuestNeed> availableNeeds = GetAvailableNeeds(gameState);
        if (availableNeeds.Count == 0)
        {
            return false;
        }

        need = availableNeeds[Random.Range(0, availableNeeds.Count)];
        return true;
    }

    // BRYN-45: Pridelí hosťovi 1 až MaxNeedsPerGuest rôznych potrieb v náhodnom poradí.
    public static bool TryAssignNeeds(GameState gameState, out List<GuestNeed> needs)
    {
        needs = new List<GuestNeed>();

        List<GuestNeed> availableNeeds = GetAvailableNeeds(gameState);
        if (availableNeeds.Count == 0)
        {
            return false;
        }

        int count = Random.Range(1, Mathf.Min(MaxNeedsPerGuest, availableNeeds.Count) + 1);
        for (int i = 0; i < count; i++)
        {
            int pick = Random.Range(0, availableNeeds.Count);
            needs.Add(availableNeeds[pick]);
            availableNeeds.RemoveAt(pick);
        }

        return true;
    }

    // Potreby aktívnych budov, každá len raz.
    private static List<GuestNeed> GetAvailableNeeds(GameState gameState)
    {
        List<GuestNeed> availableNeeds = new List<GuestNeed>();

        if (gameState == null || gameState.buildings == null)
        {
            return availableNeeds;
        }

        foreach (BuildingState building in gameState.buildings)
        {
            if (building == null || !building.isActive)
            {
                continue;
            }

            // BRYN-42: potrebu určuje mapa v GuestNeeds, tu sa berú len aktívne budovy.
            if (GuestNeeds.TryGetNeed(building.type, out GuestNeed buildingNeed))
            {
                AddUnique(availableNeeds, buildingNeed);
            }
        }

        return availableNeeds;
    }

    private static void AddUnique(List<GuestNeed> needs, GuestNeed need)
    {
        if (!needs.Contains(need))
        {
            needs.Add(need);
        }
    }
}
