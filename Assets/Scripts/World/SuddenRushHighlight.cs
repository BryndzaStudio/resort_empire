using UnityEngine;

// BRYN-59: Cieľová budova náhleho návalu je počas fázy rushu zvýraznená červenou pulzujúcou žiarou
// (odlišnou od zlatého boostu z BoostHighlight: iná farba, rýchlejší pulz, väčšia a o vrstvu nižšie,
// takže pri súčasnom booste je za zlatou žiarou vidieť červený prstenec).
// Komponent pridáva a odoberá SuddenRushUi z kódu (Attach / Detach), BuildingView sa nemení.
// Vzhľad (farba, pulz, veľkosť) je v konštantách SuddenRushUi.
public class SuddenRushHighlight : MonoBehaviour
{
    private BuildingView view;
    private SpriteRenderer building;
    private SpriteRenderer glow;
    private bool tinted;

    // Pridá žiaru na budovu. Ak už na nej je, vráti existujúcu (nikdy nie sú dve).
    public static SuddenRushHighlight Attach(BuildingView view)
    {
        if (view == null)
        {
            return null;
        }

        SuddenRushHighlight highlight = view.GetComponent<SuddenRushHighlight>();
        if (highlight == null)
        {
            highlight = view.gameObject.AddComponent<SuddenRushHighlight>();
            highlight.Init(view);
        }

        return highlight;
    }

    public void Detach()
    {
        Destroy(this);
    }

    private void Init(BuildingView buildingView)
    {
        view = buildingView;
        building = buildingView.GetComponent<SpriteRenderer>();

        GameObject glowObject = new GameObject("RushGlow");
        glowObject.transform.SetParent(transform, false);
        glow = glowObject.AddComponent<SpriteRenderer>();
        glow.sprite = BoostHighlight.GetGlowSprite();
        glow.enabled = false;
    }

    // LateUpdate: až po BuildingView.Update, ktorý môže zmeniť obrázok budovy.
    private void LateUpdate()
    {
        if (view == null || building == null || glow == null)
        {
            return;
        }

        bool visible = building.enabled && building.sprite != null;
        glow.enabled = visible;
        if (!visible)
        {
            return;
        }

        // Vycentrovaná na obrázok budovy (aj zrkadlený), väčšia ako zlatá žiara boostu.
        Bounds bounds = building.sprite.bounds;
        float centerX = building.flipX ? -bounds.center.x : bounds.center.x;
        glow.transform.localPosition = new Vector3(centerX, bounds.center.y, 0f);
        glow.transform.localScale = new Vector3(bounds.size.x * SuddenRushUi.GlowSize,
            bounds.size.y * SuddenRushUi.GlowSize, 1f);
        glow.sortingOrder = building.sortingOrder - 2; // za zlatou žiarou boostu (tá má -1)

        // Pulz 0 – 1 – 0.
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * SuddenRushUi.GlowPulseSpeed);
        Color color = SuddenRushUi.GlowColor;
        color.a = Mathf.Lerp(SuddenRushUi.GlowMinAlpha, SuddenRushUi.GlowMaxAlpha, pulse);
        glow.color = color;

        // Farbu budovy pri aktívnom booste riadi BoostHighlight, vtedy do nej nezasahujeme.
        if (view.IsBoostActive)
        {
            tinted = false;
            return;
        }

        building.color = Color.Lerp(Color.white, SuddenRushUi.GlowTintColor, pulse * SuddenRushUi.GlowTintStrength);
        tinted = true;
    }

    private void OnDestroy()
    {
        if (glow != null)
        {
            Destroy(glow.gameObject);
        }

        if (tinted && building != null && (view == null || !view.IsBoostActive))
        {
            building.color = Color.white;
        }
    }
}
