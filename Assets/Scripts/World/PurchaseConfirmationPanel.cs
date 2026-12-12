using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// BRYN-68: Universal confirmation dialog
// for spending in-game currency.
public class PurchaseConfirmationPanel : MonoBehaviour
{
    private static PurchaseConfirmationPanel instance;

    private const int SortingOrder = 1000;

    private static readonly Color TextColor =
        new Color32(98, 64, 19, 255);

    private GameObject root;
    private TMP_Text messageText;
    private TMP_Text costText;

    private Button confirmButton;
    private Button cancelButton;

    private Func<bool> pendingPurchase;

    public static void Show(
        string message,
        int cost,
        string currency,
        Func<bool> purchase)
    {
        if (purchase == null || cost < 0)
            return;

        if (instance == null)
        {
            instance = new GameObject(
                "PurchaseConfirmationPanel"
            ).AddComponent<PurchaseConfirmationPanel>();
        }

        // Do not replace an already open confirmation.
        if (instance.root.activeSelf)
            return;

        instance.pendingPurchase = purchase;
        instance.messageText.text = message;

        instance.costText.text =
            $"Cena: {TopBarHud.Format(cost)} {currency}";

        instance.confirmButton.interactable = true;
        instance.root.SetActive(true);

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(
                instance.cancelButton.gameObject
            );
        }
    }

    private void Awake()
    {
        BuildUi();
        root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Confirm()
    {
        Func<bool> purchase = pendingPurchase;

        // Prevent duplicate execution.
        pendingPurchase = null;
        confirmButton.interactable = false;

        if (purchase == null)
            return;

        if (purchase())
        {
            Hide();
        }
        else
        {
            messageText.text =
                "Nákup už nie je dostupný.";

            costText.text =
                "Podmienky nákupu sa zmenili.";
        }
    }

    private void Hide()
    {
        pendingPurchase = null;
        root.SetActive(false);

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void BuildUi()
    {
        BuildingUpgradePanel assets =
            BuildingUpgradePanel.Instance;

        Sprite panelSprite =
            assets != null ? assets.PanelSprite : null;

        Sprite buttonSprite =
            assets != null ? assets.ButtonSprite : null;

        Sprite secondarySprite =
        assets != null ? assets.SecondaryButtonSprite : null;

        root = new GameObject(
            "ConfirmationCanvas",
            typeof(RectTransform)
        );

        root.transform.SetParent(transform, false);

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;

        CanvasScaler scaler =
            root.AddComponent<CanvasScaler>();

        scaler.uiScaleMode =
            CanvasScaler.ScaleMode.ScaleWithScreenSize;

        scaler.referenceResolution =
            new Vector2(1920f, 1080f);

        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();

        // Block interaction with the game behind the dialog.
        NewImage(
            "Blocker",
            root.transform,
            null,
            new Color(0f, 0f, 0f, 0.55f),
            Vector2.zero,
            Vector2.one
        );

        Vector2 center = new Vector2(0.5f, 0.5f);

        Image panel = NewImage(
            "Panel",
            root.transform,
            panelSprite,
            new Color32(253, 234, 192, 255),
            center,
            center
        );

        panel.rectTransform.sizeDelta =
            new Vector2(650f, 620f);

        TMP_Text title = NewText(
            "Title",
            panel.transform,
            38f,
            panelSprite != null ? Color.white : TextColor,
            new Vector2(0.16f, 0.86f),
            new Vector2(0.84f, 0.97f)
        );

        title.text = "Potvrdenie nákupu";
        title.fontStyle = FontStyles.Bold;

        messageText = NewText(
            "Message",
            panel.transform,
            36f,
            TextColor,
            new Vector2(0.12f, 0.48f),
            new Vector2(0.88f, 0.79f)
        );

        costText = NewText(
            "Cost",
            panel.transform,
            38f,
            TextColor,
            new Vector2(0.12f, 0.30f),
            new Vector2(0.88f, 0.46f)
        );

        costText.fontStyle = FontStyles.Bold;

        cancelButton = NewButton(
            "CancelButton",
            panel.transform,
            secondarySprite,
            new Color32(231, 185, 83, 255),
            "Zrušiť",
            TextColor,
            new Vector2(0.10f, 0.12f),
            new Vector2(0.47f, 0.26f)
        );

        cancelButton.onClick.AddListener(Hide);

        confirmButton = NewButton(
            "ConfirmButton",
            panel.transform,
            buttonSprite,
            new Color32(120, 174, 53, 255),
            "Potvrdiť",
            Color.white,
            new Vector2(0.53f, 0.12f),
            new Vector2(0.90f, 0.26f)
        );

        confirmButton.onClick.AddListener(Confirm);
    }

    private static RectTransform NewRect(
        string objectName,
        Transform parent,
        Vector2 anchorMin,
        Vector2 anchorMax)
    {
        GameObject obj = new GameObject(
            objectName,
            typeof(RectTransform)
        );

        RectTransform rect =
            obj.GetComponent<RectTransform>();

        rect.SetParent(parent, false);

        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        return rect;
    }

    private static Image NewImage(
        string objectName,
        Transform parent,
        Sprite sprite,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax)
    {
        Image image = NewRect(
            objectName,
            parent,
            anchorMin,
            anchorMax
        ).gameObject.AddComponent<Image>();

        image.sprite = sprite;

        image.color = sprite != null
            ? Color.white
            : color;

        return image;
    }

    private static TMP_Text NewText(
        string objectName,
        Transform parent,
        float size,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax)
    {
        TMP_Text text = NewRect(
            objectName,
            parent,
            anchorMin,
            anchorMax
        ).gameObject.AddComponent<TextMeshProUGUI>();

        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.65f;
        text.fontSizeMax = size;

        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        return text;
    }

    private static Button NewButton(
        string objectName,
        Transform parent,
        Sprite sprite,
        Color background,
        string label,
        Color labelColor,
        Vector2 anchorMin,
        Vector2 anchorMax)
    {
        Image image = NewImage(
            objectName,
            parent,
            sprite,
            background,
            anchorMin,
            anchorMax
        );

        Button button =
            image.gameObject.AddComponent<Button>();

        button.targetGraphic = image;

        TMP_Text text = NewText(
            "Label",
            image.transform,
            32f,
            labelColor,
            new Vector2(0.05f, 0.05f),
            new Vector2(0.95f, 0.95f)
        );

        text.text = label;
        text.fontStyle = FontStyles.Bold;

        return button;
    }
}