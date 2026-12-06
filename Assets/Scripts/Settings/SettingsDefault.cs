using UnityEngine;

/// <summary>
/// Default values for the settings that have no saved value yet.
/// </summary>
public static class SettingsDefault
{
    // MARK: Default Values

    public const float MasterVolume = 5f;
    public const float BackgroundMusic = 10f;
    public const float SoundEffect = 10f;

    // MARK: Setup

    /// <summary>
    /// Saves a default value for every volume that the player has no saved value for.
    /// </summary>
    public static void SeedMissingValues()
    {
        SeedVolume(AudioManager.MasterVolumeKey, MasterVolume);
        SeedVolume(AudioManager.BackgroundMusicKey, BackgroundMusic);
        SeedVolume(AudioManager.SoundEffectKey, SoundEffect);
    }

    /// <summary>
    /// Saves the default value when the player has no saved value yet.
    /// </summary>
    private static void SeedVolume(string key, float value)
    {
        if (PlayerPrefs.HasKey(key))
        {
            return;
        }

        PlayerPrefs.SetFloat(key, value);
        PlayerPrefs.Save();
    }

    // MARK: Lookup

    /// <summary>
    /// Returns the default value of one volume.
    /// </summary>
    public static float GetVolume(string key)
    {
        switch (key)
        {
            case AudioManager.MasterVolumeKey:
                return MasterVolume;
            case AudioManager.BackgroundMusicKey:
                return BackgroundMusic;
            case AudioManager.SoundEffectKey:
                return SoundEffect;
            default:
                return 1f;
        }
    }
}
