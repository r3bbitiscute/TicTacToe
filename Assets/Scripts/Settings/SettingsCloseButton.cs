using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Close button of the settings canvas. It is placed on several buttons, so it asks the
/// <see cref="SettingsCanvasManager"/> singleton to close instead of holding its own canvas reference.
/// </summary>
public class SettingsCloseButton : MonoBehaviour
{
    // MARK: Lifecycle

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(HandleCloseButtonClicked);
    }

    // MARK: Button Handlers

    private void HandleCloseButtonClicked()
    {
        AudioManager.Instance.PlaySelectSoundEffect();
        SettingsCanvasManager.Instance.CloseSettings();
    }
}
