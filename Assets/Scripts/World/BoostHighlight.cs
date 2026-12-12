using UnityEngine;

// BRYN-32: Boostnutá budova je vizuálne zvýraznená. Kým je boost aktívny (BRYN-72, do konca vlny),
// za budovou pulzuje zlatá žiara a budova sa v rovnakom rytme zafarbí do zlatista.
// Veľkosť žiary závisí od levelu budovy: väčšia budova (vyšší level) má väčšiu žiaru, aby ju bolo vidno.
// Po skončení boostu sa budova vráti do pôvodného vzhľadu.
// Komponent si pridáva BuildingView sám, do scény ani do prefabu ho netreba dávať.
public class BoostHighlight : MonoBehaviour
{
    // Vzhľad (dá sa doladiť tu).
    private const float PulseSpeed = 5f;           // rýchlosť pulzovania (vyššie = rýchlejšie)
    // O koľko je žiara väčšia ako obrázok budovy podľa levelu: level 1 = +45 %, level 2 = +60 %, level 3 = +75 %.
    private static readonly float[] GlowSizeByLevel = { 1.45f, 1.6f, 1.75f };
    private const float GlowMinAlpha = 0.6f;
    private const float GlowMaxAlpha = 1f;
    private const float TintStrength = 0.75f;      // ako veľmi sa budova zafarbí do zlatista (0 – 1)
    private static readonly Color GlowColor = new Color(1f, 0.75f, 0.1f, 1f);
    private static readonly Color TintColor = new Color(1f, 0.85f, 0.3f, 1f);

    // Mäkký kruh žiary, vytvorí sa v kóde len raz.
    private const int GlowTextureSize = 128;
    private static Sprite glowSprite;

    private BuildingView view;
    private SpriteRenderer building;
    private SpriteRenderer glow;
    private bool shown;

    // Volá BuildingView v Awake.
    public void Init(BuildingView buildingView, SpriteRenderer buildingRenderer)
    {
        view = buildingView;
        building = buildingRenderer;

        GameObject glowObject = new GameObject("BoostGlow");
        glowObject.transform.SetParent(transform, false);
        glow = glowObject.AddComponent<SpriteRenderer>();
        glow.sprite = GetGlowSprite();
        glow.enabled = false;
    }

    // LateUpdate: až po BuildingView.Update, ktorý môže zmeniť obrázok budovy (upgrade, odomknutie).
    private void LateUpdate()
    {
        if (view == null || building == null)
        {
            return;
        }

        bool active = view.IsBoostActive && building.enabled && building.sprite != null;
        if (!active)
        {
            if (shown)
            {
                glow.enabled = false;
                building.color = Color.white;
                shown = false;
            }

            return;
        }

        shown = true;
        glow.enabled = true;

        // Žiara je vycentrovaná na obrázok budovy (aj zrkadlený) a o kúsok väčšia.
        Bounds bounds = building.sprite.bounds;
        float centerX = building.flipX ? -bounds.center.x : bounds.center.x;
        glow.transform.localPosition = new Vector3(centerX, bounds.center.y, 0f);
        float glowSize = GlowSizeForLevel(view.State != null ? view.State.level : 1);
        glow.transform.localScale = new Vector3(bounds.size.x * glowSize, bounds.size.y * glowSize, 1f);
        glow.sortingOrder = building.sortingOrder - 1; // tesne za budovou

        // Pulz 0 – 1 – 0.
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * PulseSpeed);
        glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, Mathf.Lerp(GlowMinAlpha, GlowMaxAlpha, pulse));
        building.color = Color.Lerp(Color.white, TintColor, pulse * TintStrength);
    }

    // Level mimo rozsahu dostane najbližšiu hodnotu.
    private static float GlowSizeForLevel(int level)
    {
        int index = Mathf.Clamp(level - 1, 0, GlowSizeByLevel.Length - 1);
        return GlowSizeByLevel[index];
    }

    private void OnDisable()
    {
        if (building != null)
        {
            building.color = Color.white;
        }

        if (glow != null)
        {
            glow.enabled = false;
        }

        shown = false;
    }

    // Biely kruh, ktorý od stredu k okraju plynulo mizne. Veľkosť 1 x 1 jednotka (farbí sa cez color).
    // BRYN-59: rovnaký kruh používa aj SuddenRushHighlight (červená žiara náhleho návalu).
    internal static Sprite GetGlowSprite()
    {
        if (glowSprite != null)
        {
            return glowSprite;
        }

        Texture2D texture = new Texture2D(GlowTextureSize, GlowTextureSize, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        float half = GlowTextureSize / 2f;
        for (int y = 0; y < GlowTextureSize; y++)
        {
            for (int x = 0; x < GlowTextureSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                // Plný stred a mäkký okraj (silnejšie ako lineárny pokles).
                float alpha = Mathf.Clamp01((1f - distance) / 0.6f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, alpha)));
            }
        }
        texture.Apply();

        glowSprite = Sprite.Create(texture, new Rect(0, 0, GlowTextureSize, GlowTextureSize),
            new Vector2(0.5f, 0.5f), GlowTextureSize);
        return glowSprite;
    }
}
