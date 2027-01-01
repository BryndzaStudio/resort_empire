using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BuildingUpgradePanel;

// BRYN-143: the invitation belongs to the HUD. Opening it never pauses the wave.
public sealed class VipInvitationPanel
{
    private static readonly Color Ink = new Color32(92, 48, 15, 255);
    private static readonly Color Teal = new Color32(12, 93, 88, 255);
    private readonly BoatController boat;
    private readonly Button launcher;
    private readonly TMP_Text launcherText;
    private readonly GameObject overlay;
    private readonly TMP_Text title;
    private readonly TMP_Text guestName;
    private readonly Image portrait;
    private readonly TMP_Text[] rows = new TMP_Text[4];
    private readonly TMP_Text[] costs = new TMP_Text[4];
    private readonly Button accept;
    private readonly Button later;
    private readonly Button decline;
    private readonly Button close;
    private VipInvitation invitation;
    private VipGuest guest;
    private VipDecision decision;

    public VipInvitationPanel(Transform hud, BoatController boat)
    {
        this.boat = boat;
        BuildingUpgradePanel style = BuildingUpgradePanel.Instance;
        Sprite primary = style != null ? style.ButtonSprite : null;
        Sprite secondary = style != null ? style.SecondaryButtonSprite : null;
        Vector2 topLeft = new Vector2(0, 1);
        Image badge = NewImage("VipButton", hud, primary, Teal, topLeft, topLeft);
        badge.rectTransform.pivot = topLeft;
        badge.rectTransform.anchoredPosition = new Vector2(40, -315);
        badge.rectTransform.sizeDelta = new Vector2(300, 75);
        launcher = badge.gameObject.AddComponent<Button>();
        launcher.targetGraphic = badge;
        launcher.onClick.AddListener(Open);
        launcherText = NewText("Label", badge.transform, 32, Color.white,
            new Vector2(0.06f, 0.1f), new Vector2(0.94f, 0.9f));
        launcherText.fontStyle = FontStyles.Bold;

        overlay = NewImage("VipPreview", hud, null, new Color(0, 0, 0, 0.45f),
            Vector2.zero, Vector2.one).gameObject;
        Canvas canvas = overlay.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 80;
        overlay.AddComponent<GraphicRaycaster>();
        Vector2 center = new Vector2(0.5f, 0.5f);
        Image panel = NewImage("Invitation", overlay.transform, style != null ? style.PanelSprite : null,
            new Color(1f, 0.92f, 0.76f), center, center);
        panel.rectTransform.sizeDelta = new Vector2(880, 810);
        Transform body = panel.transform;
        title = NewText("Title", body, 40, Ink, new Vector2(0.18f, 0.87f), new Vector2(0.82f, 0.97f));
        portrait = NewImage("Portrait", body, null, Color.white,
            new Vector2(0.10f, 0.67f), new Vector2(0.27f, 0.84f));
        portrait.preserveAspect = true;
        guestName = NewText("Guest", body, 37, Teal, new Vector2(0.27f, 0.70f), new Vector2(0.91f, 0.82f));
        guestName.fontStyle = FontStyles.Bold;
        guestName.alignment = TextAlignmentOptions.Left;
        NewText("Requirements", body, 23, Ink, new Vector2(0.11f, 0.62f), new Vector2(0.71f, 0.68f))
            .text = "Požiadavky • budovy a personál";
        NewText("Materials", body, 23, Ink, new Vector2(0.71f, 0.62f), new Vector2(0.91f, 0.68f))
            .text = "Materiály";
        for (int i = 0; i < rows.Length; i++)
        {
            float top = 0.62f - 0.107f * i;
            Image row = NewImage("Request" + i, body, null, new Color(0.53f, 0.30f, 0.05f, 0.08f),
                new Vector2(0.09f, top - 0.10f), new Vector2(0.91f, top));
            rows[i] = NewText("Details", row.transform, 27, Ink, new Vector2(0.035f, 0.04f), new Vector2(0.77f, 0.96f));
            rows[i].alignment = TextAlignmentOptions.Left;
            costs[i] = NewText("Amount", row.transform, 30, Teal, new Vector2(0.77f, 0), Vector2.one);
        }

        decline = ActionButton(body, "Decline", "Odmietnuť", secondary, Ink, 0.08f, 0.34f);
        later = ActionButton(body, "Later", "Neskôr", secondary, Ink, 0.36f, 0.62f);
        accept = ActionButton(body, "Accept", "Prijať", primary, Color.white, 0.64f, 0.92f);
        close = ActionButton(body, "CloseVisit", "Zavrieť", secondary, Ink, 0.32f, 0.68f);
        decline.onClick.AddListener(() => Respond(VipDecision.Declined));
        later.onClick.AddListener(() => Respond(VipDecision.Later));
        accept.onClick.AddListener(() => Respond(VipDecision.Accepted));
        close.onClick.AddListener(() => overlay.SetActive(false));
        overlay.SetActive(false);
    }

    private static Button ActionButton(Transform parent, string name, string label, Sprite sprite,
        Color color, float left, float right)
    {
        Image image = NewImage(name, parent, sprite, new Color(0.92f, 0.7f, 0.25f),
            new Vector2(left, 0.065f), new Vector2(right, 0.165f));
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        NewText("Label", image.transform, 29, color, new Vector2(0.08f, 0.1f), new Vector2(0.92f, 0.9f))
            .text = label;
        return button;
    }

    public void Refresh(VipInvitation current, WaveManager wave)
    {
        bool visible = wave != null && (wave.IsAwaitingWave || wave.IsWaveRunning)
            && current.decision != VipDecision.Declined;
        if (launcher.gameObject.activeSelf != visible) launcher.gameObject.SetActive(visible);
        if (!visible && overlay.activeSelf) overlay.SetActive(false);
        if (invitation == current && guest == current.guest && decision == current.decision) return;

        overlay.SetActive(false);
        invitation = current;
        guest = current.guest;
        decision = current.decision;
        launcherText.text = decision == VipDecision.Accepted ? "VIP návšteva" : "VIP pozvánka";
    }

    private void Open()
    {
        VipOffer offer = VipOffer.For(guest);
        bool pending = invitation.CanRespond;
        title.text = pending ? "VIP pozvánka" : "Návšteva prijatá";
        guestName.text = offer.title;
        portrait.sprite = boat != null ? boat.VipPortrait(offer.portraitIndex) : null;
        portrait.enabled = portrait.sprite != null;
        for (int i = 0; i < rows.Length; i++)
        {
            VipOffer.Request request = offer.requests[i];
            string needs = request.building;
            if (request.role != StaffRole.None)
                needs += (needs == null ? "" : " • ") + StaffHiringPanel.Name(request.role);
            string bonus = i == rows.Length - 1 ? "<color=#0C5D58>Bonus • </color>" : "";
            rows[i].text = $"<b>{bonus}{request.title}</b>\n<size=85%>{needs}</size>";
            costs[i].text = request.materials == 0 ? "–" : request.materials.ToString();
        }
        accept.gameObject.SetActive(pending);
        later.gameObject.SetActive(pending);
        decline.gameObject.SetActive(pending);
        close.gameObject.SetActive(!pending);
        overlay.SetActive(true);
    }

    private void Respond(VipDecision choice)
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager.IsPaused || !overlay.activeInHierarchy ||
            manager.CurrentState?.vip != invitation || !invitation.Respond(guest, choice)) return;
        overlay.SetActive(false);
        manager.SaveGame();
        Refresh(invitation, WaveManager.Instance);
    }
}
