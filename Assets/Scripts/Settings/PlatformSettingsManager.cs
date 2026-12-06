using UnityEngine;

/// <summary>
/// Hides the settings that do not apply on the current platform.
/// On phones the master volume is hidden because the OS owns the hardware volume.
/// </summary>
public class PlatformSettingsManager : MonoBehaviour
{
    // MARK: References

    [SerializeField]
    private GameObject masterVolumeGroup;

    [SerializeField]
    private GameObject displayPage;

    [SerializeField]
    private GameObject displayTab;

    // MARK: Lifecycle

    private void Awake()
    {
        if (!PlatformSupport.CanChangeMasterVolume)
        {
            Hide(masterVolumeGroup, nameof(masterVolumeGroup));
        }

        if (!PlatformSupport.CanChangeDisplaySettings)
        {
            Hide(displayPage, nameof(displayPage));
            Hide(displayTab, nameof(displayTab));
        }
    }

    // MARK: Helpers

    private static void Hide(GameObject target, string fieldName)
    {
        if (target == null)
        {
            Debug.LogWarning($"[PlatformSettingsManager] {fieldName} is not assigned");
            return;
        }

        target.SetActive(false);
    }
}

/// <summary>
/// Tells which settings the current platform allows.
/// </summary>
public static class PlatformSupport
{
    // MARK: Capabilities

    /// <summary>Phones manage volume with their own hardware keys.</summary>
    public static bool CanChangeMasterVolume
    {
        get
        {
#if UNITY_ANDROID || UNITY_IOS
            return false;
#else
            return true;
#endif
        }
    }

    /// <summary>Browsers and phones cannot change the window mode or the resolution.</summary>
    public static bool CanChangeDisplaySettings
    {
        get
        {
#if UNITY_WEBGL || UNITY_ANDROID || UNITY_IOS
            return false;
#else
            return true;
#endif
        }
    }
}
