using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the audio sliders in sync with the saved volume values and fills their
/// segmented fill sprites as the user drags them.
/// </summary>
public class AudioSliderVisual : MonoBehaviour
{
    // MARK: Sliders

    [Header("Sliders")]
    [SerializeField]
    private Slider masterVolumeSlider;

    [SerializeField]
    private Slider backgroundMusicSlider;

    [SerializeField]
    private Slider soundEffectSlider;

    // MARK: Fill Sprites

    [Header("Slider Fill Sprites")]
    [SerializeField]
    private GameObject[] masterVolumeFillSprites;

    [SerializeField]
    private GameObject[] backgroundMusicFillSprites;

    [SerializeField]
    private GameObject[] soundEffectFillSprites;

    // MARK: Lifecycle

    private void Start()
    {
        InitializeSlider(masterVolumeSlider, masterVolumeFillSprites, AudioManager.MasterVolumeKey);
        InitializeSlider(
            backgroundMusicSlider,
            backgroundMusicFillSprites,
            AudioManager.BackgroundMusicKey
        );
        InitializeSlider(soundEffectSlider, soundEffectFillSprites, AudioManager.SoundEffectKey);
    }

    // MARK: Setup

    /// <summary>Restores the saved slider value, updates the fill and listens for changes.</summary>
    private void InitializeSlider(Slider slider, GameObject[] fillSprites, string volumePrefKey)
    {
        if (slider == null)
        {
            Debug.LogWarning("An audio slider reference is missing.");
            return;
        }

        float sliderValue = PlayerPrefs.GetFloat(
            volumePrefKey,
            SettingsDefault.GetVolume(volumePrefKey)
        );

        slider.SetValueWithoutNotify(sliderValue);
        RefreshFillSprites(sliderValue, fillSprites);

        slider.onValueChanged.AddListener(value =>
            HandleVolumeChanged(value, fillSprites, volumePrefKey)
        );
    }

    // MARK: Volume

    private void HandleVolumeChanged(
        float sliderValue,
        GameObject[] fillSprites,
        string volumePrefKey
    )
    {
        RefreshFillSprites(sliderValue, fillSprites);
        AudioManager.Instance.SetVolume(volumePrefKey, sliderValue);
    }

    // MARK: Fill

    /// <summary>Activates the fill segments below the slider value.</summary>
    private void RefreshFillSprites(float sliderValue, GameObject[] fillSprites)
    {
        if (fillSprites == null)
        {
            Debug.LogWarning("An audio slider has no fill sprites assigned.");
            return;
        }

        for (int i = 0; i < fillSprites.Length; i++)
        {
            fillSprites[i].SetActive(i < sliderValue);
        }
    }
}
