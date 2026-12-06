using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

/// <summary>
/// Panel shown after a round. Both players press Rematch; when both are ready the server resets
/// the board and the panel closes. The panel shows and hides itself from game events, so no other
/// script has to keep track of its visibility.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class GameOverPanel : NetworkBehaviour
{
    // MARK: Constants

    private const int RequiredPlayerCount = 2;
    private const string ReadyAnimationParameter = "ReadyBool";
    private const string GameTable = "Game";

    // MARK: References

    [SerializeField]
    private Button rematchButton;

    [SerializeField]
    private TextMeshProUGUI rematchButtonText;

    [SerializeField]
    private Button settingsButton;

    // The table/key pair is filled in here so the component works in a scene that was saved
    // before this field existed; the Inspector still shows (and can override) the value.
    [Header("Localized Strings")]
    [SerializeField]
    private LocalizedString rematchString = new LocalizedString(GameTable, "game.rematch");

    // MARK: Network State

    private readonly NetworkVariable<bool> player1RematchReady = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<bool> player2RematchReady = new NetworkVariable<bool>(false);

    // MARK: Local State

    private Animator rematchButtonAnimator;
    private GameManager gameManager;

    // MARK: Properties

    /// <summary>True once both players have pressed Rematch.</summary>
    private bool AreAllPlayersReady => player1RematchReady.Value && player2RematchReady.Value;

    private bool IsLocalPlayerReady =>
        gameManager.IsLocalPlayerOne ? player1RematchReady.Value : player2RematchReady.Value;

    // MARK: Lifecycle

    private void Awake()
    {
        rematchButtonAnimator = rematchButton.GetComponent<Animator>();
        rematchButton.onClick.AddListener(HandleRematchButtonClicked);
        settingsButton.onClick.AddListener(HandleSettingsButtonClicked);
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            Debug.LogError(
                "[GameOverPanel] GameManager.Instance was null; the round result panel will not appear."
            );
            return;
        }

        gameManager.GameWon += HandleGameWon;
        gameManager.GameTie += HandleGameTie;
        gameManager.RematchStarted += HandleRematchStarted;

        player1RematchReady.OnValueChanged += HandleRematchReadyChanged;
        player2RematchReady.OnValueChanged += HandleRematchReadyChanged;

        gameObject.SetActive(false);
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (gameManager != null)
        {
            gameManager.GameWon -= HandleGameWon;
            gameManager.GameTie -= HandleGameTie;
            gameManager.RematchStarted -= HandleRematchStarted;
        }

        player1RematchReady.OnValueChanged -= HandleRematchReadyChanged;
        player2RematchReady.OnValueChanged -= HandleRematchReadyChanged;
    }

    // MARK: Button Handlers

    private void HandleRematchButtonClicked()
    {
        ToggleLocalPlayerReady();
        AudioManager.Instance.PlaySelectSoundEffect();
    }

    private void HandleSettingsButtonClicked()
    {
        PauseMenu.Instance.Open();
        AudioManager.Instance.PlaySelectSoundEffect();
    }

    // MARK: Event Handlers

    private void HandleGameWon(GameManager.GameWonEventArgs e) => Show();

    private void HandleGameTie() => Show();

    private void HandleRematchStarted(Mark firstMoveMark) => Hide();

    /// <summary>Updates the rematch counter and starts the next round once both players are ready.</summary>
    private void HandleRematchReadyChanged(bool previousReady, bool currentReady)
    {
        RefreshRematchCounter();

        if (!AreAllPlayersReady)
        {
            return;
        }

        Hide();

        // Only the server may reset the board and the ready flags. Resetting the flags runs this
        // handler again on every peer, which simply refreshes the counter.
        if (IsServer)
        {
            gameManager.StartRematch();
            player1RematchReady.Value = false;
            player2RematchReady.Value = false;
        }
    }

    // MARK: Rematch

    /// <summary>Asks the server to flip this player's rematch flag.</summary>
    private void ToggleLocalPlayerReady()
    {
        RequestToggleRematchReadyRpc(IsLocalPlayerReady);
    }

    /// <summary>Runs on the server. Sets the sender's rematch flag to the opposite of <paramref name="wasReady"/>.</summary>
    [Rpc(SendTo.Server)]
    private void RequestToggleRematchReadyRpc(bool wasReady, RpcParams rpcParams = default)
    {
        bool senderIsPlayerOne = rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId;

        if (senderIsPlayerOne)
        {
            player1RematchReady.Value = !wasReady;
        }
        else
        {
            player2RematchReady.Value = !wasReady;
        }
    }

    // MARK: Visibility

    private void Show()
    {
        RefreshRematchCounter();
        gameObject.SetActive(true);
    }

    private void Hide() => gameObject.SetActive(false);

    /// <summary>Shows how many of the two players already want a rematch, and whether this one does.</summary>
    private void RefreshRematchCounter()
    {
        int readyCount = (player1RematchReady.Value ? 1 : 0) + (player2RematchReady.Value ? 1 : 0);
        LocalizedText.Set(rematchButtonText, rematchString, readyCount, RequiredPlayerCount);
        rematchButtonAnimator.SetBool(ReadyAnimationParameter, IsLocalPlayerReady);
    }

    // MARK: Localization

    private void OnEnable() =>
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;

    private void OnDisable() =>
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

    /// <summary>Redraws the rematch counter in the new language while the panel is open.</summary>
    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (rematchButtonText != null)
        {
            RefreshRematchCounter();
        }
    }
}
