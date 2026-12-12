using TMPro;
using UnityEngine;
using UnityEngine.UI;

// BRYN-58/59/60: UI mini-eventu Sudden rush (build dokument §4.6, AC8).
// Pri SuddenRushEvents.SuddenRushStarted začne fáza rushu (PhaseSeconds herného času, Time.time, takže pauza ju zastaví):
// - BRYN-58: hore v strede výrazný červený banner "Náhly nával: <budova>!" (neblokuje ťukanie do hry),
// - BRYN-59: cieľová budova dostane červenú pulzujúcu žiaru (SuddenRushHighlight, pridá sa z kódu, BuildingView sa nemení),
// - BRYN-60: dole v strede nemodálny prompt: presunúť personál / použiť energiu (boost) / ignorovať. Vlnu nepauzuje.
// Banner je výrazný len BannerSeconds (na konci plynule zmizne), aby dlho nezakrýval budovy; žiara trvá celú fázu.
// Prompt sa skryje pri voľbe, pri obsadení cieľa, na konci fázy alebo pri WaveFinished.
// Po obnove uloženej hry SuddenRush vyvolá SuddenRushStarted znova: fáza sa spustí odznova a banner sa ukáže znova
// na BannerSeconds; banner aj žiara ostávajú jedny.
// Vytvorí sa sám pri štarte hry (ako WaveProgressTracker), do scény ani prefabov sa nič nepridáva. UI sa vytvára v kóde.
public class SuddenRushUi : MonoBehaviour
{
    // --- Parametre na jednom mieste ---

    public const float PhaseSeconds = 20f;   // dĺžka fázy rushu od SuddenRushStarted (herný čas)

    // Nad HUD (UIRoot 0), pod WaveRequestPanel (90), BuildingUpgradePanel (100), Unlock/Staff (150),
    // Settings (200) a PurchaseConfirmationPanel (1000): modálne panely banner aj prompt prekryjú.
    private const int SortingOrder = 85;

    // Banner (referenčné rozlíšenie 1920x1080, v safe area). Pod top barom a Nastaveniami (končia 104 od vrchu),
    // vodorovne medzi WaveForecast (vľavo do x 340) a počítadlami hostí (vpravo od x 1579).
    // BRYN-58: banner je viditeľný len BannerSeconds herného času (Time.time), posledných BannerFadeSeconds mizne.
    public const float BannerSeconds = 4f;
    private const float BannerFadeSeconds = 0.5f;
    private const float BannerFadeScale = 0.85f;     // na konci mizne a zároveň sa zmenšuje na 85 %
    private static readonly Vector2 BannerSize = new Vector2(700f, 80f);
    private const float BannerTop = 120f;
    private const float BannerAppearSeconds = 0.2f;
    private const float BannerAppearScale = 0.6f;
    private const float BannerPulseScale = 0.04f;    // jemný pulz 1.0 – 1.04
    private const float BannerPulseSpeed = 4f;
    private static readonly Color BannerColor = new Color(0.85f, 0.18f, 0.1f, 0.95f);

    // Prompt dole v strede. Po stranách ostáva miesto pre panel Stav rezortu (vľavo do x 520) a Start Wave
    // (vpravo 40 + 520): z každej strany SideReserve. Pri užšej obrazovke sa prompt zmenší (najviac na PromptMinScale).
    private static readonly Vector2 PromptSize = new Vector2(740f, 210f);
    private const float PromptBottom = 40f;
    private const float SideReserve = 580f;
    private const float PromptMinScale = 0.65f;
    private static readonly Color PromptColor = new Color(0.96f, 0.88f, 0.7f, 0.97f);
    private static readonly Color PromptOutlineColor = new Color(0.85f, 0.18f, 0.1f, 1f);
    private static readonly Color StaffButtonColor = new Color(0.2f, 0.6f, 0.5f);
    private static readonly Color EnergyButtonColor = new Color(0.2f, 0.6f, 0.85f);
    private static readonly Color IgnoreButtonColor = new Color(0.9f, 0.72f, 0.33f);
    private static readonly Color TextColor = new Color(0.35f, 0.2f, 0.08f);
    private static readonly Color WarningColor = new Color(0.75f, 0.15f, 0.1f);

