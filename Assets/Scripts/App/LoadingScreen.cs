using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full-screen loading overlay. A small tic-tac-toe board plays itself in the corner while the game
/// creates a room, joins a room or loads the next scene. The hierarchy is built in the scene; this
/// script only animates it and shows or hides it.
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    // MARK: Constants

    /// <summary>How long a mark takes to pop in.</summary>
    private const float MarkPopDuration = 0.20f;

    /// <summary>Time between two marks. Long enough to read the move.</summary>
    private const float MoveInterval = 0.9f;

    /// <summary>Time the finished board stays on screen before it is cleared.</summary>
    private const float WinHoldDuration = 0.9f;

    /// <summary>Short empty pause between two games.</summary>
    private const float ClearPause = 0.35f;

    /// <summary>Keeps the overlay up for a moment, so a fast load does not flash.</summary>
    private const float MinimumVisibleSeconds = 0.35f;

    /// <summary>Gives up and hides the overlay if loading takes longer than this.</summary>
    private const float MaxWaitSeconds = 25f;

    /// <summary>Mark size compared to a board cell.</summary>
    private const float MarkSizeFactor = 0.80f;

    // MARK: Instance

    public static LoadingScreen Instance { get; private set; }

    // MARK: Sprites And References

    [Header("Sprites")]
    [SerializeField]
    private Sprite crossSprite;

    [SerializeField]
    private Sprite circleSprite;

    [Header("Scene References")]
    [Tooltip("The mini board. Marks are placed inside it.")]
    [SerializeField]
    private RectTransform boardRect;

    [Tooltip("Width of the mini board in canvas units. Must match the Board transform.")]
    [SerializeField]
    private float boardSize;

    [SerializeField]
    private TMP_Text statusText;

    [SerializeField]
    private CanvasGroup canvasGroup;

    // MARK: State

    private Canvas canvas;
    private readonly List<Image> spawnedMarks = new List<Image>();
    private Coroutine boardAnimation;
    private Coroutine hideAnimation;
    private Coroutine timeoutWatchdog;
    private float shownAtTime;
    private Action timeoutCallback;

    // MARK: Scripted Games

    /// <summary>One pre-written game: the five moves, then the winning three cells.</summary>
    private readonly struct ScriptedGame
    {
        public readonly int[] Moves;
        public readonly int[] WinningCells;

        public ScriptedGame(int[] moves, int[] winningCells)
        {
            Moves = moves;
            WinningCells = winningCells;
        }
    }

    /// <summary>
    /// Five short games. Moves alternate cross, circle, cross, circle, cross, so the cross always
    /// wins on the last move. Cell numbers run left to right, bottom to top.
    /// </summary>
    private static readonly ScriptedGame[] ScriptedGames =
    {
        new ScriptedGame(new[] { 4, 0, 5, 1, 3 }, new[] { 3, 4, 5 }),
        new ScriptedGame(new[] { 0, 4, 3, 5, 6 }, new[] { 0, 3, 6 }),
        new ScriptedGame(new[] { 8, 1, 4, 2, 0 }, new[] { 0, 4, 8 }),
        new ScriptedGame(new[] { 2, 4, 5, 0, 8 }, new[] { 2, 5, 8 }),
        new ScriptedGame(new[] { 6, 4, 7, 2, 8 }, new[] { 6, 7, 8 }),
    };

    // MARK: Lifecycle

    private void Awake()
    {
        // Only one overlay may survive scene loads.
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[LoadingScreen] A duplicate overlay was created and destroyed.");
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        canvas = GetComponent<Canvas>();

        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        if (boardRect == null || statusText == null || crossSprite == null || circleSprite == null)
        {
            Debug.LogWarning(
                "[LoadingScreen] Some inspector references are missing, so the overlay will look wrong."
            );
        }

        SceneManager.sceneLoaded += HandleSceneLoaded;
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance != this)
        {
            return;
        }

        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    // MARK: Public API

    /// <summary>Shows the overlay with a status line, for example "Creating Room...".</summary>
    /// <param name="status">Line shown under the board.</param>
    /// <param name="onTimeout">
    /// Called if no scene loads within <see cref="MaxWaitSeconds"/>, so the caller can release
    /// whatever it disabled when it started the request.
    /// </param>
    public void Show(LocalizedString status, Action onTimeout = null)
    {
        // The camera belongs to the current scene, so it has to be picked up again.
        AssignSceneCamera();

        timeoutCallback = onTimeout;
        gameObject.SetActive(true);

        shownAtTime = Time.unscaledTime;

        if (hideAnimation != null)
        {
            StopCoroutine(hideAnimation);
            hideAnimation = null;
        }

        if (statusText != null)
        {
            LocalizedText.Set(statusText, status);
        }

        // Block clicks on the menu behind the overlay.
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;

        // The background sprite covers the menu while we load.
        if (MenuBackground.Instance != null)
        {
            MenuBackground.Instance.SetInFront();
        }

        if (boardAnimation != null)
        {
            StopCoroutine(boardAnimation);
        }

        boardAnimation = StartCoroutine(PlayBoardAnimation());

        if (timeoutWatchdog != null)
        {
            StopCoroutine(timeoutWatchdog);
        }

        timeoutWatchdog = StartCoroutine(WatchForTimeout());
    }

    /// <summary>Hides the overlay, but not before the minimum visible time has passed.</summary>
    public void Hide()
    {
        // Nothing to hide, or a hide is already on its way.
        if (!gameObject.activeSelf || hideAnimation != null)
        {
            return;
        }

        hideAnimation = StartCoroutine(HideAfterMinimumTime());
    }

    // MARK: Event Handlers

    /// <summary>Any scene load means loading is over: take the new camera and close the overlay.</summary>
    private void HandleSceneLoaded(Scene scene, LoadSceneMode loadMode)
    {
        AssignSceneCamera();
        Hide();
    }

    // MARK: Show And Hide

    /// <summary>A Screen Space - Camera canvas draws nothing without a camera.</summary>
    private void AssignSceneCamera()
    {
        Camera sceneCamera = Camera.main;

        if (sceneCamera != null && canvas != null)
        {
            canvas.worldCamera = sceneCamera;
        }
    }

    private IEnumerator HideAfterMinimumTime()
    {
        float visibleFor = Time.unscaledTime - shownAtTime;

        if (visibleFor < MinimumVisibleSeconds)
        {
            yield return new WaitForSecondsRealtime(MinimumVisibleSeconds - visibleFor);
        }

        if (timeoutWatchdog != null)
        {
            StopCoroutine(timeoutWatchdog);
            timeoutWatchdog = null;
        }

        if (boardAnimation != null)
        {
            StopCoroutine(boardAnimation);
            boardAnimation = null;
        }

        // The menu underneath becomes clickable as soon as the overlay starts to fade.
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        hideAnimation = null;
        timeoutCallback = null;
        gameObject.SetActive(false);
    }

    private IEnumerator WatchForTimeout()
    {
        yield return new WaitForSecondsRealtime(MaxWaitSeconds);

        // A normal hide clears the callback, so take it before hiding.
        Action callback = timeoutCallback;
        timeoutCallback = null;

        Debug.LogWarning("[LoadingScreen] Loading took too long, so the overlay was closed.");
        Hide();
        callback?.Invoke();
    }

    // MARK: Board Animation

    private IEnumerator PlayBoardAnimation()
    {
        // Play a different game each time, so it does not look like a frozen picture.
        while (true)
        {
            yield return PlayScriptedGame(
                ScriptedGames[UnityEngine.Random.Range(0, ScriptedGames.Length)]
            );
        }
    }

    private IEnumerator PlayScriptedGame(ScriptedGame game)
    {
        for (int moveIndex = 0; moveIndex < game.Moves.Length; moveIndex++)
        {
            bool isCross = moveIndex % 2 == 0;
            Image mark = CreateMark(game.Moves[moveIndex], isCross);

            yield return PopIn(mark);
            yield return new WaitForSecondsRealtime(MoveInterval - MarkPopDuration);
        }

        yield return new WaitForSecondsRealtime(WinHoldDuration);

        ClearBoard();
        yield return new WaitForSecondsRealtime(ClearPause);
    }

    /// <summary>Grows a mark from nothing to slightly too big, then settles it at its real size.</summary>
    private IEnumerator PopIn(Image mark)
    {
        RectTransform markRect = mark.rectTransform;
        float elapsed = 0f;

        while (elapsed < MarkPopDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / MarkPopDuration);

            float scale =
                progress < 0.7f
                    ? Mathf.Lerp(0f, 1.15f, progress / 0.7f)
                    : Mathf.Lerp(1.15f, 1f, (progress - 0.7f) / 0.3f);

            markRect.localScale = Vector3.one * scale;

            yield return null;
        }

        markRect.localScale = Vector3.one;
    }

    // MARK: Board Helpers

    private Image CreateMark(int cell, bool isCross)
    {
        GameObject markObject = new GameObject("Mark", typeof(RectTransform), typeof(Image));
        Image mark = markObject.GetComponent<Image>();
        mark.sprite = isCross ? crossSprite : circleSprite;
        mark.color = Color.white;
        mark.raycastTarget = false;

        RectTransform markRect = mark.rectTransform;
        markRect.SetParent(boardRect, false);
        markRect.anchorMin = new Vector2(0.5f, 0.5f);
        markRect.anchorMax = new Vector2(0.5f, 0.5f);
        markRect.pivot = new Vector2(0.5f, 0.5f);
        markRect.sizeDelta = Vector2.one * (boardSize / 3f * MarkSizeFactor);
        markRect.anchoredPosition = CellToLocalPosition(cell);
        markRect.localScale = Vector3.zero;

        spawnedMarks.Add(mark);
        return mark;
    }

    /// <summary>Removes every mark so the next game starts on an empty board.</summary>
    private void ClearBoard()
    {
        foreach (Image mark in spawnedMarks)
        {
            if (mark == null)
            {
                continue;
            }

            mark.enabled = false;
            Destroy(mark.gameObject);
        }

        spawnedMarks.Clear();
    }

    /// <summary>Turns a board cell (0-8) into a position inside the mini board.</summary>
    private Vector2 CellToLocalPosition(int cell)
    {
        float cellSize = boardSize / 3f;
        int x = cell % 3;
        int y = cell / 3;
        return new Vector2((x - 1) * cellSize, (y - 1) * cellSize);
    }
}
