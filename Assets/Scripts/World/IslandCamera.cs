using UnityEngine;

// Run before the EventSystem so releasing a pinch cannot select a building.
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(Camera))]
public sealed class IslandCamera : MonoBehaviour
{
    [SerializeField, Range(1f, 4f)] private float maxZoom = 2.5f;
    private Camera view;
    private float fullSize;
    private Vector3 origin;
    private Vector2 previousCenter;
    private float previousSpan;
    private bool pinching;
    private static int blockThroughFrame = -1;
    public static bool SuppressClick => Time.frameCount <= blockThroughFrame;

    private void Awake()
    {
        view = GetComponent<Camera>();
        fullSize = view.orthographicSize;
        origin = transform.position;
        blockThroughFrame = -1;
    }

    private void Update()
    {
        if (Input.touchCount >= 2)
        {
            Touch a = Input.GetTouch(0);
            Touch b = Input.GetTouch(1);
            Vector2 center = (a.position + b.position) * 0.5f;
            float span = Vector2.Distance(a.position, b.position);
            if (pinching && a.phase != TouchPhase.Began && b.phase != TouchPhase.Began
                && previousSpan > 10f && span > 10f)
                Move(previousCenter, center, previousSpan / span);
            previousCenter = center;
            previousSpan = span;
            pinching = true;
            blockThroughFrame = Time.frameCount + 1;
            return;
        }

        if (pinching)
        {
            blockThroughFrame = Time.frameCount + 1;
            if (Input.touchCount == 0) pinching = false;
            return;
        }

        if (Input.touchCount > 0) return;
        Vector2 cursor = Input.mousePosition;
        if (Input.GetKeyDown(KeyCode.Home))
        {
            view.orthographicSize = fullSize;
            transform.position = origin;
        }
        else if (Input.GetMouseButton(2) && !Input.GetMouseButtonDown(2))
            Move(previousCenter, cursor, 1f);
        else if (Input.mouseScrollDelta.y != 0 && view.pixelRect.Contains(cursor))
            Move(cursor, cursor, Mathf.Pow(0.87f, Input.mouseScrollDelta.y));
        previousCenter = cursor;
    }

    private void Move(Vector2 from, Vector2 to, float factor)
    {
        Vector3 focus = view.ScreenToWorldPoint(from);
        view.orthographicSize = Mathf.Clamp(view.orthographicSize * factor, fullSize / maxZoom, fullSize);
        Vector3 offset = transform.position - origin + focus - view.ScreenToWorldPoint(to);
        float margin = fullSize - view.orthographicSize;
        float horizontal = margin * view.aspect;
        transform.position = origin + new Vector3(
            Mathf.Clamp(offset.x, -horizontal, horizontal),
            Mathf.Clamp(offset.y, -margin, margin), 0);
    }
}
