using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// One clickable cell of the board. It previews the local player's mark while the pointer is over
/// an empty cell and asks the server to place that mark when the cell is clicked.
/// </summary>
public class BoardCell : MonoBehaviour
{
    // MARK: Coordinates

    [Header("Cell Coordinates")]
    [FormerlySerializedAs("gridX")]
    [SerializeField] private int column;

    [FormerlySerializedAs("gridY")]
    [SerializeField] private int row;

    // MARK: Sprites

    [Header("Cell Sprites")]
    [FormerlySerializedAs("defaultSprite")]
    [SerializeField] private Sprite emptySprite;

    [SerializeField] private Sprite crossHoverSprite;
    [SerializeField] private Sprite circleHoverSprite;

    // MARK: State

    private SpriteRenderer spriteRenderer;
    private Collider2D cellCollider;
    private Camera boardCamera;
    private GameManager gameManager;
    private Sprite shownSprite;

    // MARK: Lifecycle

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        cellCollider = GetComponent<Collider2D>();
    }

    private void Start()
    {
        gameManager = GameManager.Instance;
        boardCamera = Camera.main;
        ShowSprite(emptySprite);
    }

    // MARK: Input

    private void Update()
    {
        // The project uses the Input System only, so the legacy OnMouse* callbacks never fire;
        // the pointer is polled instead.
        Pointer pointer = Pointer.current;
        bool isHovered = pointer != null && CanPlaceMark() && IsPointerOverCell(pointer);

        ShowSprite(isHovered ? GetHoverSprite(gameManager.LocalMark) : emptySprite);

        if (isHovered && pointer.press.wasPressedThisFrame)
        {
            gameManager.RequestPlaceMarkRpc(column, row);
        }
    }

    /// <summary>
    /// A cell accepts input only while the match runs, the round is in progress, the pause menu is
    /// closed and the cell is an empty one that belongs to this player's turn.
    /// </summary>
    private bool CanPlaceMark()
    {
        if (gameManager == null || !gameManager.IsSpawned)
        {
            return false;
        }

        if (LobbyManager.Instance == null || !LobbyManager.Instance.AreAllPlayersReady)
        {
            return false;
        }

        if (PauseMenu.Instance != null && PauseMenu.Instance.IsOpen)
        {
            return false;
        }

        // A click that lands on a UI button (pause, settings) must not also place a mark.
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return false;
        }

        Mark localMark = gameManager.LocalMark;
        return localMark != Mark.None
            && gameManager.CurrentTurn == localMark
            && gameManager.IsCellEmpty(column, row);
    }

    /// <summary>Screen-space pointer test against this cell's collider.</summary>
    private bool IsPointerOverCell(Pointer pointer)
    {
        if (boardCamera == null || cellCollider == null)
        {
            return false;
        }

        Vector2 screenPosition = pointer.position.ReadValue();

        // The board lies on the z = 0 plane, so the camera distance is its own z offset.
        float cameraDistance = Mathf.Abs(boardCamera.transform.position.z);
        Vector3 worldPosition = boardCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, cameraDistance));

        return cellCollider.OverlapPoint(worldPosition);
    }

    // MARK: Presentation

    private Sprite GetHoverSprite(Mark mark) => mark switch
    {
        Mark.Cross => crossHoverSprite,
        Mark.Circle => circleHoverSprite,
        _ => emptySprite,
    };

    private void ShowSprite(Sprite sprite)
    {
        if (shownSprite == sprite)
        {
            return;
        }

        shownSprite = sprite;
        spriteRenderer.sprite = sprite;
    }
}
