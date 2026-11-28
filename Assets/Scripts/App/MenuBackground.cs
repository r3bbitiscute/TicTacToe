using UnityEngine;

/// <summary>
/// Persistent menu background, carried across scenes so the menu never shows an empty camera.
/// The lobby places it in front of the board; in-game it drops behind the board again.
/// </summary>
public class MenuBackground : MonoBehaviour
{
    // MARK: Instance

    public static MenuBackground Instance { get; private set; }

    // MARK: Constants

    private const int InFrontSortingOrder = 10;
    private const int BehindSortingOrder = -10;

    // MARK: State

    private SpriteRenderer backgroundSpriteRenderer;

    // MARK: Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        backgroundSpriteRenderer = GetComponent<SpriteRenderer>();
        if (backgroundSpriteRenderer == null)
        {
            Debug.LogError("[MenuBackground] The background needs a SpriteRenderer.", this);
        }
    }

    // MARK: Sorting

    /// <summary>Draws the background in front of everything, so the menu and lobby UI read clearly.</summary>
    public void SetInFront()
    {
        if (backgroundSpriteRenderer != null)
        {
            backgroundSpriteRenderer.sortingOrder = InFrontSortingOrder;
        }
    }

    /// <summary>Draws the background behind the board.</summary>
    public void SetBehind()
    {
        if (backgroundSpriteRenderer != null)
        {
            backgroundSpriteRenderer.sortingOrder = BehindSortingOrder;
        }
    }
}
