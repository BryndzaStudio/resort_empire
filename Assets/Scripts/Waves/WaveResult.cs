
using System;
using System.Collections.Generic;
using UnityEngine;

// BRYN-52/54: Results of a completed wave.
// BRYN-80/81: Guest satisfaction and star rating.
// BRYN-83/84: Individual building performance.
// BRYN-69: Calculated coin rewards.
[Serializable]
public class WaveResult
{
    // Basic wave information
    public int guestsArrived;
    public int coinsEarned;
    public float durationSeconds;
    public float finishedAtRealtime;

    // BRYN-80/81: Satisfaction and rating
    public int guestsRated;
    public float satisfaction;
    public int stars;
    // BRYN-85: visual departures only; never deducted from served guests or rewards.
    public int unhappyDepartures;

    // BRYN-83/84: Building performance
    public List<BuildingWaveResult> buildings =
        new List<BuildingWaveResult>();

    // BRYN-69: Coin reward calculation
    public int guestsServed;
    public int calculatedCoinReward;
    // BRYN-71: Energy actually awarded after the wave.
    public int energyEarned;
    // BRYN-123: snapshot after the wave reward has been credited.
    public int resortValueEarned;
    public int resortValueTotal;
    public int reputationXpEarned;
}

// BRYN-85: nespokojný hosť, ktorý pred vyhodnotením vlny odíde na loď. Vyjde z budovy, kde ho obslúžili.
[Serializable]
public class DepartingGuest
{
    public string spriteName;
    public Vector2 position;
}

// BRYN-83/84: Results for an individual building.
[Serializable]
public class BuildingWaveResult
{
    public BuildingType type;
    public int guests;
    public float averageWaitSeconds;
    public bool isBottleneck;
}
