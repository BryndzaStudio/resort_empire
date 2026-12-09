using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// BRYN-62/66: Display live building statuses
// using individual rows and state icons.
public class BuildingStatusPanel : MonoBehaviour
{
    [Header("Content")]
    [SerializeField] private TMP_Text statusText;

    [Header("State Icons")]
    [SerializeField] private Sprite okIcon;
    [SerializeField] private Sprite bottleneckIcon;
    [SerializeField] private Sprite recoveringIcon;
    [SerializeField] private Sprite satisfiedIcon;

    private static readonly Color TextColor =
        new Color32(75, 45, 18, 255);

    private sealed class BuildingRow
    {
        public RectTransform root;
        public Image icon;
        public TMP_Text text;
        public TMP_Text warning;
    }

    private readonly List<BuildingRow> rows =
        new List<BuildingRow>();

    private void Awake()
    {
        // Keep the existing RectTransform as a container,
        // but disable the original text rendering.
        if (statusText != null)
            statusText.enabled = false;
    }

    private void LateUpdate()
    {
        RefreshPanel();
    }

    // Toggle the building status panel visibility.
    public void TogglePanel()
    {
        gameObject.SetActive(!gameObject.activeSelf);
    }
    private void RefreshPanel()
    {
        GameManager manager = GameManager.Instance;
        GuestManager guestManager = GuestManager.Instance;

        if (statusText == null)
            return;

        if (manager == null ||
            manager.CurrentState == null ||
            guestManager == null)
        {
            foreach (BuildingRow row in rows)
                row.root.gameObject.SetActive(false);

            return;
        }

        int index = 0;

        int slots = Mathf.Max(
            5,
            manager.CurrentState.buildings.Count
        );

        foreach (BuildingState building
                 in manager.CurrentState.buildings)
        {
            if (building == null || !building.isActive)
                continue;

            BuildingView view =
                guestManager.GetBuildingView(building);

            if (view == null)
                continue;

            if (index >= rows.Count)
                rows.Add(CreateRow());

            BuildingRow row = rows[index];

            row.root.gameObject.SetActive(true);

            // Reserve enough space for all five buildings.
            row.root.anchorMin = new Vector2(
                0f, 1f - (index + 1f) / slots
            );

            row.root.anchorMax = new Vector2(
                1f, 1f - (float)index / slots
            );

            row.root.offsetMin = new Vector2(0f, 4f);
            row.root.offsetMax = Vector2.zero;

            UpdateRow(
                row,
                building,
                view,
                manager.CurrentState.IsStaffed(building)
            );

            index++;
        }

        // Hide unused rows.
        for (int i = index; i < rows.Count; i++)
            rows[i].root.gameObject.SetActive(false);
    }

    private BuildingRow CreateRow()
    {
        RectTransform root = CreateRect(
            "BuildingRow",
            statusText.rectTransform
        );

        RectTransform iconRect =
            CreateRect("StateIcon", root);

        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.sizeDelta = new Vector2(55f, 55f);
        iconRect.anchoredPosition = Vector2.zero;

        Image icon = iconRect.gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        // Fallback when no bottleneck sprite is available.
        TMP_Text warning = CreateText(
            "Warning",
            iconRect
        );

        warning.rectTransform.anchorMin = Vector2.zero;
        warning.rectTransform.anchorMax = Vector2.one;
        warning.rectTransform.offsetMin = Vector2.zero;
        warning.rectTransform.offsetMax = Vector2.zero;

        warning.text = "!";
        warning.fontSize = 48f;
        warning.fontStyle = FontStyles.Bold;
        warning.alignment = TextAlignmentOptions.Center;
        warning.color = new Color32(185, 43, 33, 255);

        TMP_Text text = CreateText("BuildingText", root);

        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;

        text.rectTransform.offsetMin =
            new Vector2(65f, 0f);

        text.rectTransform.offsetMax = Vector2.zero;

        text.alignment = TextAlignmentOptions.TopLeft;

        text.enableAutoSizing = false;
        text.fontSize = 22f;

        text.color = TextColor;
        text.richText = true;

        return new BuildingRow
        {
            root = root,
            icon = icon,
            text = text,
            warning = warning
        };
    }

    private RectTransform CreateRect(
        string objectName,
        Transform parent)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform)
        );

        RectTransform rect =
            obj.GetComponent<RectTransform>();

        rect.SetParent(parent, false);

        return rect;
    }

    private TMP_Text CreateText(
        string objectName,
        Transform parent)
    {
        RectTransform rect =
            CreateRect(objectName, parent);

        TMP_Text text =
            rect.gameObject.AddComponent<TextMeshProUGUI>();

        text.font = statusText.font;
        text.raycastTarget = false;

        return text;
    }

    private void UpdateRow(
        BuildingRow row,
        BuildingState building,
        BuildingView view,
        bool staffed)
    {
        BuildingStatus status = view.LiveStatus;

        Sprite sprite = GetStatusIcon(status);

        row.icon.sprite = sprite;
        row.icon.enabled = sprite != null;

        row.warning.enabled =
            sprite == null &&
            status == BuildingStatus.Bottleneck;

        string buildingName =
            WaveRating.DisplayName(building.type);

        string color = StatusColor(status);

        string content =
            $"<b>{buildingName}</b> | " +
            $"<color={color}>{status.ToString().ToUpperInvariant()}</color>\n" +
            $"Kapacita: {building.occupied}/{building.capacity}" +
            $" | Rad: {view.WaitingGuests}\n" +
            $"Personál: {(staffed ? "Áno" : "Nie")}";

        if (view.LiveQueueReason != QueueReason.None)
        {
            content +=
                $"\n<color=#B92B21>" +
                $"{ReasonText(view.LiveQueueReason)}</color>";
        }

        if (row.text.text != content)
            row.text.text = content;
    }

    private Sprite GetStatusIcon(BuildingStatus status)
    {
        return status switch
        {
            BuildingStatus.Ok => okIcon,
            BuildingStatus.Bottleneck => bottleneckIcon,
            BuildingStatus.Recovering => recoveringIcon,
            BuildingStatus.Satisfied => satisfiedIcon,
            _ => null
        };
    }

    private static string StatusColor(BuildingStatus status)
    {
        return status switch
        {
            BuildingStatus.Ok => "#387B24",
            BuildingStatus.Bottleneck => "#B92B21",
            BuildingStatus.Recovering => "#167B9A",
            BuildingStatus.Satisfied => "#A06C14",
            _ => "#624013"
        };
    }

    private static string ReasonText(QueueReason reason)
    {
        return reason switch
        {
            QueueReason.Capacity =>
                "Plná kapacita",

            QueueReason.MissingStaff =>
                "Chýbajúci personál",

            QueueReason.CapacityAndMissingStaff =>
                "Kapacita + bez personálu",

            QueueReason.Other =>
                "Dočasný rad",

            _ => ""
        };
    }
}