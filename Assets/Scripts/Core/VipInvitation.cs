using System;

// BRYN-143: stable save IDs. Invitations are independent of normal wave guests.
public enum VipGuest { TravelBlogger = 0, WeddingCouple = 1, Investor = 2, Influencer = 3 }
public enum VipDecision { Pending = 0, Later = 1, Accepted = 2, Declined = 3 }
public enum VipRequestStatus { Missing = 0, Ready = 1, InProgress = 2, Completed = 3 }

[Serializable]
public class VipRequestProgress
{
    public VipRequestStatus status;
    public bool atDestination;
    public float secondsLeft;
    // BRYN-150: zero until the request starts. Later hires only help future requests.
    public int staffStarCap;
}

[Serializable]
public class VipInvitation
{
    public const int FullStars = 5;
    private const int MissingStaffStars = 3;

    public VipGuest guest;
    public VipDecision decision;
    // BRYN-147: a saved visitor already on land skips the boat on reload.
    public bool arrived;
    public UnityEngine.Vector2 position;
    public VipRequestProgress[] requests;

    public bool CanRespond => decision == VipDecision.Pending || decision == VipDecision.Later;

    public static bool IsUnlocked(VipGuest candidate, int xp, GameConfig config)
    {
        return candidate switch
        {
            VipGuest.TravelBlogger => true,
            VipGuest.WeddingCouple => xp >= (config?.weddingCoupleUnlockXp ?? 200),
            VipGuest.Investor => xp >= (config?.investorUnlockXp ?? 500),
            VipGuest.Influencer => xp >= (config?.influencerUnlockXp ?? 750),
            _ => false
        };
    }

    public bool Respond(VipGuest expectedGuest, VipDecision choice, GameState state, GameConfig config)
    {
        if (guest != expectedGuest || !CanRespond || !IsUnlocked(guest, state.reputationXp, config)) return false;
        if (choice != VipDecision.Later && choice != VipDecision.Accepted && choice != VipDecision.Declined)
            return false;

        decision = choice;
        if (choice == VipDecision.Accepted) EnsureRequests(state);
        return true;
    }

    // Preview and waiting requests use the live roster. No role is assigned or consumed.
    public int StaffStarCap(int index, GameState state)
    {
        if (decision == VipDecision.Accepted && requests[index].staffStarCap > 0)
            return requests[index].staffStarCap;

        StaffRole role = VipOffer.For(guest).requests[index].role;
        return role == StaffRole.None || state.HasRole(role) ? FullStars : MissingStaffStars;
    }

    // BRYN-143 saves can already contain an accepted invitation without a board.
    public void EnsureRequests(GameState state)
    {
        if (decision != VipDecision.Accepted) return;
        var offer = VipOffer.For(guest);
        Array.Resize(ref requests, offer.requests.Length);
        for (int i = 0; i < requests.Length; i++)
        {
            requests[i] ??= new VipRequestProgress
            {
                status = offer.requests[i].materials > 0 ? VipRequestStatus.Missing : VipRequestStatus.Ready
            };
            // Older saves have no record of the roster at the start of service.
            var progress = requests[i];
            if (progress.staffStarCap == 0 &&
                (progress.status == VipRequestStatus.InProgress || progress.status == VipRequestStatus.Completed))
                progress.staffStarCap = StaffStarCap(i, state);
        }
    }

    public int ActiveRequest => requests == null ? -1 :
        Array.FindIndex(requests, r => r.status == VipRequestStatus.InProgress);

    public int StartNext(float seconds, GameState state)
    {
        if (decision != VipDecision.Accepted || !arrived || ActiveRequest >= 0) return -1;
        int index = Array.FindIndex(requests, r => r.status == VipRequestStatus.Ready);
        if (index < 0) return -1;

        requests[index].staffStarCap = StaffStarCap(index, state);
        requests[index].status = VipRequestStatus.InProgress;
        requests[index].secondsLeft = Math.Max(0.1f, seconds);
        return index;
    }

    public bool AdvanceService(float elapsed)
    {
        int index = ActiveRequest;
        if (index < 0 || !requests[index].atDestination || elapsed <= 0f) return false;
        var request = requests[index];
        request.secondsLeft = Math.Max(0f, request.secondsLeft - elapsed);
        if (request.secondsLeft > 0f) return false;
        request.status = VipRequestStatus.Completed;
        return true;
    }

    // BRYN-82: keep accepted visits, including passengers still waiting for a boat.
    public void ValidateOffer(int xp, GameConfig config)
    {
        if (CanRespond && !IsUnlocked(guest, xp, config))
            SetOffer(VipGuest.TravelBlogger);
    }

    public void OnWaveCompleted(int xp, GameConfig config)
    {
        if (decision == VipDecision.Accepted) return;
        if (decision == VipDecision.Later && IsUnlocked(guest, xp, config)) return;

        // The blogger is always available, even when all other guests are locked.
        var next = guest;
        do
        {
            next = next >= VipGuest.Influencer ? VipGuest.TravelBlogger : next + 1;
        } while (!IsUnlocked(next, xp, config));
        SetOffer(next);
    }

    private void SetOffer(VipGuest next)
    {
        guest = next;
        decision = VipDecision.Pending;
        arrived = false;
        position = default;
        requests = null;
    }
}
