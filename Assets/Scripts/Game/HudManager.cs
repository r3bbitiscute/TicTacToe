using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// In-match HUD: highlights whose turn it is, keeps the score up to date and reports the result of
/// a round. It only listens to <see cref="GameManager"/> events, so the game rules stay UI-free.
/// Every label is read from the "Game" string table, and the last state is cached so a language
/// change can redraw the HUD without waiting for the next game event.
/// </summary>
public class HudManager : MonoBehaviour
{
    // MARK: Constants

    private const string GameTable = "Game";

    // MARK: References

    [Header("Game UI References")]
    [SerializeField]
    private TextMeshProUGUI playerScoreText;

    [SerializeField]
    private TextMeshProUGUI opponentScoreText;

    [SerializeField]
    private Button settingsButton;

    [Header("Turn Indicator References")]
    [SerializeField]
    private GameObject playerInformationBackground;

    [SerializeField]
    private GameObject opponentInformationBackground;

    [SerializeField]
    private Sprite defaultUiBackgroundSprite;

    [SerializeField]
    private Sprite crossUiBackgroundSprite;

    [SerializeField]
    private Sprite circleUiBackgroundSprite;

    [Header("Player Information Panel Reference")]
    [SerializeField]
    private TextMeshProUGUI playerTurnIndicator;

    [SerializeField]
    private TextMeshProUGUI opponentTurnIndicator;

    // The table/key pairs are filled in here so the component works in a scene that was saved
    // before these fields existed; the Inspector still shows (and can override) the values.
    [Header("Localized Strings")]
    [SerializeField]
    private LocalizedString scoreString = new LocalizedString(GameTable, "game.score");

    [SerializeField]
    private LocalizedString yourTurnString = new LocalizedString(GameTable, "game.your_turn");

    [SerializeField]
    private LocalizedString waitingString = new LocalizedString(GameTable, "game.waiting");

    [SerializeField]
    private LocalizedString thinkingString = new LocalizedString(GameTable, "game.thinking");

    [SerializeField]
    private LocalizedString youWinString = new LocalizedString(GameTable, "game.you_win");

    [SerializeField]
    private LocalizedString youLoseString = new LocalizedString(GameTable, "game.you_lose");

    [SerializeField]
    private LocalizedString drawString = new LocalizedString(GameTable, "game.draw");

    [SerializeField]
    private LocalizedString roundOverString = new LocalizedString(GameTable, "game.round_over");

    // MARK: State

    private Animator settingsButtonAnimator;
    private Image playerInformationBackgroundImage;
    private Image opponentInformationBackgroundImage;
    private GameManager gameManager;

    // Cached so the HUD can be redrawn in another language without a new game event.
    private Mark displayedTurnMark = Mark.None;
    private RoundResult displayedResult = RoundResult.None;
    private int localScore;
    private int opponentScore;

    /// <summary>What the two turn labels currently describe: the running turn or a finished round.</summary>
    private enum RoundResult
    {
        None,
        LocalPlayerWon,
        LocalPlayerLost,
        Draw,
    }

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

        RefreshAllText();
    }

    private void OnEnable() =>
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;

    private void OnDisable() =>
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

    private void HandleSelectedLocaleChanged(Locale locale) => RefreshAllText();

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

        displayedTurnMark = turnMark;
        displayedResult = RoundResult.None;
        RefreshTurnText();

        bool isLocalPlayersTurn = turnMark == gameManager.LocalMark;
        Sprite turnSprite =
            turnMark == Mark.Cross ? crossUiBackgroundSprite : circleUiBackgroundSprite;
        playerInformationBackgroundImage.sprite = isLocalPlayersTurn
            ? turnSprite
            : defaultUiBackgroundSprite;
        opponentInformationBackgroundImage.sprite = isLocalPlayersTurn
            ? defaultUiBackgroundSprite
            : turnSprite;
    }

    // MARK: Event Handlers

    private void HandleTurnChanged(Mark turnMark) => UpdateTurnIndicator(turnMark);

    /// <summary>Both marks are known once the players ready up, so the indicator can be filled in.</summary>
    private void HandleMarksChanged()
    {
        bool hasBothMarks =
            gameManager.GetMark(true) != Mark.None && gameManager.GetMark(false) != Mark.None;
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

        localScore = isLocalPlayerOne ? e.Player1Score : e.Player2Score;
        opponentScore = isLocalPlayerOne ? e.Player2Score : e.Player1Score;
        RefreshScoreText();

        bool localPlayerWon = e.WinningMark == gameManager.LocalMark;
        ShowRoundResult(localPlayerWon ? RoundResult.LocalPlayerWon : RoundResult.LocalPlayerLost);
    }

    private void HandleGameTie() => ShowRoundResult(RoundResult.Draw);

    /// <summary>Brings the settings button back and shows whose turn the new round starts with.</summary>
    private void HandleRematchStarted(Mark firstMoveMark)
    {
        displayedResult = RoundResult.None;
        settingsButton.gameObject.SetActive(true);
        UpdateTurnIndicator(firstMoveMark);
    }

    // MARK: Round Result

    /// <summary>Replaces the turn labels for the rest of the round and clears the turn highlight.</summary>
    private void ShowRoundResult(RoundResult result)
    {
        displayedResult = result;
        RefreshRoundResultText();

        playerInformationBackgroundImage.sprite = defaultUiBackgroundSprite;
        opponentInformationBackgroundImage.sprite = defaultUiBackgroundSprite;

        // The settings button would sit on top of the game-over panel.
        settingsButton.gameObject.SetActive(false);
    }

    // MARK: Text Refresh

    /// <summary>Redraws every label this script owns; also runs when the locale changes.</summary>
    private void RefreshAllText()
    {
        if (gameManager == null || playerTurnIndicator == null)
        {
            return;
        }

        RefreshScoreText();

        if (displayedResult != RoundResult.None)
        {
            RefreshRoundResultText();
        }
        else if (displayedTurnMark != Mark.None)
        {
            RefreshTurnText();
        }
    }

    private void RefreshScoreText()
    {
        LocalizedText.Set(playerScoreText, scoreString, localScore);
        LocalizedText.Set(opponentScoreText, scoreString, opponentScore);
    }

    private void RefreshTurnText()
    {
        bool isLocalPlayersTurn = displayedTurnMark == gameManager.LocalMark;

        LocalizedText.Set(playerTurnIndicator, isLocalPlayersTurn ? yourTurnString : waitingString);
        LocalizedText.Set(
            opponentTurnIndicator,
            isLocalPlayersTurn ? waitingString : thinkingString
        );
    }

    private void RefreshRoundResultText()
    {
        LocalizedString localPlayerMessage = displayedResult switch
        {
            RoundResult.LocalPlayerWon => youWinString,
            RoundResult.LocalPlayerLost => youLoseString,
            _ => drawString,
        };

        LocalizedString opponentMessage =
            displayedResult == RoundResult.Draw ? drawString : roundOverString;

        LocalizedText.Set(playerTurnIndicator, localPlayerMessage);
        LocalizedText.Set(opponentTurnIndicator, opponentMessage);
    }
}
