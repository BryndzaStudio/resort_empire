
using UnityEngine;

// BRYN-9: Starting coins and energy are configurable parameters.
// BRYN-80, BRYN-81, BRYN-84: nastavenia hodnotenia vlny (spokojnosť hostí, hviezdičky, bottleneck).
// Create the asset via: Assets > Create > Resort Empire > Game Config
[CreateAssetMenu(fileName = "GameConfig", menuName = "Resort Empire/Game Config")]
public class GameConfig : ScriptableObject
{
    [Header("Starting Values")]
    [Min(0)] public int startingCoins = 1000;
    [Min(0)] public int startingEnergy = 100;

    [Header("Resort value gains (BRYN-121)")]
    [Min(0)] public int buildingPurchaseValue = 500;
    [Min(0)] public int upgradeToLevel2Value = 750;
    [Min(0)] public int upgradeToLevel3Value = 1000;
    [Min(0)] public int upgradeToLevel4Value = 1500;
    [Min(0)] public int upgradeToLevel5Value = 2000;

    [Header("Hodnota rezortu po vlne (BRYN-122)")]
    [Min(0)] public int resortValueFor1Star = 50;
    [Min(0)] public int resortValueFor2Stars = 100;
    [Min(0)] public int resortValueFor3Stars = 200;
    [Min(0)] public int resortValueFor4Stars = 350;
    [Min(0)] public int resortValueFor5Stars = 500;

    [Header("Reputácia za vlnu v XP (BRYN-129)")]
    [Min(0)] public int reputationXpFor1Star = 10;
    [Min(0)] public int reputationXpFor2Stars = 25;
    [Min(0)] public int reputationXpFor3Stars = 50;
    [Min(0)] public int reputationXpFor4Stars = 75;
    [Min(0)] public int reputationXpFor5Stars = 100;

    [Header("Sprístupnenie budov podľa reputácie (BRYN-82)")]
    [Min(0)] public int poolUnlockXp = 100;
    [Min(0)] public int bungalowsUnlockXp = 300;

    [Header("VIP hostia podľa reputácie (BRYN-82)")]
    [Min(0)] public int weddingCoupleUnlockXp = 200;
    [Min(0)] public int investorUnlockXp = 500;
    [Min(0)] public int influencerUnlockXp = 750;

    [Header("VIP requests")]
    [Min(0.1f)] public float vipRequestSeconds = 10f;

    [Header("Managers and VIP specialists")]
    [Min(1)] public int managerCost = 800;
    [Min(1)] public int specialistCost = 1000;
    [Range(1f, 1.4f)] public float managerSpeedMultiplier = 1.2f;

    [Header("Worker hiring")]
    [Min(1)] public int firstWorkerCost = 400;
    [Min(1)] public int workerCostIncrease = 200;
    [Range(0f, 1f)] public float workerCapRatio = 0.8f;

    [Header("Staff service speed")]
    [Tooltip("Service speed without a worker, relative to one worker.")]
    [Range(0.01f, 0.99f)] public float unstaffedUtilization = 0.33f;
    [Tooltip("Share of the previous worker's speed gain added by each extra worker.")]
    [Range(0.01f, 0.99f)] public float additionalWorkerGainRatio = 0.5f;

    // BRYN-81: spokojnosť hosťa podľa čakania od príchodu na ostrov po začiatok obsluhy.
    [Header("Spokojnosť hostí (BRYN-81)")]
    [Tooltip("Hosť, ktorý čakal najviac tento čas (s), je úplne spokojný (100 %).")]
    [Min(0)] public float satisfiedWaitSeconds = 8f;
    [Tooltip("Hosť, ktorý čakal aspoň tento čas (s), je úplne nespokojný (0 %). Medzi tým spokojnosť klesá rovnomerne.")]
    [Min(0)] public float unhappyWaitSeconds = 40f;

    // BRYN-80: hodnotenie vlny podľa priemernej spokojnosti hostí. 1 hviezdička je vždy minimum.
    [Header("Hodnotenie vlny – prahy spokojnosti v % (BRYN-80)")]
    [Range(0f, 100f)] public float minSatisfactionFor2Stars = 20f;
    [Range(0f, 100f)] public float minSatisfactionFor3Stars = 40f;
    [Range(0f, 100f)] public float minSatisfactionFor4Stars = 60f;
    [Range(0f, 100f)] public float minSatisfactionFor5Stars = 80f;

    // BRYN-83/84: budova je bottleneck, keď v nej hostia čakali priemerne dlhšie ako tento čas.
    [Header("Bottleneck (BRYN-83, BRYN-84)")]
    [Tooltip("Budova je bottleneck, ak hostia, ktorí do nej išli, čakali priemerne dlhšie ako tento čas (s).")]
    [Min(0)] public float bottleneckWaitSeconds = 15f;


    // BRYN-71: Energy awarded after completing a wave.
    [Header("Wave Energy Rewards (BRYN-71)")]
    [Tooltip("Energy awarded per star after a completed wave.")]
    [Min(0)]
    public int energyPerStar = 5;

    // BRYN-72: Energy cost for boosting a building.
    [Header("Building Speed Boost (BRYN-72)")]
    [Tooltip("Energy required to halve a building's service time.")]
    [Min(0)]
    public int buildingBoostEnergyCost = 10;

    [Header("Unhappy departures (BRYN-85)")]
    [Tooltip("Hosť s nižšou priemernou spokojnosťou (%) je nespokojný a pred vyhodnotením vlny odíde na loď. Na odmenu to nemá vplyv.")]
    [Range(0f, 100f)] public float unhappyGuestBelow = 60f;

    // BRYN-63: Live queue bottleneck threshold.
    [Header("Building Status Monitoring (BRYN-63)")]
    [Tooltip("A building becomes a bottleneck when its waiting queue exceeds this value.")]
    [Min(1)]
    public int queueWarningThreshold = 2;
}
