using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// BRYN-47: Panel s požiadavkami nadchádzajúcej vlny: počet hostí a ich potreby (ikona + počet),
// tlačidlá Prijať / Neprijať. Otvára ho StartWaveButton. Údaje berie z plánu vlny vo WaveManageri,
// z ktorého potom hostia dostanú potreby, takže zobrazené a skutočné hodnoty sa zhodujú.
// Prijať spustí vlnu. Neprijať panel len zavrie: plán ostáva rovnaký, hráč ho môže prijať neskôr.
// Panel nie je modálny (bez stmaveného pozadia), takže sa počas rozhodovania dajú vylepšovať budovy.
// Skript patrí na prázdny objekt WaveRequestPanel v scéne. UI sa vytvára v kóde, HUD prefaby sa nemenia.
public class WaveRequestPanel : MonoBehaviour
{
    public static WaveRequestPanel Instance { get; private set; }

    [Header("Sprity z Assets/Art/ui (nepovinné, bez nich sa použijú farby)")]
    [SerializeField] private Sprite acceptButtonSprite;   // btn_primary
    [SerializeField] private Sprite declineButtonSprite;  // btn_secondary

    [Header("Ikony potrieb z Assets/Art/ikony potrieb (BRYN-43)")]
    [SerializeField] private Sprite foodIcon;
    [SerializeField] private Sprite drinkIcon;
    [SerializeField] private Sprite roomIcon;
    [SerializeField] private Sprite relaxIcon;
    [SerializeField] private Sprite oceanViewIcon;

    // Vzhľad na ladenie (referenčné rozlíšenie 1920x1080).
    private static readonly Vector2 PanelSize = new Vector2(900f, 260f);
    private static readonly Color PanelColor = new Color(0.08f, 0.14f, 0.2f, 0.92f);
    private static readonly Color DeclineTextColor = new Color(0.35f, 0.2f, 0.08f);

    // Jedna potreba v paneli: ikona a počet.
    private sealed class Chip
    {
        public RectTransform rect;
        public Image icon;
        public TMP_Text text;
    }

