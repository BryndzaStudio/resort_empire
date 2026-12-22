using UnityEngine;
using UnityEngine.UI;

// BRYN-48: Start Wave button. A click locks the button and raises
// WaveEvents.StartWaveRequested. The handler must stay trivial (BRYN-94:
// wave animation within 100 ms of the click): no SaveGame, Instantiate
// or Resources.Load here.
// BRYN-47: ak je v scéne panel s požiadavkami vlny, klik ho len otvorí a vlna sa spustí
// až po "Prijať" (panel zavolá StartWave). "Neprijať" tlačidlo necháva aktívne.
[RequireComponent(typeof(Button))]
public class StartWaveButton : MonoBehaviour
{
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        button.onClick.AddListener(OnClick);
    }

    private void OnDisable()
    {
        button.onClick.RemoveListener(OnClick);
    }

    // Called by the wave logic to unlock the button again.
    public void SetInteractable(bool value)
    {
        button.interactable = value;
        // Vypnuté tlačidlo by v pravom dolnom rohu zakrývalo časť lode.
        gameObject.SetActive(value);
    }

    private void OnClick()
    {
        if (WaveRequestPanel.Instance != null)
        {
            WaveRequestPanel.Instance.Show(this);
            return;
        }

        StartWave();
    }

    // Skutočný štart vlny (pôvodné správanie tlačidla).
    public void StartWave()
    {
        SetInteractable(false);
        WaveEvents.RaiseStartWaveRequested();
    }
}
