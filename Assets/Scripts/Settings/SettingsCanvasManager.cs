using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Settings canvas that survives scene loads. It starts hidden and is opened from the
/// main menu or the pause menu.
/// </summary>
public class SettingsCanvasManager : MonoBehaviour
{
    // MARK: Instance

    public static SettingsCanvasManager Instance { get; private set; }

    // MARK: References

    private Canvas settingsCanvas;

    // MARK: Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[SettingsCanvasManager] A duplicate instance was found; the newest one is kept.");
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        settingsCanvas = GetComponent<Canvas>();
        gameObject.SetActive(false);

        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    // MARK: Event Handlers

    /// <summary>Gives the settings canvas the new scene's main camera after each load.</summary>
    private void HandleSceneLoaded(Scene scene, LoadSceneMode loadMode)
    {
        settingsCanvas.worldCamera = Camera.main;
    }

    // MARK: Visibility

    /// <summary>Shows the settings canvas.</summary>
    public void OpenSettings()
    {
        gameObject.SetActive(true);
    }

    /// <summary>Hides the settings canvas.</summary>
    public void CloseSettings()
    {
        gameObject.SetActive(false);
    }
}
