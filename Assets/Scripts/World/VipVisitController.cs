using TMPro;
using UnityEngine;

// BRYN-147: the VIP shares the wave boat, but never enters its queues or statistics.
public sealed class VipVisitController : MonoBehaviour
{
    private BoatController boat;
    private GuestController prefab;
    private Vector3 shore;
    private float speed;
    private VipInvitation visit;
    private VipGuest guest;
    private GuestController visitor;
    private IslandView island;
    private int walkingTo = -1;
    private float idleSeconds;
    private int nextStop;
    private static readonly VipDestination[] Stroll =
        { VipDestination.Reception, VipDestination.Restaurant, VipDestination.BeachBar };

    public void Initialize(BoatController boat, GuestController prefab, Vector3 pierEnd, float speed)
    {
        this.boat = boat;
        this.prefab = prefab;
        this.speed = speed;
        island = FindAnyObjectByType<IslandView>();
        shore = pierEnd;
    }

    public void Disembark(VipGuest passenger, Vector3 deck, Vector3 pierStart)
    {
        VipInvitation current = GameManager.Instance.CurrentState.vip;
        if (current.decision != VipDecision.Accepted || current.guest != passenger ||
            current.arrived || visitor != null) return;

        Spawn(current, deck, new[] { pierStart, shore });
    }

    private void Update()
    {
        var manager = GameManager.Instance;
        var current = manager != null ? manager.CurrentState?.vip : null;
        if (visit != null && (visit != current || visit.decision != VipDecision.Accepted || guest != visit.guest))
            ClearVisit();
        if (current == null || current.decision != VipDecision.Accepted || manager.IsPaused || Time.deltaTime <= 0f)
            return;

        if (visit == null)
        {
            // Until the wave boat docks, an accepted invitation has no island guest.
            if (!current.arrived) return;
            Spawn(current, current.position, null);
            visitor.MarkArrived(shore);
        }
        if (visitor == null || !visitor.HasFinishedPierJourney || island == null) return;
        visit.position = visitor.transform.position;
        if (!visit.arrived)
        {
            visit.arrived = true;
            manager.SaveGame();
        }
        UpdateRequests(manager);
    }

    private void Spawn(VipInvitation current, Vector3 point, Vector3[] path)
    {
        visit = current;
        guest = current.guest;
        visitor = Instantiate(prefab, point, Quaternion.identity);
        visitor.name = "VIP " + guest;
        Sprite sprite = boat.VipPortrait(VipOffer.For(guest).portraitIndex);
        visitor.SetupVip(sprite, path, speed);
        AddVipBadge(sprite != null ? sprite.bounds.max.y : 5f);
    }

    private void AddVipBadge(float headHeight)
    {
        var label = new GameObject("VIP").AddComponent<TextMeshPro>();
        label.transform.SetParent(visitor.transform, false);
        label.transform.localPosition = Vector3.up * (headHeight + 3.2f);
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.fontSize = 39;
        label.color = new Color32(255, 245, 196, 255);
        label.raycastTarget = false;
        label.sortingOrder = 3000;
        label.text = "VIP";
        label.ForceMeshUpdate();

        Vector2 size = (Vector2)label.textBounds.size + new Vector2(3.2f, 1.4f);
        AddLayer("Gold rim", size + Vector2.one * 0.8f, new Color32(255, 195, 53, 255), -2);
        AddLayer("Background", size, new Color32(9, 49, 61, 255), -1);

        void AddLayer(string name, Vector2 dimensions, Color color, int orderOffset)
        {
            var layer = new GameObject(name).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(label.transform, false);
            layer.sprite = StaffChangeIndicator.GetPillSprite();
            layer.color = color;
            layer.sortingOrder = label.sortingOrder + orderOffset;
            layer.transform.localPosition = label.textBounds.center;
            Vector2 bounds = layer.sprite.bounds.size;
            layer.transform.localScale = new Vector3(dimensions.x / bounds.x, dimensions.y / bounds.y, 1f);
        }
    }

    private void UpdateRequests(GameManager manager)
    {
        int index = visit.ActiveRequest;
        if (index < 0)
        {
            float duration = manager.Config != null ? manager.Config.vipRequestSeconds : 10f;
            index = visit.StartNext(duration, manager.CurrentState);
            if (index < 0)
            {
                StrollWhileWaiting();
                return;
            }
            manager.SaveGame();
        }

        VipRequestProgress request = visit.requests[index];
        if (walkingTo != index)
        {
            walkingTo = index;
            VipDestination destination = VipOffer.For(guest).requests[index].destination;
            var (stop, canEnter) = destination == VipDestination.Pier
                ? (shore, false) : island.VipEntrance(destination);
            if (!request.atDestination)
            {
                visitor.MoveTo(stop, () => BeginService(request, canEnter));
                return;
            }

            // Resume inside the building, including older visits saved beside the door.
            visitor.transform.position = stop;
            BeginService(request, canEnter);
        }

        if (request.atDestination && visit.AdvanceService(Time.deltaTime))
        {
            visitor.gameObject.SetActive(true);
            walkingTo = -1;
            idleSeconds = 4f;
            manager.SaveGame();
        }
    }

    private void BeginService(VipRequestProgress request, bool canEnter)
    {
        request.atDestination = true;
        visit.position = visitor.transform.position;
        visitor.gameObject.SetActive(!canEnter);
    }

    private void StrollWhileWaiting()
    {
        idleSeconds -= Time.deltaTime;
        if (idleSeconds > 0) return;
        // A newly supplied request can replace this route immediately.
        idleSeconds = float.PositiveInfinity;
        Vector3 entrance = island.VipEntrance(Stroll[nextStop]).position;
        visitor.MoveTo(entrance + Vector3.down * 0.8f, () => idleSeconds = 4f);
        nextStop = (nextStop + 1) % Stroll.Length;
    }

    private void OnDisable() => ClearVisit();

    private void ClearVisit()
    {
        if (visitor != null) Destroy(visitor.gameObject);
        visit = null;
        walkingTo = -1;
        idleSeconds = 0f;
        nextStop = 0;
    }
}
