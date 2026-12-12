// BRYN-55: Po každej vlne hra navrhne najbližší logický upgrade podľa toho, kde bol počas vlny
// najväčší problém – najdlhší bottleneck (budova s najdlhším priemerným čakaním spomedzi bottleneckov,
// BRYN-83/84). Návrh sa ukáže na obrazovke s výsledkom (ResultScreen).
// Poradie návrhov pre túto budovu:
//   1. nemá personál     -> presunúť tam pracovníka (zadarmo, BRYN-33/36; budova bez personálu obsluhuje pomalšie)
//   2. nie je na max. leveli -> vylepšiť na ďalší level (viac miest, BRYN-24/28), s cenou a koľko mincí chýba
//   3. je na max. leveli    -> použiť na ňu boost počas ďalšej vlny (BRYN-72)
// Ak vo vlne nebol žiadny bottleneck, nič netreba vylepšovať.
public static class UpgradeAdvisor
{
    public static string Suggest(WaveResult result, GameState state)
    {
        if (result == null || state == null)
        {
            return string.Empty;
        }

        // Najdlhší bottleneck.
        BuildingWaveResult worst = null;
        foreach (BuildingWaveResult building in result.buildings)
        {
            if (building.isBottleneck && (worst == null || building.averageWaitSeconds > worst.averageWaitSeconds))
            {
                worst = building;
            }
        }

        if (worst == null)
        {
            return "Všade sa čakalo krátko – zatiaľ netreba nič vylepšovať.";
        }

        BuildingState target = state.buildings.Find(b => b.type == worst.type);
        string name = WaveRating.DisplayName(worst.type);
        if (target == null)
        {
            return string.Empty;
        }

        bool plural = worst.type == BuildingType.Bungalows; // "Bungalovy" sú v množnom čísle

        if (!state.IsStaffed(target))
        {
            return $"{name} {(plural ? "nemajú" : "nemá")} personál – presuň tam pracovníka (zadarmo).";
        }

        int cost = BuildingState.UpgradeCost(target.level);
        if (cost < 0)
        {
            return $"{name} {(plural ? "sú" : "je")} na maximálnom leveli – v ďalšej vlne použi boost na túto budovu.";
        }

        string suggestion = $"Vylepši {AccusativeName(worst.type)} na level {target.level + 1} za {cost} mincí";
        int missing = cost - state.coins;
        return missing > 0 ? $"{suggestion} (chýba ti {missing})." : suggestion + ".";
    }

    // Názov budovy v 4. páde (koho? čo?) pre vetu "Vylepši ...". Ostatné názvy sú v 4. páde rovnaké.
    private static string AccusativeName(BuildingType type)
    {
        return type switch
        {
            BuildingType.Restaurant => "Reštauráciu",
            BuildingType.Reception => "Recepciu",
            _ => WaveRating.DisplayName(type)
        };
    }
}
