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
}

[Serializable]
public class VipInvitation
{
    public VipGuest guest;
    public VipDecision decision;
    // BRYN-147: a saved visitor already on land skips the boat on reload.
    public bool arrived;
    public UnityEngine.Vector2 position;
    public VipRequestProgress[] requests;

    public bool CanRespond => decision == VipDecision.Pending || decision == VipDecision.Later;

    public bool Respond(VipGuest expectedGuest, VipDecision choice)
    {
        if (guest != expectedGuest || !CanRespond) return false;
        if (choice != VipDecision.Later && choice != VipDecision.Accepted && choice != VipDecision.Declined)
            return false;

        decision = choice;
        if (choice == VipDecision.Accepted) EnsureRequests();
        return true;
    }

    // BRYN-143 saves can already contain an accepted invitation without a board.
    public void EnsureRequests()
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
        }
    }

    public int ActiveRequest => requests == null ? -1 :
        Array.FindIndex(requests, r => r.status == VipRequestStatus.InProgress);

    public int StartNext(float seconds)
    {
        if (decision != VipDecision.Accepted || !arrived || ActiveRequest >= 0) return -1;
        int index = Array.FindIndex(requests, r => r.status == VipRequestStatus.Ready);
        if (index < 0) return -1;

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

    public void OnWaveCompleted()
    {
        if (decision == VipDecision.Accepted || decision == VipDecision.Later) return;
        guest = guest == VipGuest.Influencer ? VipGuest.TravelBlogger : guest + 1;
        decision = VipDecision.Pending;
        arrived = false;
        position = default;
        requests = null;
    }
}
