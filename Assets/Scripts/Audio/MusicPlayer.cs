using UnityEngine;

// BRYN-17: V pozadí hrá jemná relaxačná hudba (mimo vlny: pred prvou vlnou a medzi vlnami).
// BRYN-53: Počas vlny je hudobný podmaz živší. Pri štarte vlny sa hudba plynulo prelnie na rýchlejšiu
//          skladbu, po skončení vlny späť na pokojnú.
// Obe skladby hrajú stále v slučke a menia sa len ich hlasitosti, takže pokojná hudba po vlne
// pokračuje tam, kde prestala. Živšia hudba začne pri každej vlne od začiatku.
// Hudba rešpektuje prepínač "Hudba" v Nastaveniach (BRYN-18) cez AudioChannel.
// Skript patrí na objekt GameAudio v scéne. Skladby sa priraďujú v Inspectore.
public class MusicPlayer : MonoBehaviour
{
    [Header("Skladby")]
    [Tooltip("BRYN-17: pokojná hudba mimo vlny (Assets/Audio/Music/music_relax).")]
    [SerializeField] private AudioClip relaxMusic;
    [Tooltip("BRYN-53: živšia hudba počas vlny (Assets/Audio/Music/music_wave).")]
    [SerializeField] private AudioClip waveMusic;

    [Header("Nastavenia")]
    [Range(0f, 1f)] [SerializeField] private float volume = 0.5f;
    [Tooltip("Ako dlho (s) trvá prelnutie medzi pokojnou a živšou hudbou.")]
    [Min(0f)] [SerializeField] private float crossfadeSeconds = 2f;

    private AudioSource relaxSource;
    private AudioSource waveSource;

    private void Awake()
    {
        relaxSource = CreateSource("RelaxMusic", relaxMusic);
        waveSource = CreateSource("WaveMusic", waveMusic);

        relaxSource.volume = volume;
        waveSource.volume = 0f;

        if (relaxSource.clip != null) relaxSource.Play();
        if (waveSource.clip != null) waveSource.Play();
    }

    private void Update()
    {
        // Vlna beží od kliknutia na Start Wave po jej skončenie (WaveManager, BRYN-52).
        WaveManager wave = WaveManager.Instance;
        bool waveRunning = wave != null && wave.IsWaveRunning;

        // Živšia skladba začne pri štarte vlny od začiatku (keď bola úplne stíšená).
        if (waveRunning && waveSource.volume <= 0f && waveSource.clip != null)
        {
            waveSource.time = 0f;
        }

        // unscaledDeltaTime: prelnutie funguje aj keby sa hra spomalila alebo pozastavila (Time.timeScale).
        float step = crossfadeSeconds > 0f ? volume / crossfadeSeconds * Time.unscaledDeltaTime : volume;
        relaxSource.volume = Mathf.MoveTowards(relaxSource.volume, waveRunning ? 0f : volume, step);
        waveSource.volume = Mathf.MoveTowards(waveSource.volume, waveRunning ? volume : 0f, step);
    }

    // Každá skladba má vlastný objekt, lebo AudioChannel ovláda AudioSource na svojom objekte.
    private AudioSource CreateSource(string objectName, AudioClip clip)
    {
        GameObject child = new GameObject(objectName);
        child.transform.SetParent(transform, false);

        AudioSource source = child.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D zvuk, rovnako hlasný všade

        // BRYN-18: stlmí sa, keď hráč vypne hudbu v Nastaveniach.
        child.AddComponent<AudioChannel>().Kind = AudioChannel.Channel.Music;
        return source;
    }
}
