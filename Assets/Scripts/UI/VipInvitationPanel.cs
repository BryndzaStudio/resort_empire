using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BuildingUpgradePanel;

// BRYN-143: the invitation belongs to the HUD. Opening it never pauses the wave.
public sealed class VipInvitationPanel
{
    private static readonly Color Ink = new Color32(92, 48, 15, 255);
    private static readonly Color Teal = new Color32(12, 93, 88, 255);
    private static readonly Color MissingStaff = new Color32(157, 50, 19, 255);
    private readonly BoatController boat;
    private readonly Button launcher;
    private readonly TMP_Text launcherText;
    private readonly GameObject overlay;
    private readonly TMP_Text title;
    private readonly TMP_Text guestName;
    private readonly Image portrait;
    private readonly TMP_Text summary;
    private readonly TMP_Text columnTitle;
    private readonly TMP_Text[] rows = new TMP_Text[4];
    private readonly TMP_Text[] caps = new TMP_Text[4];
    private readonly TMP_Text[] costs = new TMP_Text[4];
    private readonly Button[] supply = new Button[4];
    private readonly Button accept;
    private readonly Button later;
    private readonly Button decline;
    private readonly Button close;
    private VipInvitation invitation;
    private VipGuest guest;
    private VipDecision decision;
    private (int materials, int completed, bool arrived, bool arriving) lastSummary;
    private bool arriving;
    private int lastSeconds;
    private int lastRosterCount;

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
        panel.rectTransform.sizeDelta = new Vector2(1120, 810);
        Transform body = panel.transform;
        title = NewText("Title", body, 40, Ink, new Vector2(0.18f, 0.87f), new Vector2(0.82f, 0.97f));
        portrait = NewImage("Portrait", body, null, Color.white,
            new Vector2(0.10f, 0.67f), new Vector2(0.27f, 0.84f));
        portrait.preserveAspect = true;
        guestName = NewText("Guest", body, 37, Teal, new Vector2(0.27f, 0.70f), new Vector2(0.91f, 0.82f));
        guestName.fontStyle = FontStyles.Bold;
        guestName.alignment = TextAlignmentOptions.Left;
        summary = NewText("VisitSummary", body, 25, Ink, new Vector2(0.27f, 0.665f), new Vector2(0.92f, 0.735f));
        summary.alignment = TextAlignmentOptions.Left;
        NewText("Requirements", body, 23, Ink, new Vector2(0.09f, 0.62f), new Vector2(0.48f, 0.68f))
            .text = "Požiadavky • budovy a personál";
        NewText("Maximum", body, 23, Ink, new Vector2(0.48f, 0.62f), new Vector2(0.63f, 0.68f))
            .text = "Max. hviezd";
        columnTitle = NewText("Materials", body, 23, Ink, new Vector2(0.63f, 0.62f), new Vector2(0.91f, 0.68f));
        for (int i = 0; i < rows.Length; i++)
        {
            float top = 0.62f - 0.107f * i;
            Image row = NewImage("Request" + i, body, null, new Color(0.53f, 0.30f, 0.05f, 0.08f),
                new Vector2(0.09f, top - 0.10f), new Vector2(0.91f, top));
            rows[i] = NewText("Details", row.transform, 27, Ink, new Vector2(0.025f, 0.04f), new Vector2(0.48f, 0.96f));
            rows[i].alignment = TextAlignmentOptions.Left;
            caps[i] = NewText("StaffStarCap", row.transform, 30, Teal, new Vector2(0.48f, 0), new Vector2(0.66f, 1));
            caps[i].fontStyle = FontStyles.Bold;
            costs[i] = NewText("Amount", row.transform, 30, Teal, new Vector2(0.66f, 0), Vector2.one);
            int index = i;
            supply[i] = ActionButton(row.transform, "Supply" + i, "", primary, Color.white, 0.82f, 0.99f);
            var rect = (RectTransform)supply[i].transform;
            rect.anchorMin = new Vector2(0.82f, 0.09f);
            rect.anchorMax = new Vector2(0.99f, 0.91f);
            supply[i].onClick.AddListener(() => Supply(index));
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
        arriving = wave != null && wave.IsWaveRunning && boat != null && boat.VipPassenger == current.guest;
        launcherText.text = current.decision != VipDecision.Accepted ? "VIP pozvánka" :
            current.arrived ? "VIP návšteva" : arriving ? "VIP prichádza" : "VIP • ďalšia vlna";
        if (launcher.gameObject.activeSelf != visible) launcher.gameObject.SetActive(visible);
        if (!visible && overlay.activeSelf) overlay.SetActive(false);
        if (invitation == current && guest == current.guest && decision == current.decision)
        {
            if (overlay.activeSelf)
            {
                if (lastRosterCount != GameManager.Instance.CurrentState.hiredRoles.Count) RefreshStaff();
                if (decision == VipDecision.Accepted) RefreshBoard();
            }
            return;
        }

        overlay.SetActive(false);
        invitation = current;
        guest = current.guest;
        decision = current.decision;
    }

