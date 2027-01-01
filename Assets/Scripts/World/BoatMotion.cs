using System.Collections;
using UnityEngine;

// Pivot každej lode je na palube v mieste, kde vystupujú hostia.
[RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(100)] // Efekty zoradíme až po tom, čo SortByY nastaví poradie trupu.
public sealed class BoatMotion : MonoBehaviour
{
    [System.Serializable]
    private struct Vessel
    {
        public Sprite sprite;
        public bool flipX;
        public bool vip;
        // Konce trupu na hladine po zrkadlení, vzhľadom na pivot.
        public Vector2 stern;
        public Vector2 bow;
    }

    [SerializeField] private Vessel[] vessels;
    [SerializeField] private Sprite foam;
    [SerializeField, Min(0.1f)] private float speed = 4f;
    [SerializeField, Min(0f)] private float boardingDistance = 0.78f;

    private SpriteRenderer hull;
    private SpriteRenderer shadow;
    private readonly SpriteRenderer[] wake = new SpriteRenderer[5];
    private Vector2 stern;
    private Vector3 viewCenter;
    private Vector2 viewExtent;
    private Vector3 dock;
    private Vector3 approach;
    private Vector3 exit;
    private bool docked;
    public bool Vip { get; private set; }
    public Vector3 BoardingPoint => dock;

    // The first VIP vessel on the Boat prefab is the medium passenger boat.
    public int VipVesselIndex => Mathf.Max(0, System.Array.FindIndex(vessels, v => v.vip));

    public void Prepare(Vector3 pierStart, Vector3 pierEnd, int index = 0)
    {
        if (hull == null)
        {
            hull = GetComponent<SpriteRenderer>();
            shadow = WaterEffect("Hull shadow", BoostHighlight.GetGlowSprite());
            shadow.color = new Color(0.01f, 0.18f, 0.25f, 0.6f);
            for (int i = 0; i < wake.Length; i++)
                wake[i] = WaterEffect("Wake", foam);

            // Aj pri priblížení ostrova začína plavba mimo celého pôvodného záberu.
            Camera camera = Camera.main;
            if (camera != null && camera.orthographic)
            {
                viewCenter = camera.transform.position;
                viewExtent = new Vector2(camera.aspect, 1f) * camera.orthographicSize;
            }
        }

        Vessel vessel = vessels[index];
        hull.sprite = vessel.sprite;
        hull.flipX = vessel.flipX;
        Vip = vessel.vip;
        dock = pierStart + (pierStart - pierEnd).normalized * boardingDistance;
        transform.SetPositionAndRotation(dock, Quaternion.identity);

        // Plavba pozdĺž vonkajšej hrany móla. Stredná loď má provu na opačnej strane.
        Vector3 direction = new Vector3(1f, 0.41f, 0f) * (vessel.flipX ? -1f : 1f);
        approach = OutsideView(-direction);
        exit = OutsideView(direction);

        stern = vessel.stern;
        Vector2 axis = vessel.bow - stern;
        Quaternion angle = Quaternion.Euler(0, 0, Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg);
        shadow.transform.localRotation = angle;
        shadow.transform.localPosition = (stern + vessel.bow) * 0.5f + Vector2.down * 0.28f;
        shadow.transform.localScale = new Vector3(axis.magnitude * 1.45f, 2.2f, 1f);
        foreach (var puff in wake) puff.transform.localRotation = angle;
        Hide();
    }

    private SpriteRenderer WaterEffect(string label, Sprite sprite)
    {
        var image = new GameObject(label).AddComponent<SpriteRenderer>();
        image.transform.SetParent(transform, false);
        image.sprite = sprite;
        image.sortingLayerID = hull.sortingLayerID;
        return image;
    }

    private Vector3 OutsideView(Vector3 direction)
    {
        if (viewExtent == Vector2.zero) return dock + direction * 40f;

        // Zohľadní aj nesúmerný pivot jachty a rezervu na penu za kormou.
        Vector3 extent = hull.bounds.extents + (Vector3)viewExtent + Vector3.one * 2f;
        Vector3 delta = viewCenter - hull.bounds.center;
        float tx = (delta.x + Mathf.Sign(direction.x) * extent.x) / direction.x;
        float ty = (delta.y + Mathf.Sign(direction.y) * extent.y) / direction.y;
        return dock + direction * Mathf.Max(0f, Mathf.Min(tx, ty));
    }

    public void Hide()
    {
        docked = false;
        hull.enabled = shadow.enabled = false;
        foreach (var puff in wake) puff.enabled = false;
        transform.SetPositionAndRotation(approach, Quaternion.identity);
    }

    public void Dock()
    {
        docked = true;
        hull.enabled = shadow.enabled = true;
        foreach (var puff in wake) puff.enabled = false;
        transform.position = dock;
    }

    // Rovnomerná rýchlosť na otvorenom mori, plynulé brzdenie a rozbeh pri móle.
    public IEnumerator Sail(bool arriving)
    {
        docked = false;
        hull.enabled = shadow.enabled = true;
        foreach (var puff in wake) puff.enabled = true;
        Vector3 offshore = arriving ? approach : exit;
        float distance = Vector3.Distance(dock, offshore);
        float ramp = Mathf.Min(1.4f, distance / speed);
        float duration = distance / speed + ramp * 0.5f;
        Vector3 direction = (offshore - dock).normalized;
        for (float elapsed = Time.deltaTime; elapsed < duration; elapsed += Time.deltaTime)
        {
            float t = arriving ? duration - elapsed : elapsed;
            float throttle = Mathf.Clamp01(t / ramp);
            float travel = t < ramp ? 0.5f * t * throttle : t - ramp * 0.5f;
            transform.position = dock + direction * (speed * travel);
            UpdateWake(arriving ? -direction : direction, throttle);
            yield return null;
        }
        if (arriving) Dock();
        else Hide();
    }

    // Pena sa za kormou rozširuje a mizne. Pri brzdení sa stopa skracuje.
    private void UpdateWake(Vector2 heading, float throttle)
    {
        Vector3 size = foam.bounds.size;
        for (int i = 0; i < wake.Length; i++)
        {
            float age = Mathf.Repeat(Time.time / 0.8f + i / (float)wake.Length, 1f);
            var puff = wake[i];
            puff.transform.localPosition = stern - heading * (speed * 0.8f * throttle * age);
            puff.transform.localScale = new Vector3((1.1f + age) / size.x, (0.75f + age) / size.y, 1f);
            puff.color = new Color(0.83f, 1f, 1f, 0.4f * (1f - age) * throttle);
        }
    }

    private void LateUpdate()
    {
        if (hull == null || !hull.enabled) return;
        // Jemné kolísanie okolo výstupu, aby sa paluba pri státí neposúvala od móla.
        if (docked) transform.position = dock + Vector3.up * (0.032f * Mathf.Sin(Time.time * 2.1f));
        transform.rotation = Quaternion.Euler(0f, 0f, 0.45f * Mathf.Sin(Time.time * 1.7f));
        shadow.sortingOrder = hull.sortingOrder - 2;
        if (!docked)
            foreach (var puff in wake) puff.sortingOrder = hull.sortingOrder - 1;
    }
}
