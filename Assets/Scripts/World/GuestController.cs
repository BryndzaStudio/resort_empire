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
    private bool preview;
    private bool vip;
    private SpriteRenderer guestRenderer;
    private SpriteRenderer shadow;
    private Action reachedDestination;

    // Po ostrove ide hosť rýchlejšie než po móle: cesta po chodníku je dlhšia než rovná čiara cez budovy
    // a čakanie hosťa (spokojnosť, BRYN-81) by sa ňou zbytočne predĺžilo.
    private const float IslandSpeedMultiplier = 1.7f;

    // Na móle vystúpi hosť spoza lode. Na ostrove sa radí podľa Y spolu s budovami.
    // Malý posun: hosť vedľa bočnej hrany budovy má byť ešte pred ňou.
    private const int IslandOrderOffset = 150;
    private const float PierClearance = 1.5f; // ako ďaleko od konca móla sa poradie prepne
    private Vector3 pierExit;
    private bool islandSorting;
    private SortByY sorting;
    private int pierOrderOffset;

    private void Awake()
    {
        guestRenderer = GetComponent<SpriteRenderer>();
        shadow = new GameObject("Foot shadow").AddComponent<SpriteRenderer>();
        shadow.transform.SetParent(transform, false);
        shadow.transform.localScale = new Vector3(4.6f, 1.55f, 1f);
        shadow.sprite = BoostHighlight.GetGlowSprite();
        shadow.color = new Color(0.13f, 0.075f, 0.035f, 0.38f);
        shadow.sortingOrder = -1;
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

    public void Setup(Sprite sprite, Vector3[] path, float walkSpeed, bool departing, bool preview = false)
    {
        if (sprite != null) guestRenderer.sprite = sprite;
        this.preview = preview;
        waypoints = path;
        nextWaypoint = 0;
        if (path != null && path.Length > 0) FaceWaypoint();
        speed = Mathf.Max(0.01f, walkSpeed);
        this.departing = departing;
        reachedDestination = null;
        HasFinishedPierJourney = false;
    }

    // BRYN-147: use the same path and sorting, without entering wave registration or statistics.
    public void SetupVip(Sprite sprite, Vector3[] path, float walkSpeed)
    {
        vip = true;
        Setup(sprite, path, walkSpeed, false);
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

    private void FaceWaypoint()
    {
        float dx = waypoints[nextWaypoint].x - transform.position.x;
        if (Mathf.Abs(dx) > 0.02f) guestRenderer.flipX = dx < 0f;
    }

    private void Update()
    {
        if (waypoints == null || nextWaypoint >= waypoints.Length) return;
        FaceWaypoint();
        float currentSpeed = HasFinishedPierJourney ? speed * IslandSpeedMultiplier : speed;
        transform.position = Vector3.MoveTowards(transform.position, waypoints[nextWaypoint], currentSpeed * Time.deltaTime);
        UpdateSorting();
        // V náhľade postavy pri vstupe na ostrov plynulo zmiznú.
        if (preview && nextWaypoint == waypoints.Length - 1)
        {
            float opacity = Mathf.SmoothStep(0f, 1f, Vector3.Distance(transform.position, waypoints[nextWaypoint]) / 0.6f);
            guestRenderer.color = new Color(1f, 1f, 1f, opacity);
            shadow.color = new Color(0.13f, 0.075f, 0.035f, 0.38f * opacity);
        }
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
        if (vip) return;
        if (preview)
        {
            Destroy(gameObject);
            return;
        }
        bool assigned = !departing && GuestManager.Instance != null &&
                        GuestManager.Instance.ArriveGuest(this);
        Raise(departing ? OnGuestDeparted : OnGuestArrived, this);
        if (!assigned) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (!preview && !vip && GuestManager.Instance != null) GuestManager.Instance.UnregisterGuest(this);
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
