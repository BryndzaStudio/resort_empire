
using UnityEngine;

// BRYN-69/122/129: Calculates rewards without changing the saved game state.
public static class WaveRewardCalculator
{
    private const int CoinsPerGuest = 10;

    private static readonly float[] RatingMultipliers =
    {
        0f,   // 0 stars
        1.0f, // 1 star
        1.2f, // 2 stars
        1.5f, // 3 stars
        1.8f, // 4 stars
        2.0f  // 5 stars
    };


    public static int CalculateResortValue(int stars, GameConfig config)
    {
        int gain = Mathf.Clamp(stars, 0, 5) switch
        {
            1 => config?.resortValueFor1Star ?? 50,
            2 => config?.resortValueFor2Stars ?? 100,
            3 => config?.resortValueFor3Stars ?? 200,
            4 => config?.resortValueFor4Stars ?? 350,
            5 => config?.resortValueFor5Stars ?? 500,
            _ => 0
        };
        return Mathf.Max(0, gain);
    }

    public static int CalculateReputationXp(int stars, GameConfig config)
    {
        int xp = Mathf.Clamp(stars, 0, 5) switch
        {
            1 => config?.reputationXpFor1Star ?? 10,
            2 => config?.reputationXpFor2Stars ?? 25,
            3 => config?.reputationXpFor3Stars ?? 50,
            4 => config?.reputationXpFor4Stars ?? 75,
            5 => config?.reputationXpFor5Stars ?? 100,
            _ => 0
        };
        return Mathf.Max(0, xp);
    }

    public static int CalculateCoins(int servedGuests, int rating)
    {
        if (servedGuests <= 0 || rating <= 0)
            return 0;

        rating = Mathf.Clamp(rating, 1, 5);

        float multiplier = RatingMultipliers[rating];

        return Mathf.RoundToInt(
            servedGuests * CoinsPerGuest * multiplier
        );
    }
}
