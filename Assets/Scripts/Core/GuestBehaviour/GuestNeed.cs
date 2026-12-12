
using System.Collections.Generic;

public enum GuestNeed
{
    Food,
    Drink,
    Room,
    // BRYN-42: nové potreby sa pridávajú len na koniec.
    Relax,
    OceanView
}

// BRYN-42: Jediné miesto, ktoré určuje, akú potrebu uspokojuje ktorá budova.
// Nová budova = jeden riadok tu. Hostia dostanú potrebu len od aktívnych (odomknutých) budov,
// takže po dokončení budovy sa potreba začne prideľovať sama (rieši to GuestNeedAssigner).
public static class GuestNeeds
{
    private static readonly Dictionary<BuildingType, GuestNeed> NeedByBuilding =
        new Dictionary<BuildingType, GuestNeed>
        {
            { BuildingType.Restaurant, GuestNeed.Food },
            { BuildingType.BeachBar, GuestNeed.Drink },
            { BuildingType.Reception, GuestNeed.Room },
            { BuildingType.Pool, GuestNeed.Relax },
            { BuildingType.Bungalows, GuestNeed.OceanView }
        };

    public static bool TryGetNeed(BuildingType building, out GuestNeed need)
    {
        return NeedByBuilding.TryGetValue(building, out need);
    }
}