    // BRYN-59: žiara na budove (číta ju SuddenRushHighlight). Iná ako zlatý boost (BoostHighlight).
    public static readonly Color GlowColor = new Color(1f, 0.15f, 0.1f, 1f);
    public static readonly Color GlowTintColor = new Color(1f, 0.55f, 0.5f, 1f);
    public const float GlowTintStrength = 0.5f;
    public const float GlowPulseSpeed = 7f;   // boost má 5
    public const float GlowSize = 1.95f;      // boost má 1.45 – 1.75
    public const float GlowMinAlpha = 0.45f;
    public const float GlowMaxAlpha = 1f;

    // --- Stav ---

    private bool phaseActive;
    private float phaseEndTime;
    private float bannerShownAt;
    private BuildingState target;
    private BuildingView targetView;
    private SuddenRushHighlight highlight;
    private bool promptVisible;

    // --- UI ---

    private GameObject canvasRoot;
    private RectTransform safeArea;
    private RectTransform banner;
    private CanvasGroup bannerGroup;
    private TMP_Text bannerText;
    private RectTransform prompt;
    private TMP_Text promptTitle;
    private Button staffButton;
    private Button energyButton;
    private TMP_Text energyLabel;
    private TMP_Text reasonText;
    private float fittedWidth = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (FindAnyObjectByType<SuddenRushUi>() != null)
        {
            return;
        }

