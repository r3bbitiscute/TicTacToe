using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Entry point of the boot scene. Once its own objects are awake (services and the persistent
/// background), it hands control to the main menu.
/// </summary>
public class GameBootstrap : MonoBehaviour
{
    // MARK: Constants

    private const string MainMenuSceneName = "MainMenu";

    // MARK: Lifecycle

    private void Start()
    {
        SceneManager.LoadScene(MainMenuSceneName);
    }
}
