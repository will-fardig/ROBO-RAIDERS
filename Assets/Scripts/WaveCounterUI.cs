using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Wave HUD: "WAVE 3", "7 LEFT", and a bar that slides down as the wave's enemies die.
// During the break it counts down to the next wave instead.
// Built to sit on a copy of HealthBarPanel (label, value text, filled bar).
public class WaveCounterUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveManager waves;
    [SerializeField] private TMP_Text waveLabel;      // the old HealthLabel
    [SerializeField] private TMP_Text valueText;      // the old HealthValueText
    [SerializeField] private Image barFill;           // the old HealthBarFill (Image Type = Filled)

    [Header("Look")]
    [Tooltip("How fast the bar slides to its new value (fraction of the bar per second).")]
    [SerializeField] private float barSlideSpeed = 1.5f;
    [Tooltip("Bar color during the break between waves.")]
    [SerializeField] private Color breakColor = new Color(0.55f, 0.6f, 0.68f, 1f);

    private Color waveColor;
    private WaveManager.State previousState = (WaveManager.State)(-1);
    private float breakLength = 1f;

    private void Start()
    {
        if (waves == null) waves = FindAnyObjectByType<WaveManager>();
        if (barFill != null)
        {
            waveColor = barFill.color;
            barFill.fillAmount = 0f;
        }
    }

    private void Update()
    {
        if (waves == null) return;

        WaveManager.State state = waves.CurrentState;
        if (state != previousState)
        {
            // remember how long this break is, so the bar can count it down
            if (state == WaveManager.State.Intermission)
                breakLength = Mathf.Max(0.01f, waves.IntermissionTimeLeft);
            if (barFill != null)
                barFill.color = state == WaveManager.State.Intermission ? breakColor : waveColor;
            previousState = state;
        }

        float target = 0f;
        switch (state)
        {
            case WaveManager.State.Spawning:
            case WaveManager.State.Clearing:
            {
                // The wave's size is fixed when it starts (WaveConfig). The AI only picks
                // where, when and what spawns, so "left" is exact: not yet spawned + alive.
                int total = waves.CurrentParams != null ? Mathf.Max(1, waves.CurrentParams.enemyCount) : 1;
                int left = waves.EnemiesRemaining;
                SetText($"WAVE {waves.CurrentWave}", $"{left} LEFT");
                target = Mathf.Clamp01((float)left / total);
                break;
            }
            case WaveManager.State.Intermission:
            {
                float t = waves.IntermissionTimeLeft;
                SetText($"WAVE {waves.CurrentWave + 1}", $"IN {Mathf.CeilToInt(t)}");
                target = Mathf.Clamp01(t / breakLength);
                break;
            }
            default:
                SetText("WAVE -", "");
                break;
        }

        if (barFill != null)
            barFill.fillAmount = Mathf.MoveTowards(barFill.fillAmount, target, barSlideSpeed * Time.deltaTime);
    }

    private void SetText(string label, string value)
    {
        // only touch TextMeshPro when the text actually changes
        if (waveLabel != null && waveLabel.text != label) waveLabel.text = label;
        if (valueText != null && valueText.text != value) valueText.text = value;
    }
}
