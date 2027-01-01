// BRYN-143: example content for the invitation preview. The last request is a bonus.
public sealed class VipOffer
{
    public readonly string title;
    public readonly int portraitIndex;
    public readonly Request[] requests;

    public readonly struct Request
    {
        public readonly string title;
        public readonly string building;
        public readonly StaffRole role;
        public readonly int materials;

        public Request(string title, string building, StaffRole role, int materials)
        {
            this.title = title;
            this.building = building;
            this.role = role;
            this.materials = materials;
        }
    }

    private VipOffer(string title, int portraitIndex, params Request[] requests)
    {
        this.title = title;
        this.portraitIndex = portraitIndex;
        this.requests = requests;
    }

    // Portrait indices refer to the existing VIP sprites on the Boat prefab.
    private static readonly VipOffer[] Offers =
    {
        new VipOffer("Cestovateľský bloger", 1,
            new Request("Privítanie v rezorte", "Recepcia", StaffRole.Receptionist, 0),
            new Request("Degustačné menu", "Reštaurácia", StaffRole.Chef, 1),
            new Request("Plavba okolo ostrova", null, StaffRole.Captain, 2),
            new Request("Drink pri západe slnka", "Beach bar", StaffRole.Bartender, 1)),
        new VipOffer("Svadobný pár", 2,
            new Request("Kvetinová výzdoba", "Bungalovy", StaffRole.Bellhop, 3),
            new Request("Masáž pre dvoch", "SPA", StaffRole.None, 1),
            new Request("Súkromná večera", "Reštaurácia", StaffRole.Chef, 2),
            new Request("Raňajky do izby", "Bungalovy", StaffRole.Butler, 0)),
        new VipOffer("Investor", 0,
            new Request("Expresné ubytovanie", "Recepcia", StaffRole.Receptionist, 0),
            new Request("Príprava apartmánu", "Bungalovy", StaffRole.Butler, 2),
            new Request("Pracovný obed", "Reštaurácia", StaffRole.Chef, 1),
            new Request("Súkromná plavba", null, StaffRole.Captain, 2)),
        new VipOffer("Influencer", 3,
            new Request("Fotenie pri bazéne", "Bazén", StaffRole.Lifeguard, 1),
            new Request("Wellness video", "SPA", StaffRole.None, 2),
            new Request("Tropické nápoje", "Beach bar", StaffRole.Bartender, 1),
            new Request("Výlet na jachte", null, StaffRole.Captain, 2))
    };

    public static VipOffer For(VipGuest guest) => Offers[(int)guest];
}
