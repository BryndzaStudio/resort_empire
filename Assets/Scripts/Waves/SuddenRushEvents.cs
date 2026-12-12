using System;
using UnityEngine;

// BRYN-56/57: udalosti mini-eventu Sudden rush (v štýle WaveEvents). Vyvoláva ich SuddenRush,
// UI (BRYN-58/59/60) sa na ne neskôr prihlási.
public static class SuddenRushEvents
{
    // Nával začal: do cieľovej budovy (bez personálu) prídu hostia navyše.
    public static event Action<BuildingType> SuddenRushStarted;

    // Nával skončil: posledný hosť navyše sa objavil na móle.
    public static event Action SuddenRushEnded;

    // Static events survive between Play sessions when Reload Domain is off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        SuddenRushStarted = null;
        SuddenRushEnded = null;
    }

    public static void RaiseStarted(BuildingType target)
    {
        SuddenRushStarted?.Invoke(target);
    }

    public static void RaiseEnded()
    {
        SuddenRushEnded?.Invoke();
    }
}
