using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BuildingUpgradePanel;

// BRYN-38: second page of the building panel, sharing its canvas and blocker.
public sealed class StaffHiringPanel
{
    private static readonly Color Ink = new Color(0.35f, 0.2f, 0.08f);
    private readonly GameObject details;
    private readonly GameObject page;
    private readonly TMP_Text managerInfo;
    private readonly TMP_Text balance;
    private readonly Button[] buttons = new Button[3];
    private readonly TMP_Text[] labels = new TMP_Text[3];
    private readonly StaffRole[] roles = { StaffRole.None, StaffRole.Butler, StaffRole.Captain };
    private BuildingState building;
    private (int coins, int hires, int managerCost, int specialistCost, float speed, bool available) lastOffer;

    public bool IsOpen => page.activeSelf;

    public StaffHiringPanel(BuildingUpgradePanel style, GameObject details)
    {
        this.details = details;
        Vector2 center = new Vector2(0.5f, 0.5f);
        Image panel = NewImage("StaffHiring", details.transform.parent, style.PanelSprite,
            new Color(0.96f, 0.88f, 0.7f), center, center);
        panel.rectTransform.sizeDelta = ((RectTransform)details.transform).sizeDelta;
        page = panel.gameObject;
        Text("Title", 38, 0.87f, 0.97f).text = "Nábor personálu";
        managerInfo = Text("ManagerInfo", 28, 0.72f, 0.83f);
        Text("VipInfo", 25, 0.49f, 0.59f).text = "VIP špecialisti pre celý rezort\nVIP požiadavky zatiaľ nie sú dostupné.";
        balance = Text("Balance", 25, 0.18f, 0.24f);

        float[] bottoms = { 0.61f, 0.38f, 0.26f };
        for (int i = 0; i < roles.Length; i++)
        {
            int index = i;
            buttons[i] = MakeButton("Hire" + (i == 0 ? "Manager" : roles[i].ToString()),
                style.ButtonSprite, bottoms[i], out labels[i]);
            buttons[i].onClick.AddListener(() => Hire(roles[index]));
        }
        Button back = MakeButton("Back", style.SecondaryButtonSprite, 0.065f, out TMP_Text caption);
        caption.text = "Späť";
        caption.color = Ink;
        back.onClick.AddListener(Hide);
        page.SetActive(false);
    }

    private TMP_Text Text(string name, float size, float bottom, float top) =>
        NewText(name, page.transform, size, Ink, new Vector2(0.10f, bottom), new Vector2(0.90f, top));

    private Button MakeButton(string name, Sprite sprite, float bottom, out TMP_Text label)
    {
        Image image = NewImage(name, page.transform, sprite, new Color(0.3f, 0.7f, 0.2f),
            new Vector2(0.14f, bottom), new Vector2(0.86f, bottom + 0.105f));
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        label = NewText("Label", image.transform, 28, Color.white, new Vector2(0.07f, 0.1f), new Vector2(0.93f, 0.9f));
        label.fontStyle = FontStyles.Bold;
        return button;
    }

    public void Show(BuildingState target)
    {
        building = target;
        roles[0] = target.ManagerRole;
        details.SetActive(false);
        page.SetActive(true);
        Refresh(true);
    }

    public void Hide()
    {
        building = null;
        page.SetActive(false);
        details.SetActive(true);
    }

    public void Refresh(bool force = false)
    {
        GameManager manager = GameManager.Instance;
        GameState state = manager.CurrentState;
        // The parent polls every frame. Rebuild labels only when an offer changes.
        var offer = (state.coins, state.hiredRoles.Count, manager.RoleCost(roles[0]),
            manager.RoleCost(StaffRole.Butler), manager.ManagerSpeedMultiplier, manager.CanHireStaff);
        if (!force && offer == lastOffer) return;
        lastOffer = offer;

        managerInfo.text = $"Manažér • {WaveRating.DisplayName(building.type)}\nRýchlosť obsluhy ×{manager.ManagerSpeedMultiplier:0.##}";
        balance.text = manager.CanHireStaff ? $"Mince: {TopBarHud.Format(state.coins)}" : "Nábor je pozastavený.";
        for (int i = 0; i < roles.Length; i++)
        {
            StaffRole role = roles[i];
            bool hired = state.HasRole(role);
            int price = manager.RoleCost(role);
            buttons[i].interactable = manager.CanHireRole(role);
            labels[i].color = buttons[i].interactable ? Color.white : Ink;
            labels[i].text = hired ? $"{Name(role)} – najatý" : $"{Name(role)} – {TopBarHud.Format(price)} mincí";
        }
    }

    private void Hire(StaffRole role)
    {
        GameManager manager = GameManager.Instance;
        if (!manager.CanHireRole(role)) return;
        GameState state = manager.CurrentState;
        BuildingState target = building;
        int price = manager.RoleCost(role);
        PurchaseConfirmationPanel.Show($"Najať na pozíciu {Name(role)}?", price, "mincí",
            () => manager != null && manager.CurrentState == state && building == target &&
                page.activeInHierarchy && target.isActive && manager.TryHireRole(role, price));
    }

    private static string Name(StaffRole role) => role switch
    {
        StaffRole.Receptionist => "Recepčný",
        StaffRole.Chef => "Šéfkuchár",
        StaffRole.Bartender => "Barman",
        StaffRole.Lifeguard => "Plavčík",
        StaffRole.Bellhop => "Nosič batožiny",
        StaffRole.Butler => "Komorník",
        StaffRole.Captain => "Kapitán",
        _ => role.ToString()
    };
}
