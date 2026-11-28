using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// In-match HUD: highlights whose turn it is, keeps the score up to date and reports the result of
/// a round. It only listens to <see cref="GameManager"/> events, so the game rules stay UI-free.
/// </summary>
public class HudManager : MonoBehaviour
{
    // MARK: References

    [Header("Game UI References")]
    [SerializeField] private TextMeshProUGUI playerScoreText;
    [SerializeField] private TextMeshProUGUI opponentScoreText;
    [SerializeField] private Button settingsButton;

    [Header("Turn Indicator References")]
    [SerializeField] private GameObject playerInformationBackground;
    [SerializeField] private GameObject opponentInformationBackground;
    [SerializeField] private Sprite defaultUiBackgroundSprite;
    [SerializeField] private Sprite crossUiBackgroundSprite;
    [SerializeField] private Sprite circleUiBackgroundSprite;

    [Header("Player Information Panel Reference")]
    [SerializeField] private TextMeshProUGUI playerTurnIndicator;
    [SerializeField] private TextMeshProUGUI opponentTurnIndicator;

    // MARK: State

    private Animator settingsButtonAnimator;
    private Image playerInformationBackgroundImage;
    private Image opponentInformationBackgroundImage;
    private GameManager gameManager;

    // MARK: Lifecycle

    private void Awake()
    {
        playerInformationBackgroundImage = playerInformationBackground.GetComponent<Image>();
        opponentInformationBackgroundImage = opponentInformationBackground.GetComponent<Image>();
        settingsButtonAnimator = settingsButton.GetComponent<Animator>();

        settingsButton.onClick.AddListener(HandleSettingsButtonClicked);
    }

    private void Start()
    {
        // Subscribe in Start so GameManager.Instance is guaranteed to exist.
        gameManager = GameManager.Instance;

        gameManager.TurnChanged += HandleTurnChanged;
        gameManager.MarksChanged += HandleMarksChanged;
        gameManager.GameWon += HandleGameWon;
        gameManager.GameTie += HandleGameTie;
        gameManager.RematchStarted += HandleRematchStarted;
    }

    private void OnDestroy()
    {
        if (gameManager == null)
        {
            return;
        }

        gameManager.TurnChanged -= HandleTurnChanged;
        gameManager.MarksChanged -= HandleMarksChanged;
        gameManager.GameWon -= HandleGameWon;
        gameManager.GameTie -= HandleGameTie;
        gameManager.RematchStarted -= HandleRematchStarted;
    }

    // MARK: Button Handlers

    private void HandleSettingsButtonClicked()
    {
        PauseMenu.Instance.Open();
        settingsButtonAnimator.Play("SettingsButtonAnimation");
        AudioManager.Instance.PlaySelectSoundEffect();
    }

    // MARK: Turn Indicator

    /// <summary>Highlights the panel of the player whose turn it is and labels both panels.</summary>
    public void UpdateTurnIndicator(Mark turnMark)
    {
        if (turnMark == Mark.None)
        {
            return;
        }

        bool isLocalPlayersTurn = turnMark == gameManager.LocalMark;

        if (isLocalPlayersTurn)
        {
            playerTurnIndicator.text = "Your Turn";
            opponentTurnIndicator.text = "Waiting...";
        }
        else
        {
            playerTurnIndicator.text = "Waiting...";
            opponentTurnIndicator.text = "Thinking...";
        }

        Sprite turnSprite = turnMark == Mark.Cross ? crossUiBackgroundSprite : circleUiBackgroundSprite;
        playerInformationBackgroundImage.sprite = isLocalPlayersTurn ? turnSprite : defaultUiBackgroundSprite;
        opponentInformationBackgroundImage.sprite = isLocalPlayersTurn ? defaultUiBackgroundSprite : turnSprite;
    }

    // MARK: Event Handlers

    private void HandleTurnChanged(Mark turnMark) => UpdateTurnIndicator(turnMark);

    /// <summary>Both marks are known once the players ready up, so the indicator can be filled in.</summary>
    private void HandleMarksChanged()
    {
        bool hasBothMarks = gameManager.GetMark(true) != Mark.None && gameManager.GetMark(false) != Mark.None;
        if (hasBothMarks)
        {
            UpdateTurnIndicator(gameManager.CurrentTurn);
        }
    }

    /// <summary>
    /// Shows the final score with the local player first. The score comes from the event and not
    /// from the score NetworkVariables, because those reach clients after this event.
    /// </summary>
    private void HandleGameWon(GameManager.GameWonEventArgs e)
    {
        bool isLocalPlayerOne = gameManager.IsLocalPlayerOne;

        playerScoreText.text = $"Score: {(isLocalPlayerOne ? e.Player1Score : e.Player2Score)}";
        opponentScoreText.text = $"Score: {(isLocalPlayerOne ? e.Player2Score : e.Player1Score)}";

        bool localPlayerWon = e.WinningMark == gameManager.LocalMark;
        ShowRoundResult(localPlayerWon ? "You Win!" : "You Lose", "Round Over");
    }

    private void HandleGameTie() => ShowRoundResult("Draw", "Draw");

    /// <summary>Brings the settings button back and shows whose turn the new round starts with.</summary>
    private void HandleRematchStarted(Mark firstMoveMark)
    {
        settingsButton.gameObject.SetActive(true);
        UpdateTurnIndicator(firstMoveMark);
    }

    // MARK: Round Result

    /// <summary>Replaces the turn labels for the rest of the round and clears the turn highlight.</summary>
    private void ShowRoundResult(string playerMessage, string opponentMessage)
    {
        playerTurnIndicator.text = playerMessage;
        opponentTurnIndicator.text = opponentMessage;

        playerInformationBackgroundImage.sprite = defaultUiBackgroundSprite;
        opponentInformationBackgroundImage.sprite = defaultUiBackgroundSprite;

        // The settings button would sit on top of the game-over panel.
        settingsButton.gameObject.SetActive(false);
    }
}