    private void Open()
    {
        VipOffer offer = VipOffer.For(guest);
        bool pending = invitation.CanRespond;
        title.text = pending ? "VIP pozvánka" : "VIP požiadavky";
        columnTitle.text = pending ? "Materiály" : "Stav";
        if (pending) summary.text = "Príde s ďalšou vlnou. Rozhoduje personál pri štarte požiadavky.";
        summary.textWrappingMode = TextWrappingModes.NoWrap;
        guestName.rectTransform.anchorMin = new Vector2(0.27f, 0.73f);
        guestName.text = offer.title;
        portrait.sprite = boat != null ? boat.VipPortrait(offer.portraitIndex) : null;
        portrait.enabled = portrait.sprite != null;
        RefreshStaff();
        for (int i = 0; i < rows.Length; i++)
        {
            VipOffer.Request request = offer.requests[i];
            costs[i].rectTransform.anchorMax = Vector2.one;
            costs[i].color = Teal;
            supply[i].gameObject.SetActive(false);
            if (pending)
                costs[i].text = request.materials == 0 ? "–" : request.materials.ToString();
            else
                supply[i].GetComponentInChildren<TMP_Text>(true).text = $"Dodať {request.materials}";
        }
        accept.gameObject.SetActive(pending);
        later.gameObject.SetActive(pending);
        decline.gameObject.SetActive(pending);
        close.gameObject.SetActive(!pending);
        if (!pending)
        {
            lastSummary = (-1, -1, false, false);
            lastSeconds = -1;
            RefreshBoard();
        }
        overlay.SetActive(true);
    }

    private void RefreshStaff()
    {
        GameState state = GameManager.Instance.CurrentState;
        lastRosterCount = state.hiredRoles.Count;
        VipOffer offer = VipOffer.For(guest);
        for (int i = 0; i < rows.Length; i++)
        {
            VipOffer.Request request = offer.requests[i];
            int cap = invitation.StaffStarCap(i, state);
            bool missing = cap < VipInvitation.FullStars;
            Color color = missing ? MissingStaff : Teal;
            caps[i].color = color;
            caps[i].text = $"{cap} / {VipInvitation.FullStars}";

            string needs = request.LocationName;
            if (request.role != StaffRole.None)
            {
                string role = StaffHiringPanel.Name(request.role);
                string status = !missing ? "najatý" : state.HasRole(request.role) ? "chýbal pri štarte" : "chýba";
                needs += $" • <color=#{ColorUtility.ToHtmlStringRGB(color)}>{role} – {status}</color>";
            }
            string bonus = i == rows.Length - 1 ? "<color=#0C5D58>Bonus • </color>" : "";
            rows[i].text = $"<b>{bonus}{request.title}</b>\n<size=85%>{needs}</size>";
        }
    }

    // BRYN-147: use the same four rows after acceptance. Only missing requests
    // have an action. Ready requests start automatically when the VIP is free.
    private void RefreshBoard()
    {
        GameManager manager = GameManager.Instance;
        int materials = manager.CurrentState.materials;
        int completed = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            VipRequestProgress progress = invitation.requests[i];
            bool missing = progress.status == VipRequestStatus.Missing;
            TMP_Text status = costs[i];
            if (supply[i].gameObject.activeSelf != missing)
            {
                supply[i].gameObject.SetActive(missing);
                status.rectTransform.anchorMax = new Vector2(missing ? 0.82f : 1f, 1f);
            }
            switch (progress.status)
            {
                case VipRequestStatus.Missing:
                    int price = VipOffer.For(guest).requests[i].materials;
                    supply[i].interactable = !manager.IsPaused && materials >= price;
                    status.color = Ink;
                    status.text = "Čaká na\nmateriály";
                    break;
                case VipRequestStatus.Ready:
                    status.color = Teal;
                    status.text = "Pripravená";
                    break;
                case VipRequestStatus.InProgress:
                    status.color = Teal;
                    if (!progress.atDestination)
                    {
                        lastSeconds = -1;
                        status.text = "VIP je na ceste";
                    }
                    else if (lastSeconds != Mathf.CeilToInt(progress.secondsLeft))
                    {
                        lastSeconds = Mathf.CeilToInt(progress.secondsLeft);
                        status.SetText("Prebieha • {0} s", lastSeconds);
                    }
                    break;
                case VipRequestStatus.Completed:
                    status.color = Teal;
                    status.text = "Dokončená";
                    if (i < rows.Length - 1) completed++;
                    break;
            }
        }
        if (lastSummary == (materials, completed, invitation.arrived, arriving)) return;
        lastSummary = (materials, completed, invitation.arrived, arriving);
        summary.SetText(invitation.arrived ? "Materiály: {0}     Základné: {1}/3" :
            arriving ? "Materiály: {0}     VIP prichádza na ostrov" :
            "Materiály: {0}     VIP príde s ďalšou vlnou", materials, completed);
    }

    private void Supply(int index)
    {
        GameManager manager = GameManager.Instance;
        GameState state = manager.CurrentState;
        VipInvitation visit = invitation;
        VipGuest expected = guest;
        var request = VipOffer.For(expected).requests[index];
        PurchaseConfirmationPanel.Show($"Dodať materiály na požiadavku „{request.title}“?",
            request.materials, request.materials == 1 ? "materiál" : "materiály", () =>
            {
                if (manager == null || manager.IsPaused || manager.CurrentState != state ||
                    !overlay.activeInHierarchy || state.vip != visit || visit.guest != expected ||
                    !state.TrySupplyVipRequest(index, request.materials)) return false;
                manager.SaveGame();
                RefreshBoard();
                return true;
            });
    }

    private void Respond(VipDecision choice)
    {
        GameManager manager = GameManager.Instance;
        if (manager == null || manager.IsPaused || !overlay.activeInHierarchy ||
            manager.CurrentState?.vip != invitation ||
            !invitation.Respond(guest, choice, manager.CurrentState, manager.Config)) return;
        overlay.SetActive(false);
        manager.SaveGame();
        Refresh(invitation, WaveManager.Instance);
    }
}
