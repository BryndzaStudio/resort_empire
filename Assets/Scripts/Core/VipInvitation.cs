using System;

// BRYN-143: stable save IDs. Invitations are independent of normal wave guests.
public enum VipGuest { TravelBlogger = 0, WeddingCouple = 1, Investor = 2, Influencer = 3 }
public enum VipDecision { Pending = 0, Later = 1, Accepted = 2, Declined = 3 }

[Serializable]
public class VipInvitation
{
    public VipGuest guest;
    public VipDecision decision;

    public bool CanRespond => decision == VipDecision.Pending || decision == VipDecision.Later;

    public bool Respond(VipGuest expectedGuest, VipDecision choice)
    {
        if (guest != expectedGuest || !CanRespond) return false;
        if (choice != VipDecision.Later && choice != VipDecision.Accepted && choice != VipDecision.Declined)
            return false;

        decision = choice;
        return true;
    }

    public void OnWaveCompleted()
    {
        if (decision == VipDecision.Accepted || decision == VipDecision.Later) return;
        guest = guest == VipGuest.Influencer ? VipGuest.TravelBlogger : guest + 1;
        decision = VipDecision.Pending;
    }
}
