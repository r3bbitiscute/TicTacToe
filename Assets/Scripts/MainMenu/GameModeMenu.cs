using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The "select game mode" canvas shown after Play: it offers creating or joining a room and
/// goes back to the main menu canvas.
/// </summary>
public class GameModeMenu : MonoBehaviour
{
    // MARK: References

    [SerializeField] private GameObject mainMenuCanvas;
    [SerializeField] private Button backButton;

    // MARK: Lifecycle

    private void Awake()
    {
        backButton.onClick.AddListener(HandleBackButtonClicked);
    }

    // MARK: Button Handlers

    private void HandleBackButtonClicked()
    {
        AudioManager.Instance.PlaySelectSoundEffect();
        gameObject.SetActive(false);
        mainMenuCanvas.SetActive(true);
    }
}
