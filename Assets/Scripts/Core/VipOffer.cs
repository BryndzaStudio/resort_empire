// The pier and SPA are destinations without wave queues or worker slots.
public enum VipDestination
{
    Pier = -2, Spa = -1,
    Reception = BuildingType.Reception,
    Restaurant = BuildingType.Restaurant,
    BeachBar = BuildingType.BeachBar,
    Pool = BuildingType.Pool,
    Bungalows = BuildingType.Bungalows
}

// BRYN-143/147: preview and live requests share the same order. The last request is a bonus.
public sealed class VipOffer
{
    public readonly string title;
    public readonly int portraitIndex;
    public readonly Request[] requests;

    public readonly struct Request
    {
        public readonly string title;
        public readonly VipDestination destination;
        public string LocationName => destination switch
        {
            VipDestination.Spa => "SPA",
            VipDestination.Pier => "Mólo",
            _ => WaveRating.DisplayName((BuildingType)destination)
        };
        public readonly StaffRole role;
        public readonly int materials;

        public Request(string title, VipDestination destination, StaffRole role, int materials)
        {
            this.title = title;
            this.destination = destination;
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
            new Request("Privítanie v rezorte", VipDestination.Reception, StaffRole.Receptionist, 0),
            new Request("Degustačné menu", VipDestination.Restaurant, StaffRole.Chef, 1),
            new Request("Plavba okolo ostrova", VipDestination.Pier, StaffRole.Captain, 2),
            new Request("Drink pri západe slnka", VipDestination.BeachBar, StaffRole.Bartender, 1)),
        new VipOffer("Svadobný pár", 2,
            new Request("Kvetinová výzdoba", VipDestination.Bungalows, StaffRole.Bellhop, 3),
            new Request("Masáž pre dvoch", VipDestination.Spa, StaffRole.None, 1),
            new Request("Súkromná večera", VipDestination.Restaurant, StaffRole.Chef, 2),
            new Request("Raňajky do izby", VipDestination.Bungalows, StaffRole.Butler, 0)),
        new VipOffer("Investor", 0,
            new Request("Expresné ubytovanie", VipDestination.Reception, StaffRole.Receptionist, 0),
            new Request("Príprava apartmánu", VipDestination.Bungalows, StaffRole.Butler, 2),
            new Request("Pracovný obed", VipDestination.Restaurant, StaffRole.Chef, 1),
            new Request("Súkromná plavba", VipDestination.Pier, StaffRole.Captain, 2)),
        new VipOffer("Influencer", 3,
            new Request("Fotenie pri bazéne", VipDestination.Pool, StaffRole.Lifeguard, 1),
            new Request("Wellness video", VipDestination.Spa, StaffRole.None, 2),
            new Request("Tropické nápoje", VipDestination.BeachBar, StaffRole.Bartender, 1),
            new Request("Výlet na jachte", VipDestination.Pier, StaffRole.Captain, 2))
    };

    public static VipOffer For(VipGuest guest) => Offers[(int)guest];
}
