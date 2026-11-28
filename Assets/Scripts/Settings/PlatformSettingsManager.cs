using UnityEngine;

/// <summary>
/// Hides settings that don't apply on the current platform. On phones the master volume
/// control is hidden because the OS owns the hardware volume.
/// </summary>
public class PlatformSettingsManager : MonoBehaviour
{
    // MARK: References

    [SerializeField] private GameObject masterVolumeGroup;

    // MARK: Lifecycle

    private void Awake()
    {
        // The master volume slider is removed on mobile; Unity WebGL and desktop keep it.
#if UNITY_ANDROID || UNITY_IOS
        masterVolumeGroup.SetActive(false);
#endif
    }
}
