using TMPro;
using UnityEngine;

/// <summary>
/// Muestra el número de la oleada actual en la esquina superior derecha del HUD.
/// </summary>
public class WaveBannerHUD : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI waveText;
    [SerializeField] private string prefix = "WAVE ";

    private void OnEnable()
    {
        GameEvents.OnWaveStarted += HandleWaveStarted;
    }

    private void OnDisable()
    {
        GameEvents.OnWaveStarted -= HandleWaveStarted;
    }

    private void Start()
    {
        if (waveText == null)
        {
            waveText = GetComponentInChildren<TextMeshProUGUI>(true);
        }

        WaveManager waveManager = FindFirstObjectByType<WaveManager>();
        int initialWave = waveManager != null ? waveManager.currentWaveNumber : 1;
        UpdateWaveText(initialWave);
    }

    private void HandleWaveStarted(int waveNumber)
    {
        UpdateWaveText(waveNumber);
    }

    private void UpdateWaveText(int waveNumber)
    {
        if (waveText != null)
        {
            waveText.text = $"{prefix}{Mathf.Max(1, waveNumber)}";
        }
    }
}
