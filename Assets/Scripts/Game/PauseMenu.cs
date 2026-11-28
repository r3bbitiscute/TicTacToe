using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pause menu with resume, settings and quit. It starts hidden and is opened from the
/// in-game and lobby settings buttons.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    // MARK: Instance

    public static PauseMenu Instance { get; private set; }

    // MARK: References

    [Header("Pause Menu Reference")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;

    // MARK: State

    /// <summary>Whether the menu is on screen. The board ignores clicks while it is open.</summary>
    public bool IsOpen => gameObject.activeSelf;

    // MARK: Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[PauseMenu] A duplicate instance was found; the newest one is kept.");
        }

        Instance = this;
        gameObject.SetActive(false);

        resumeButton.onClick.AddListener(HandleResumeButtonClicked);
        settingsButton.onClick.AddListener(HandleSettingsButtonClicked);
        quitButton.onClick.AddListener(HandleQuitButtonClicked);
    }

    // MARK: Button Handlers

    private void HandleResumeButtonClicked()
    {
        AudioManager.Instance.PlaySelectSoundEffect();
        Close();
    }

    private void HandleSettingsButtonClicked()
    {
        AudioManager.Instance.PlaySelectSoundEffect();
        SettingsCanvasManager.Instance.OpenSettings();
    }

    private void HandleQuitButtonClicked()
    {
        AudioManager.Instance.PlaySelectSoundEffect();

        // The session is about to be torn down on purpose, so the main menu should say so
        // instead of reporting the connection loss that the shutdown itself triggers.
        SessionEndInfo.Set(SessionEndReason.YouLeft);
        RelayRoomManager.Instance.ReturnToMainMenu();
    }

    // MARK: Visibility

    public void Open() => gameObject.SetActive(true);

    public void Close() => gameObject.SetActive(false);
}