        GameObject ui = new GameObject("SuddenRushUi");
        ui.AddComponent<SuddenRushUi>();
        DontDestroyOnLoad(ui);
    }

    private void OnEnable()
    {
        SuddenRushEvents.SuddenRushStarted += OnRushStarted;
        WaveEvents.WaveFinished += OnWaveFinished;
    }

    private void OnDisable()
    {
        SuddenRushEvents.SuddenRushStarted -= OnRushStarted;
        WaveEvents.WaveFinished -= OnWaveFinished;
        EndPhase();
    }

    // Volá sa aj opakovane (obnova uloženej vlny, debug TriggerNow): fáza sa spustí odznova,
    // banner je stále jeden objekt a žiara sa na budovu nepridá druhýkrát.
    private void OnRushStarted(BuildingType type)
    {
        EnsureUi();

        GameManager manager = GameManager.Instance;
        BuildingState state = manager != null && manager.CurrentState != null && manager.CurrentState.buildings != null
            ? manager.CurrentState.buildings.Find(b => b != null && b.type == type)
            : null;
        BuildingView view = state != null && GuestManager.Instance != null
            ? GuestManager.Instance.GetBuildingView(state)
            : null;

        // Iná budova ako doteraz: stará žiara preč.
        if (highlight != null && targetView != view)
        {
            highlight.Detach();
            highlight = null;
        }

        target = state;
        targetView = view;
        highlight = SuddenRushHighlight.Attach(view);

        phaseActive = true;
        phaseEndTime = Time.time + PhaseSeconds;
        bannerShownAt = Time.time;

        string name = WaveRating.DisplayName(type);
        bannerText.text = $"Náhly nával: {name}!";
        banner.gameObject.SetActive(true);
        AnimateBanner();

        promptTitle.text = $"Do budovy {name} mieri nával hostí!";
        bool staffed = state == null || (manager != null && manager.CurrentState.IsStaffed(state));
        SetPromptVisible(!staffed);
        if (promptVisible)
        {
            RefreshPrompt();
        }
    }

    private void OnWaveFinished(WaveResult result)
    {
        EndPhase();
    }

    private void Update()
    {
        if (!phaseActive)
        {
            return;
        }

        // Time.time stojí pri pauze (timeScale = 0), fáza sa teda zastaví s ňou.
        if (Time.time >= phaseEndTime)
        {
            EndPhase();
            return;
        }

        if (banner.gameObject.activeSelf)
        {
            AnimateBanner();
        }

        if (!promptVisible)
        {
            return;
        }

        GameManager manager = GameManager.Instance;
        if (target == null || manager == null || manager.CurrentState == null ||
            manager.CurrentState.IsStaffed(target))
        {
            // Cieľ je obsadený (napr. cez StaffAllocationPanel): prompt už netreba.
            SetPromptVisible(false);
            return;
        }

        RefreshPrompt();
    }

    private void LateUpdate()
    {
        if (promptVisible)
        {
            FitPrompt();
        }
    }

    private void EndPhase()
    {
        phaseActive = false;
        SetPromptVisible(false);
        if (banner != null)
        {
            banner.gameObject.SetActive(false);
        }

        if (highlight != null)
        {
            highlight.Detach();
        }

        highlight = null;
        target = null;
        targetView = null;
    }

    private void SetPromptVisible(bool visible)
    {
        promptVisible = visible;
        if (prompt != null)
        {
            prompt.gameObject.SetActive(visible);
        }

        if (visible)
        {
            fittedWidth = -1f;
            FitPrompt();
        }
    }

    // Krátky zoom-in pri objavení, potom jemný pulz a na konci plynulé zmiznutie (na hernom čase).
    // Po BannerSeconds sa banner skryje, aj keď fáza ešte beží.
    private void AnimateBanner()
    {
        float age = Time.time - bannerShownAt;
        if (age >= BannerSeconds)
        {
            banner.gameObject.SetActive(false);
            return;
        }

        float scale;
        if (age < BannerAppearSeconds)
        {
            float t = Mathf.SmoothStep(0f, 1f, age / BannerAppearSeconds);
            scale = Mathf.Lerp(BannerAppearScale, 1f, t);
        }
        else
        {
            scale = 1f + BannerPulseScale * (0.5f - 0.5f * Mathf.Cos((age - BannerAppearSeconds) * BannerPulseSpeed));
        }

        float fadeStart = BannerSeconds - BannerFadeSeconds;
        float alpha = 1f;
        if (age > fadeStart)
        {
            float t = Mathf.SmoothStep(0f, 1f, (age - fadeStart) / BannerFadeSeconds);
            alpha = 1f - t;
            scale *= Mathf.Lerp(1f, BannerFadeScale, t);
        }

        bannerGroup.alpha = alpha;
        banner.localScale = new Vector3(scale, scale, 1f);
    }

    // Prompt sa zmenší, ak sa medzi panel Stav rezortu a Start Wave nezmestí (užší pomer strán, safe area).
    private void FitPrompt()
    {
        if (prompt == null || safeArea == null)
        {
            return;
        }

        float width = safeArea.rect.width;
        if (Mathf.Approximately(width, fittedWidth))
        {
            return;
        }

        fittedWidth = width;
        float available = width - 2f * SideReserve;
        float scale = Mathf.Clamp(available / PromptSize.x, PromptMinScale, 1f);
        prompt.localScale = new Vector3(scale, scale, 1f);
    }

    // Stav tlačidiel sa kontroluje každý frame (energia môže pribudnúť, pauza, boost z iného panelu).
    private void RefreshPrompt()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager.CurrentState == null)
        {
            return;
        }

        bool canStaff = target != null && target.isActive && manager.CanTransferStaff;
        staffButton.interactable = canStaff;

        string energyReason = EnergyReason(manager, out int cost);
        energyButton.interactable = energyReason == null;
        SetText(energyLabel, cost > 0 ? $"Použiť energiu (-{cost})" : "Použiť energiu");

        string reason = energyReason ?? "";
        if (!canStaff)
        {
            string staffReason = manager.CanTransferStaff ? "Budova nie je dostupná." : "Počas pauzy nie je možné presúvať personál.";
            reason = reason.Length > 0 ? staffReason + "  " + reason : staffReason;
        }

        SetText(reasonText, reason);
    }

    // null = boost sa dá použiť. Texty ako pri booste v BuildingUpgradePanel.
    private string EnergyReason(GameManager manager, out int cost)
    {
        cost = targetView != null ? targetView.BoostEnergyCost : 0;
        if (targetView == null)
        {
            return "Budova nie je dostupná.";
        }

        if (targetView.IsBoostActive)
        {
            return "Boost už je aktívny.";
        }

        if (WaveManager.Instance == null || !WaveManager.Instance.IsWaveRunning)
        {
            return "Dostupné iba počas vlny.";
        }

        int energy = manager.CurrentState.energy;
        if (energy < cost)
        {
            return $"Nedostatok energie (máš {TopBarHud.Format(energy)}, treba {TopBarHud.Format(cost)}).";
        }

        return targetView.CanActivateBoost ? null : "Boost teraz nie je dostupný.";
    }

    // --- Voľby ---

    private void OnStaffClicked()
    {
        GameManager manager = GameManager.Instance;
        if (target == null || manager == null || !manager.CanTransferStaff)
        {
            return;
        }

        // Prompt ostáva: skryje sa, až keď je cieľ naozaj obsadený (hráč môže panel zavrieť bez presunu).
        StaffAllocationPanel.Show(target);
    }

    // Rovnako ako boost v BuildingUpgradePanel: potvrdenie nákupu a po ňom ešte raz overenie podmienok.
    private void OnEnergyClicked()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager.CurrentState == null || targetView == null || target == null ||
            !targetView.CanActivateBoost)
        {
            return;
        }

        GameState state = manager.CurrentState;
        BuildingView view = targetView;
        BuildingState building = target;
        int cost = view.BoostEnergyCost;

        PurchaseConfirmationPanel.Show(
            $"Naozaj chceš aktivovať boost pre budovu {WaveRating.DisplayName(building.type)}?\n\n" +
            "Čas obsluhy sa skráti o 50 % do konca vlny.",
            cost,
            "energie",
            () =>
            {
                if (manager == null ||
                    manager.CurrentState != state ||
                    view == null ||
                    view.State != building ||
                    !state.buildings.Contains(building) ||
                    view.BoostEnergyCost != cost ||
                    !view.CanActivateBoost)
                {
                    return false;
                }

                if (!view.TryActivateBoost())
                {
                    return false;
                }

                // Voľba je hotová: prompt preč (banner a žiara bežia do konca fázy).
                if (target == building)
                {
                    SetPromptVisible(false);
                }

                return true;
            });
    }

    private void OnIgnoreClicked()
    {
        // Nával príde normálne, len sa skryje prompt.
        SetPromptVisible(false);
    }

    // --- Vytvorenie UI v kóde ---

    private void EnsureUi()
    {
        if (canvasRoot != null)
        {
            return;
        }

        BuildingUpgradePanel style = BuildingUpgradePanel.Instance;
        Sprite panelSprite = style != null ? style.PanelSprite : null;
        Sprite buttonSprite = style != null ? style.ButtonSprite : null;
        Sprite secondarySprite = style != null ? style.SecondaryButtonSprite : null;
        // UI sa vytvára lenivo (pri prvom rushi), BuildingUpgradePanel.Instance už existuje, takže sprity sú k dispozícii.
        // Panel sa však natiahne do nízkeho obdĺžnika (740x210): PanelSprite má zmysel len s 9-slice okrajmi.
        // popup_panel.png ich nemá (vysoký panel by sa zdeformoval), preto sa vtedy zámerne použije farba.
        if (panelSprite != null && panelSprite.border == Vector4.zero)
        {
            panelSprite = null;
        }

        canvasRoot = new GameObject("SuddenRushCanvas", typeof(RectTransform));
        canvasRoot.transform.SetParent(transform, false);
        Canvas canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRoot.AddComponent<GraphicRaycaster>();

        safeArea = NewRect("SafeArea", canvasRoot.transform, Vector2.zero, Vector2.one);
        safeArea.gameObject.AddComponent<SafeAreaFitter>();

        BuildBanner();
        BuildPrompt(panelSprite, buttonSprite, secondarySprite);

        banner.gameObject.SetActive(false);
        prompt.gameObject.SetActive(false);
    }

    private void BuildBanner()
    {
        Vector2 topCenter = new Vector2(0.5f, 1f);
        Image background = NewImage("RushBanner", safeArea, null, BannerColor, topCenter, topCenter);
        background.raycastTarget = false;
        banner = background.rectTransform;
        banner.pivot = topCenter;
        banner.sizeDelta = BannerSize;
        banner.anchoredPosition = new Vector2(0f, -BannerTop);
        Outline outline = background.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.85f, 0.3f, 1f);
        outline.effectDistance = new Vector2(4f, -4f);
        // Mizne celý banner naraz (pozadie, okraj aj texty). Ťukanie neblokuje.
        bannerGroup = background.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.blocksRaycasts = false;
        bannerGroup.interactable = false;

        // Výkričník v bielom štvorci vľavo.
        Vector2 left = new Vector2(0f, 0.5f);
        Image mark = NewImage("Mark", banner, null, Color.white, left, left);
        mark.raycastTarget = false;
        mark.rectTransform.sizeDelta = new Vector2(54f, 54f);
        mark.rectTransform.anchoredPosition = new Vector2(44f, 0f);
        TMP_Text markText = NewText("Label", mark.transform, 44f, BannerColor, Vector2.zero, Vector2.one);
        markText.text = "!";
        markText.fontStyle = FontStyles.Bold;

        bannerText = NewText("Text", banner, 42f, Color.white, new Vector2(0.13f, 0.08f), new Vector2(0.97f, 0.92f));
        bannerText.fontStyle = FontStyles.Bold;
    }

    private void BuildPrompt(Sprite panelSprite, Sprite buttonSprite, Sprite secondarySprite)
    {
        Vector2 bottomCenter = new Vector2(0.5f, 0f);
        Image panel = NewImage("RushPrompt", safeArea, panelSprite, PromptColor, bottomCenter, bottomCenter);
        if (panelSprite != null)
        {
            panel.type = Image.Type.Sliced;
        }

        prompt = panel.rectTransform;
        prompt.pivot = bottomCenter;
        prompt.sizeDelta = PromptSize;
        prompt.anchoredPosition = new Vector2(0f, PromptBottom);
        Outline outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = PromptOutlineColor;
        outline.effectDistance = new Vector2(4f, -4f);

        promptTitle = NewText("Title", prompt, 32f, TextColor, new Vector2(0.04f, 0.68f), new Vector2(0.96f, 0.95f));
        promptTitle.fontStyle = FontStyles.Bold;

        staffButton = NewButton("StaffButton", buttonSprite, StaffButtonColor, "Presunúť personál sem", Color.white,
            new Vector2(0.03f, 0.27f), new Vector2(0.33f, 0.65f), out _);
        staffButton.onClick.AddListener(OnStaffClicked);

        energyButton = NewButton("EnergyButton", buttonSprite, EnergyButtonColor, "Použiť energiu", Color.white,
            new Vector2(0.35f, 0.27f), new Vector2(0.65f, 0.65f), out energyLabel);
        energyButton.onClick.AddListener(OnEnergyClicked);

        Button ignoreButton = NewButton("IgnoreButton", secondarySprite, IgnoreButtonColor, "Ignorovať", TextColor,
            new Vector2(0.67f, 0.27f), new Vector2(0.97f, 0.65f), out _);
        ignoreButton.onClick.AddListener(OnIgnoreClicked);

        reasonText = NewText("Reason", prompt, 22f, WarningColor, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.25f));
    }

    private Button NewButton(string name, Sprite sprite, Color color, string label, Color labelColor,
        Vector2 anchorMin, Vector2 anchorMax, out TMP_Text text)
    {
        Image image = NewImage(name, prompt, sprite, color, anchorMin, anchorMax);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        text = NewText("Label", image.transform, 26f, labelColor, new Vector2(0.06f, 0.1f), new Vector2(0.94f, 0.9f));
        text.text = label;
        text.fontStyle = FontStyles.Bold;
        return button;
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text.text != value)
        {
            text.text = value;
        }
    }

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