    private GameObject root;
    private TMP_Text titleText;
    private RectTransform chipArea;
    private readonly Dictionary<GuestNeed, Chip> chips = new Dictionary<GuestNeed, Chip>();
    private StartWaveButton source;
    private IReadOnlyList<List<GuestNeed>> shownPlan;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildUi();
        Hide();
    }

    // Keď sa vlna spustí (z panelu alebo inak), panel sa skryje.
    private void OnEnable()
    {
        WaveEvents.StartWaveRequested += Hide;
    }

    private void OnDisable()
    {
        WaveEvents.StartWaveRequested -= Hide;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void Show(StartWaveButton startButton)
    {
        WaveManager wave = WaveManager.Instance;
        if (wave == null || wave.IsWaveRunning)
        {
            return;
        }

        source = startButton;
        shownPlan = null;
        root.SetActive(true);
        Refresh(wave);
    }

    public void Hide()
    {
        if (root != null)
        {
            root.SetActive(false);
        }
    }

    // Kým je panel otvorený, sleduje plán (napr. po odomknutí budovy sa plán prepočíta).
    private void Update()
    {
        if (root == null || !root.activeSelf)
        {
            return;
        }

        WaveManager wave = WaveManager.Instance;
        if (wave == null || wave.IsWaveRunning)
        {
            Hide();
            return;
        }

        Refresh(wave);
    }

    private void Refresh(WaveManager wave)
    {
        IReadOnlyList<List<GuestNeed>> plan = wave.GetPlan();
        if (ReferenceEquals(plan, shownPlan))
        {
            return;
        }

        shownPlan = plan;

        // Koľkokrát sa každá potreba v pláne vyskytuje (hosť môže mať viac potrieb).
        Dictionary<GuestNeed, int> counts = new Dictionary<GuestNeed, int>();
        foreach (List<GuestNeed> needs in plan)
        {
            foreach (GuestNeed need in needs)
            {
                counts[need] = counts.TryGetValue(need, out int count) ? count + 1 : 1;
            }
        }

        titleText.text = $"Nadchádzajúca vlna: {plan.Count} hostí";

        int index = 0;
        foreach (GuestNeed need in Enum.GetValues(typeof(GuestNeed)))
        {
            Chip chip = chips[need];
            bool used = counts.TryGetValue(need, out int amount);
            chip.rect.gameObject.SetActive(used);
            if (!used)
            {
                continue;
            }

            // Potreby sa rozložia rovnomerne vedľa seba.
            chip.rect.anchorMin = new Vector2(index / (float)counts.Count, 0f);
            chip.rect.anchorMax = new Vector2((index + 1) / (float)counts.Count, 1f);
            chip.rect.offsetMin = Vector2.zero;
            chip.rect.offsetMax = Vector2.zero;

            Sprite icon = IconFor(need);
            chip.icon.sprite = icon;
            chip.icon.gameObject.SetActive(icon != null);
            chip.text.text = icon != null ? amount + "x" : NeedName(need) + " " + amount + "x";
            index++;
        }
    }

    private void Accept()
    {
        Hide();
        if (source != null)
        {
            source.StartWave();
        }
    }

    private Sprite IconFor(GuestNeed need)
    {
        switch (need)
        {
            case GuestNeed.Food: return foodIcon;
            case GuestNeed.Drink: return drinkIcon;
            case GuestNeed.Room: return roomIcon;
            case GuestNeed.Relax: return relaxIcon;
            case GuestNeed.OceanView: return oceanViewIcon;
            default: return null;
        }
    }

    private static string NeedName(GuestNeed need)
    {
        switch (need)
        {
            case GuestNeed.Food: return "Jedlo";
            case GuestNeed.Drink: return "Drink";
            case GuestNeed.Room: return "Izba";
            case GuestNeed.Relax: return "Relax";
            case GuestNeed.OceanView: return "Výhľad";
            default: return need.ToString();
        }
    }

    // --- Vytvorenie UI v kóde ---

    private void BuildUi()
    {
        root = new GameObject("WaveRequestCanvas");
        root.transform.SetParent(transform, false);

        // Pod panelmi budov (sortingOrder 100), aby dialóg vylepšenia bol vždy navrchu.
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        // Dole v strede, mimo tlačidla Start Wave.
        Vector2 bottomCenter = new Vector2(0.5f, 0f);
        Image panel = NewImage("Panel", root.transform, null, PanelColor, bottomCenter, bottomCenter);
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.pivot = bottomCenter;
        panelRect.sizeDelta = PanelSize;
        panelRect.anchoredPosition = new Vector2(0f, 30f);

        titleText = NewText("Title", panel.transform, 40f, Color.white, new Vector2(0.05f, 0.7f), new Vector2(0.95f, 0.97f));
        titleText.fontStyle = FontStyles.Bold;

        chipArea = NewRect("Needs", panel.transform, new Vector2(0.04f, 0.36f), new Vector2(0.96f, 0.68f));
        foreach (GuestNeed need in Enum.GetValues(typeof(GuestNeed)))
        {
            chips[need] = CreateChip(need);
        }

        CreateButton("Decline", panel.transform, "Neprijať", declineButtonSprite, new Color(0.9f, 0.6f, 0.2f),
            DeclineTextColor, new Vector2(0.06f, 0.04f), new Vector2(0.48f, 0.32f), Hide);
        CreateButton("Accept", panel.transform, "Prijať", acceptButtonSprite, new Color(0.3f, 0.7f, 0.2f),
            Color.white, new Vector2(0.52f, 0.04f), new Vector2(0.94f, 0.32f), Accept);
    }

    private Chip CreateChip(GuestNeed need)
    {
        RectTransform rect = NewRect("Need_" + need, chipArea, Vector2.zero, Vector2.one);
        Image icon = NewImage("Icon", rect, null, Color.white, new Vector2(0.05f, 0.05f), new Vector2(0.5f, 0.95f));
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        TMP_Text text = NewText("Count", rect, 44f, Color.white, new Vector2(0.5f, 0f), new Vector2(0.98f, 1f));
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.MidlineLeft;

        return new Chip { rect = rect, icon = icon, text = text };
    }

    private static void CreateButton(string name, Transform parent, string label, Sprite sprite, Color fallbackColor,
        Color labelColor, Vector2 anchorMin, Vector2 anchorMax, UnityEngine.Events.UnityAction onClick)
    {
        Image image = NewImage(name, parent, sprite, fallbackColor, anchorMin, anchorMax);
        image.preserveAspect = sprite != null;
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        TMP_Text text = NewText("Label", image.transform, 36f, labelColor, Vector2.zero, Vector2.one);
        text.fontStyle = FontStyles.Bold;
        text.text = label;
    }

    // Prázdny RectTransform natiahnutý medzi dve kotvy (v zlomkoch rodiča).
    private static RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color fallbackColor, Vector2 anchorMin, Vector2 anchorMax)
    {
        Image image = NewRect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = sprite != null ? Color.white : fallbackColor;
        return image;
    }

    private static TMP_Text NewText(string name, Transform parent, float size, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        TextMeshProUGUI text = NewRect(name, parent, anchorMin, anchorMax).gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.5f;
        text.fontSizeMax = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }
}
