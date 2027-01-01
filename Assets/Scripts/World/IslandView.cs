
using System;
using System.Collections.Generic;
using UnityEngine;

// BRYN-19: Zobrazí ostrov a všetky budovy z GameState.
// Skript patrí na prefab Island.
public class IslandView : MonoBehaviour
{
    // Nastavenie jedného typu budovy: kde na ostrove stojí a aké má obrázky.
    [Serializable]
    public class BuildingSlot
    {
        public BuildingType type;

        // Prázdny objekt na ostrove, na ktorého mieste sa budova vytvorí.
        public Transform anchor;

        // Obrázky podľa levelu: prvok 0 = lv1, prvok 1 = lv2, prvok 2 = lv3.
        public Sprite[] levelSprites;

        // BRYN-21: obrázok staveniska, kým budova nie je dokončená (isActive = false).
        // Ak je prázdny, nedokončená budova sa nezobrazí vôbec.
        public Sprite constructionSprite;

        // Zrkadlovo otočí obrázok budovy (aj staveniska) zľava doprava.
        public bool flipX;

        // BRYN-64/67: basic service time and guest positions for this building.
        [Min(0.1f)] public float serviceSeconds = 10f;
        [Tooltip("Guest entrance offset from the building anchor, in world units.")]
        public Vector2 guestEntranceOffset = new Vector2(0f, 0.1f);
        [Tooltip("Distance and direction between waiting guests, in world units.")]
        public Vector2 guestQueueStep = new Vector2(1.25f, -0.65f);
        [Tooltip("Kde stojí prvý hosť v rade, posun od vchodu.")]
        public Vector2 guestQueueStart = new Vector2(1.25f, -0.65f);
        [Tooltip("Posun ďalšieho radu (rad sa po 3 hosťoch zalomí, aby nesiahal do mora).")]
        public Vector2 guestQueueRowStep = new Vector2(-1.25f, -0.65f);

        // BRYN-29: Vlastná pozícia odznaku s počtom miest, v lokálnych súradniciach
        // pod budovou (rovnaké čísla ako v Inspectore počas Play).
        // Ak je vypnutá, odznak sa dá automaticky nad vrch obrázka budovy.
        public bool useCustomBadgePosition;
        public Vector2 badgeLocalPosition;
    }

    // SPA je zatiaľ iba vizuálny náhľad, bez herného stavu.
    [SerializeField] private SpriteRenderer spaPreview;
#if UNITY_EDITOR
    [SerializeField] private Sprite[] spaLevels;
    private BuildingState previewReception;

    private void LateUpdate()
    {
        if (previewReception == null || spaPreview == null || spaLevels == null || spaLevels.Length == 0)
            return;

        int index = Mathf.Clamp(previewReception.level - 1, 0, spaLevels.Length - 1);
        if (spaPreview.sprite != spaLevels[index])
            spaPreview.sprite = spaLevels[index];
    }
#endif

    [SerializeField] private BuildingView buildingPrefab;
    [SerializeField] private List<BuildingSlot> slots = new List<BuildingSlot>();

    // Budovy, ktoré sme vytvorili, aby sme ich vedeli neskôr zmazať.
    private readonly List<BuildingView> spawnedBuildings = new List<BuildingView>();

    // BRYN-147: stand beside the entrance, clear of the service queue. Even a
    // locked building has an island location and does not block a VIP request.
    public Vector3 VipStop(VipDestination destination)
    {
        if (destination == VipDestination.Spa && spaPreview != null)
            return spaPreview.transform.position + Vector3.down * 2.2f;

        foreach (BuildingView view in spawnedBuildings)
            if (view.Type == (BuildingType)destination)
                return view.GuestEntrancePosition + Vector3.down * 0.8f;

        Debug.LogWarning($"Missing VIP stop for {destination}. Using the central path.");
        return transform.position + new Vector3(1.85f, -1.9f);
    }

    // Start beží až po Awake v GameManageri, takže stav hry je už načítaný.
    private void Start()
    {
        Refresh();
    }

    // Zmaže zobrazené budovy a vytvorí ich nanovo podľa aktuálneho stavu hry.
    // Neskôr sa dá zavolať napr. po vylepšení budovy.
    public void Refresh()
    {
        foreach (BuildingView view in spawnedBuildings)
        {
            Destroy(view.gameObject);
        }
        spawnedBuildings.Clear();
#if UNITY_EDITOR
        previewReception = null;
#endif

        if (GameManager.Instance == null || GameManager.Instance.CurrentState == null)
        {
            Debug.LogWarning("IslandView: V scéne chýba GameManager, budovy sa nezobrazia.");
            return;
        }

        foreach (BuildingState building in GameManager.Instance.CurrentState.buildings)
        {
            // Nedokončené budovy (isActive = false) zobrazí BuildingView ako stavenisko
            // a po dokončení sa samy prepnú na hotovú budovu.
#if UNITY_EDITOR
            if (building.type == BuildingType.Reception) previewReception = building;
#endif
            BuildingSlot slot = slots.Find(s => s.type == building.type);
            if (slot == null || slot.anchor == null)
            {
                Debug.LogWarning($"IslandView: Pre budovu {building.type} chýba miesto (anchor) na ostrove.");
                continue;
            }

            Sprite sprite = GetSprite(slot, building.level);
            if (sprite == null)
            {
                Debug.LogWarning($"IslandView: Pre budovu {building.type} chýba obrázok.");
                continue;
            }

            BuildingView view = Instantiate(buildingPrefab, slot.anchor.position, Quaternion.identity, slot.anchor);
            Vector2? badgePosition = slot.useCustomBadgePosition ? slot.badgeLocalPosition : (Vector2?)null;
            view.Setup(building.type, sprite, badgePosition,
                slot.serviceSeconds, slot.guestEntranceOffset, slot.guestQueueStep, slot.levelSprites, slot.constructionSprite, slot.flipX,
                slot.guestQueueStart, slot.guestQueueRowStep);
            spawnedBuildings.Add(view);
        }
    }

    // Vráti obrázok pre daný level. Level 1 je v poli na indexe 0.
    // Ak pre level obrázok nie je, použije sa najbližší dostupný.
    private Sprite GetSprite(BuildingSlot slot, int level)
    {
        if (slot.levelSprites == null || slot.levelSprites.Length == 0)
        {
            return null;
        }

        int index = Mathf.Clamp(level - 1, 0, slot.levelSprites.Length - 1);
        return slot.levelSprites[index];
    }
}
