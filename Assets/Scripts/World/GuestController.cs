using System;
using UnityEngine;

// BRYN-20: pier travel. BRYN-64/67: the same guest continues to a queue/building.
public class GuestController : MonoBehaviour
{
    public static event Action<GuestController> OnGuestArrived;
    public static event Action<GuestController> OnGuestDeparted;

    private Vector3[] waypoints;
    private int nextWaypoint;
    private float speed;
    private bool departing;
    private Action reachedDestination;

    // Po ostrove ide hosť rýchlejšie než po móle: cesta po chodníku je dlhšia než rovná čiara cez budovy
    // a čakanie hosťa (spokojnosť, BRYN-81) by sa ňou zbytočne predĺžilo.
    private const float IslandSpeedMultiplier = 1.7f;

    // Na móle sa hosť kreslí vždy nad ním. Na ostrove sa radí podľa Y ako budovy, aby za nimi bol schovaný.
    // Malý posun: hosť vedľa bočnej hrany budovy má byť ešte pred ňou.
    private const int IslandOrderOffset = 150;
    private const float PierClearance = 1.5f; // ako ďaleko od konca móla sa poradie prepne
    private Vector3 pierExit;
    private bool islandSorting;
    private SortByY sorting;
    private int pierOrderOffset;

    private void Awake()
    {
        sorting = GetComponent<SortByY>();
        if (sorting != null) pierOrderOffset = sorting.OrderOffset;
    }

    public bool HasFinishedPierJourney { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        OnGuestArrived = null;
        OnGuestDeparted = null;
    }

    public void Setup(Sprite sprite, Vector3[] path, float walkSpeed, bool departing)
    {
        if (sprite != null) GetComponent<SpriteRenderer>().sprite = sprite;
        waypoints = path;
        nextWaypoint = 0;
        speed = Mathf.Max(0.01f, walkSpeed);
        this.departing = departing;
        reachedDestination = null;
        HasFinishedPierJourney = false;
    }

    // BRYN-51: hosť už je na ostrove (z uloženej vlny alebo odchádza z budovy), cestu po móle nerobí.
    // pierEnd = koniec móla pri ostrove.
    public void MarkArrived(Vector3 pierEnd)
    {
        HasFinishedPierJourney = true;
        pierExit = pierEnd;
        UpdateSorting();
    }

    // BRYN-85: hosť došiel k mólu a ide po ňom na loď, kde zmizne.
    public void BoardBoat(Vector3[] path)
    {
        HasFinishedPierJourney = false;
        departing = true;
        waypoints = path;
        nextWaypoint = 0;
        UpdateSorting();
    }

    private void UpdateSorting()
    {
        bool onIsland = HasFinishedPierJourney && Vector3.Distance(transform.position, pierExit) > PierClearance;
        if (onIsland == islandSorting || sorting == null) return;
        islandSorting = onIsland;
        sorting.OrderOffset = onIsland ? IslandOrderOffset : pierOrderOffset;
    }

    // Pohyb po ostrove: hosť ide po chodníku (IslandPath), nie rovno cez budovy.
    public void MoveTo(Vector3 destination, Action onReached = null)
    {
        destination.z = transform.position.z;
        waypoints = IslandPath.FindRoute(transform.position, destination);
        nextWaypoint = 0;
        reachedDestination = onReached;
    }

    private void Update()
    {
        if (waypoints == null || nextWaypoint >= waypoints.Length) return;
        float currentSpeed = HasFinishedPierJourney ? speed * IslandSpeedMultiplier : speed;
        transform.position = Vector3.MoveTowards(transform.position, waypoints[nextWaypoint], currentSpeed * Time.deltaTime);
        UpdateSorting();
        if (transform.position != waypoints[nextWaypoint]) return;
        nextWaypoint++;
        if (nextWaypoint < waypoints.Length) return;

        waypoints = null;
        Action callback = reachedDestination;
        reachedDestination = null;
        if (HasFinishedPierJourney)
        {
            callback?.Invoke();
            return;
        }

        HasFinishedPierJourney = true;
        pierExit = transform.position;
        bool assigned = !departing && GuestManager.Instance != null &&
                        GuestManager.Instance.ArriveGuest(this);
        Raise(departing ? OnGuestDeparted : OnGuestArrived, this);
        if (!assigned) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (GuestManager.Instance != null) GuestManager.Instance.UnregisterGuest(this);
    }

    private static void Raise(Action<GuestController> handlers, GuestController guest)
    {
        if (handlers == null) return;
        foreach (Delegate handler in handlers.GetInvocationList())
        {
            if (handler.Target is UnityEngine.Object target && target == null) continue;
            ((Action<GuestController>)handler).Invoke(guest);
        }
    }
}
