public enum BuildingStatus
{
    Ok,
    Bottleneck,
    Recovering,
    Satisfied
}

public enum QueueReason
{
    None,
    Capacity,
    MissingStaff,
    CapacityAndMissingStaff,
    Other
}

// BRYN-62/63/66: Live building status monitoring.
public class BuildingStatusMonitor
{
    public BuildingStatus Status { get; private set; }
        = BuildingStatus.Ok;

    public QueueReason Reason { get; private set; }
        = QueueReason.None;

    public int WaitingCount { get; private set; }

    private bool isBottleneck;
    private bool isRecovering;
    private bool hadGuests;

    public void Reset()
    {
        Status = BuildingStatus.Ok;
        Reason = QueueReason.None;
        WaitingCount = 0;

        isBottleneck = false;
        isRecovering = false;
        hadGuests = false;
    }

    public void Update(
        int waiting,
        int occupied,
        int capacity,
        bool staffLimited,
        int threshold)
    {
        WaitingCount = waiting;

        if (waiting > 0 || occupied > 0)
            hadGuests = true;

        // BRYN-63: Activate the warning above
        // the configured queue threshold.
        if (waiting > threshold)
        {
            isBottleneck = true;
            isRecovering = false;
        }
        else if (isBottleneck && waiting < threshold)
        {
            isBottleneck = false;
            isRecovering = waiting > 0;
        }

        if (waiting == 0)
            isRecovering = false;

        // BRYN-62: Determine the current status.
        if (isBottleneck)
        {
            Status = BuildingStatus.Bottleneck;
        }
        else if (isRecovering)
        {
            Status = BuildingStatus.Recovering;
        }
        else if (hadGuests && waiting == 0 && occupied == 0)
        {
            Status = BuildingStatus.Satisfied;
        }
        else
        {
            Status = BuildingStatus.Ok;
        }

        // BRYN-66: Identify queue contributors.
        if (waiting == 0)
        {
            Reason = QueueReason.None;
            return;
        }

        bool capacityLimited = occupied >= capacity;

        if (capacityLimited && staffLimited)
        {
            Reason = QueueReason.CapacityAndMissingStaff;
        }
        else if (staffLimited)
        {
            Reason = QueueReason.MissingStaff;
        }
        else if (capacityLimited)
        {
            Reason = QueueReason.Capacity;
        }
        else
        {
            Reason = QueueReason.Other;
        }
    }
}