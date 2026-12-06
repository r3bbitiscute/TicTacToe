using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Owns the audio mixer and the shared music and sound-effect sources. It survives scene loads
/// so the music keeps playing, and it restores the saved volumes on start.
/// </summary>
public class AudioManager : MonoBehaviour
{
    // MARK: Constants

    /// <summary>Mixer parameter and PlayerPrefs key for the master volume.</summary>
    public const string MasterVolumeKey = "MasterVolume";

    /// <summary>Mixer parameter and PlayerPrefs key for the background music.</summary>
    public const string BackgroundMusicKey = "BGM";

    /// <summary>Mixer parameter and PlayerPrefs key for the sound effects.</summary>
    public const string SoundEffectKey = "SFX";

    /// <summary>Highest value the volume sliders can reach.</summary>
    private const float SliderMaxValue = 10f;

    /// <summary>Smallest linear volume used; keeps log10 from returning -infinity.</summary>
    private const float MinimumLinearVolume = 0.0001f;

    // MARK: Instance

    public static AudioManager Instance { get; private set; }

    // MARK: Mixer

    [Header("Mixer")]
    [SerializeField]
    private AudioMixer audioMixer;

    // MARK: BGM

    [Header("Background Music")]
    [SerializeField]
    private AudioSource backgroundMusicSource;

    // MARK: SFX

    [Header("Sound Effects")]
    [SerializeField]
    private AudioSource soundEffectSource;

    [SerializeField]
    private AudioClip selectClip;

    [SerializeField]
    private AudioClip errorClip;

    // MARK: Lifecycle

    private void Awake()
    {
        // Only one manager may survive scene loads, so drop any duplicate.
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("A duplicate AudioManager was created and destroyed.");
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        SettingsDefault.SeedMissingValues();

        if (backgroundMusicSource != null)
        {
            DontDestroyOnLoad(backgroundMusicSource);
        }

        if (soundEffectSource != null)
        {
            DontDestroyOnLoad(soundEffectSource);
        }
    }

    private void Start()
    {
        RestoreSavedVolume(MasterVolumeKey);
        RestoreSavedVolume(BackgroundMusicKey);
        RestoreSavedVolume(SoundEffectKey);
    }

    // MARK: Volume

    /// <summary>Applies a volume saved in PlayerPrefs to the matching mixer parameter.</summary>
    private void RestoreSavedVolume(string volumeKey)
    {
        if (PlayerPrefs.HasKey(volumeKey))
        {
            SetVolume(volumeKey, PlayerPrefs.GetFloat(volumeKey));
        }
    }

    /// <summary>
    /// Sets a mixer parameter from a 0-10 slider value and saves it in PlayerPrefs.
    /// </summary>
    /// <param name="volumeKey">Name of the mixer parameter, which is also the PlayerPrefs key.</param>
    /// <param name="sliderValue">Slider value in the 0-10 range.</param>
    public void SetVolume(string volumeKey, float sliderValue)
    {
        if (audioMixer == null)
        {
            Debug.LogWarning($"Volume '{volumeKey}' not applied: AudioMixer is not assigned.");
            return;
        }

        // Mixer volumes are logarithmic, so the linear 0-1 value is converted to decibels.
        float linearVolume = Mathf.Max(sliderValue / SliderMaxValue, MinimumLinearVolume);
        audioMixer.SetFloat(volumeKey, Mathf.Log10(linearVolume) * 20f);

        PlayerPrefs.SetFloat(volumeKey, sliderValue);
        PlayerPrefs.Save();
    }

    // MARK: SFX Playback

    /// <summary>Plays the shared UI select sound.</summary>
    public void PlaySelectSoundEffect()
    {
        if (selectClip == null || soundEffectSource == null)
        {
            Debug.LogWarning("Select sound skipped: no clip or sound-effect source assigned.");
            return;
        }

        soundEffectSource.PlayOneShot(selectClip);
    }

    /// <summary>Plays the shared UI error sound.</summary>
    public void PlayErrorSoundEffect()
    {
        if (errorClip == null || soundEffectSource == null)
        {
            Debug.LogWarning("Error sound skipped: no clip or sound-effect source assigned.");
            return;
        }

        soundEffectSource.PlayOneShot(errorClip);
    }
}
