using UnityEngine;

// BRYN-31: Upgrade budovy je znázornený aj zvukovým efektom. Keď hráč vylepší budovu
// (BuildingUpgradePanel.BuildingUpgraded), prehrá sa zvuk upgradu.
// Zvuk rešpektuje prepínač "Zvuky" v Nastaveniach (BRYN-18) cez AudioChannel.
// Skript patrí na objekt GameAudio v scéne. Zvuk sa priraďuje v Inspectore.
public class SoundEffects : MonoBehaviour
{
    [Tooltip("BRYN-31: zvuk pri upgrade budovy (Assets/Audio/Sfx/upgrade_sound).")]
    [SerializeField] private AudioClip upgradeSound;
    [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;

    private AudioSource source;

    private void Awake()
    {
        GameObject child = new GameObject("Sfx");
        child.transform.SetParent(transform, false);

        source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;

        // BRYN-18: stlmí sa, keď hráč vypne zvuky v Nastaveniach.
        child.AddComponent<AudioChannel>().Kind = AudioChannel.Channel.Sound;
    }

    private void OnEnable()
    {
        BuildingUpgradePanel.BuildingUpgraded += OnBuildingUpgraded;
    }

    private void OnDisable()
    {
        BuildingUpgradePanel.BuildingUpgraded -= OnBuildingUpgraded;
    }

    private void OnBuildingUpgraded(BuildingState building)
    {
        if (upgradeSound != null)
        {
            // PlayOneShot: viac upgradov rýchlo za sebou sa neprerušuje.
            source.PlayOneShot(upgradeSound, volume);
        }
    }
}
