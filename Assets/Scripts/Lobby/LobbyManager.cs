using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// Pre-match lobby. Shows the room code, lets each player pick a mark and a name, and hides itself
/// once both players are ready. The server owns the names, marks and ready flags; the lobby only
/// sends requests and renders the synced state, so every peer shows the same thing.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class LobbyManager : NetworkBehaviour
{
    // MARK: Constants

    private const int RequiredPlayerCount = 2;

    /// <summary>Longest name sent to the server; it has to fit into a <see cref="FixedString64Bytes"/>.</summary>
    private const int MaxPlayerNameLength = 16;

    private const string ReadyAnimationParameter = "ReadyBool";
    private const string SettingsButtonAnimation = "SettingsButtonAnimation";
    private const string PlayerNamePreferenceKey = "PlayerName";
    private const ulong NoClient = ulong.MaxValue;

    // MARK: Instance

    public static LobbyManager Instance { get; private set; }

    // MARK: Lobby References

    [Header("Lobby References")]
    [SerializeField]
    private Button settingsButton;

    [SerializeField]
    private TextMeshProUGUI roomStatusText;

    [SerializeField]
    private TextMeshProUGUI roomCodeText;

    [SerializeField]
    private TextMeshProUGUI playerReadyCountText;

    [SerializeField]
    private TMP_InputField roomCodeInputField;

    [FormerlySerializedAs("waitingForPlayerGameObject")]
    [SerializeField]
    private GameObject waitingForPlayerPanel;

    // MARK: Mark Selection References

    [Header("Mark Selection References")]
    [FormerlySerializedAs("playerTypeSprites")]
    [SerializeField]
    private Sprite[] markSprites;

    [FormerlySerializedAs("player1Indicator")]
    [SerializeField]
    private TextMeshProUGUI player1NameLabel;

    [FormerlySerializedAs("player1Image")]
    [SerializeField]
    private Image player1MarkImage;

    [SerializeField]
    private Button player1LeftSelectionButton;

    [SerializeField]
    private Button player1RightSelectionButton;

    [SerializeField]
    private TMP_InputField player1NameInputField;

    [FormerlySerializedAs("player2Indicator")]
    [SerializeField]
    private TextMeshProUGUI player2NameLabel;

    [FormerlySerializedAs("player2Image")]
    [SerializeField]
    private Image player2MarkImage;

    [SerializeField]
    private Button player2LeftSelectionButton;

    [SerializeField]
    private Button player2RightSelectionButton;

    [SerializeField]
    private TMP_InputField player2NameInputField;

    // MARK: Ready References

    [Header("Ready References")]
    [SerializeField]
    private Button readyButton;

    [FormerlySerializedAs("player1PlayerTypeBackground")]
    [SerializeField]
    private Image player1ReadyBackground;

    [FormerlySerializedAs("player2PlayerTypeBackground")]
    [SerializeField]
    private Image player2ReadyBackground;

    [FormerlySerializedAs("readyBackground")]
    [SerializeField]
    private Sprite readyBackgroundSprite;

    [FormerlySerializedAs("defaultBackground")]
    [SerializeField]
    private Sprite defaultBackgroundSprite;

    // MARK: Player Info Panel References

    // The in-game player panel lives in this scene too, and the lobby is the only script that
    // knows both players' names, so it fills the panel while the lobby is still on screen.
    [Header("Player Information Panel Reference")]
    [FormerlySerializedAs("playerName")]
    [SerializeField]
    private TextMeshProUGUI localPlayerNameText;

    [FormerlySerializedAs("opponentName")]
    [SerializeField]
    private TextMeshProUGUI opponentNameText;

    [FormerlySerializedAs("playerPlayerTypeImage")]
    [SerializeField]
    private Image localPlayerMarkImage;

    [FormerlySerializedAs("opponentPlayerTypeImage")]
    [SerializeField]
    private Image opponentMarkImage;

    // MARK: Localized Strings

    // The table/key pairs are filled in here so the component works in a scene that was saved
    // before these fields existed; the Inspector still shows (and can override) the values.
    private const string GameTable = "Game";

    [Header("Localized Strings")]
    [SerializeField]
    private LocalizedString joinedStatusString = new LocalizedString(
        GameTable,
        "game.all_players_joined"
    );

    [SerializeField]
    private LocalizedString waitingStatusString = new LocalizedString(
        GameTable,
        "game.lobby_waiting"
    );

    [SerializeField]
    private LocalizedString readyCountString = new LocalizedString(GameTable, "game.player_ready");

    [SerializeField]
    private LocalizedString youLabelString = new LocalizedString(GameTable, "game.name_you");

    [SerializeField]
    private LocalizedString player1LabelString = new LocalizedString(GameTable, "game.name_p1");

    [SerializeField]
    private LocalizedString player2LabelString = new LocalizedString(GameTable, "game.name_p2");

    [SerializeField]
    private LocalizedString defaultPlayer1NameString = new LocalizedString(
        GameTable,
        "game.default_player_1"
    );

    [SerializeField]
    private LocalizedString defaultPlayer2NameString = new LocalizedString(
        GameTable,
        "game.default_player_2"
    );

    // MARK: Network State

    private readonly NetworkVariable<bool> areBothPlayersJoined = new NetworkVariable<bool>(false);

    // Names hold only what a player typed. Empty means "no name yet", and every peer renders its own
    // localized default for it — a localized default must never be sent, or the other client sees it.
    private readonly NetworkVariable<FixedString64Bytes> player1Name =
        new NetworkVariable<FixedString64Bytes>(string.Empty);
    private readonly NetworkVariable<FixedString64Bytes> player2Name =
        new NetworkVariable<FixedString64Bytes>(string.Empty);
    private readonly NetworkVariable<bool> player1Ready = new NetworkVariable<bool>(false);
    private readonly NetworkVariable<bool> player2Ready = new NetworkVariable<bool>(false);
    private string defaultPlayer1Name = string.Empty;
    private string defaultPlayer2Name = string.Empty;

    // MARK: Local State

    private Animator readyButtonAnimator;
    private Animator settingsButtonAnimator;
    private GameManager gameManager;

    // The marks each player is currently cycling through locally. They are only sent to the server
    // when that player presses Ready.
    private Mark player1PreviewMark = Mark.Circle;
    private Mark player2PreviewMark = Mark.Cross;

    // MARK: Properties

    /// <summary>True once both players have pressed Ready; the match starts right after.</summary>
    public bool AreAllPlayersReady => player1Ready.Value && player2Ready.Value;

    private bool IsLocalPlayerReady =>
        GameManager.Instance.IsLocalPlayerOne ? player1Ready.Value : player2Ready.Value;

    // MARK: Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning(
                "[LobbyManager] A duplicate instance was found; the newest one is kept."
            );
        }

        Instance = this;

        readyButtonAnimator = readyButton.GetComponent<Animator>();
        settingsButtonAnimator = settingsButton.GetComponent<Animator>();

        readyButton.onClick.AddListener(HandleReadyButtonClicked);
        settingsButton.onClick.AddListener(HandleSettingsButtonClicked);

        player1LeftSelectionButton.onClick.AddListener(() =>
            CyclePreviewMark(isPlayerOne: true, direction: -1)
        );
        player1RightSelectionButton.onClick.AddListener(() =>
            CyclePreviewMark(isPlayerOne: true, direction: 1)
        );
        player2LeftSelectionButton.onClick.AddListener(() =>
            CyclePreviewMark(isPlayerOne: false, direction: -1)
        );
        player2RightSelectionButton.onClick.AddListener(() =>
            CyclePreviewMark(isPlayerOne: false, direction: 1)
        );
    }

    private void Start()
    {
        gameManager = GameManager.Instance;
        gameManager.MarksChanged += HandleMarksChanged;

        // The code is display-only; it can still be selected and copied.
        roomCodeInputField.readOnly = true;

        MenuBackground.Instance.SetInFront();
        LoadSavedPlayerName();
        RefreshMarkPreviews();
        RefreshPlayerRows();
        ApplyJoinedState(areBothPlayersJoined.Value);
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        if (gameManager != null)
        {
            gameManager.MarksChanged -= HandleMarksChanged;
        }
    }

    // MARK: Network Lifecycle

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer)
        {
            NetworkManager.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;

            // A late joiner never sees the connect callback that filled the lobby, so recompute.
            RefreshJoinedState();
        }

        areBothPlayersJoined.OnValueChanged += HandleJoinedChanged;
        player1Ready.OnValueChanged += HandleReadyChanged;
        player2Ready.OnValueChanged += HandleReadyChanged;

        // The synced values may already be set when this peer spawns; render them once directly.
        ApplyJoinedState(areBothPlayersJoined.Value);
        RefreshReadyState();
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientConnectedCallback -= HandleClientConnected;
            NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        areBothPlayersJoined.OnValueChanged -= HandleJoinedChanged;
        player1Ready.OnValueChanged -= HandleReadyChanged;
        player2Ready.OnValueChanged -= HandleReadyChanged;
    }

    // MARK: Localization

    private void OnEnable() =>
        LocalizationSettings.SelectedLocaleChanged += HandleSelectedLocaleChanged;

    private void OnDisable() =>
        LocalizationSettings.SelectedLocaleChanged -= HandleSelectedLocaleChanged;

    /// <summary>Redraws the lobby labels in the new language; the synced state itself is unchanged.</summary>
    private void HandleSelectedLocaleChanged(Locale locale)
    {
        if (gameManager == null)
        {
            return;
        }

        ApplyJoinedState(areBothPlayersJoined.Value);
        RefreshPlayerInfoPanel();
    }

    // MARK: Connection Handling

    private void HandleClientConnected(ulong clientId) => RefreshJoinedState();

    /// <summary>Runs on the server. Forgets the guest's lobby state so a reconnecting client starts clean.</summary>
    private void HandleClientDisconnected(ulong clientId)
    {
        if (!IsServer)
        {
            return;
        }

        if (clientId != NetworkManager.ServerClientId)
        {
            ClearReadyState(isPlayerOne: false);
            player2Name.Value = string.Empty;
        }

        RefreshJoinedState(excludingClientId: clientId);
    }

    /// <summary>Runs on the server. Recomputes whether both players are connected.</summary>
    private void RefreshJoinedState(ulong excludingClientId = NoClient)
    {
        if (!IsServer)
        {
            return;
        }

        int connectedPlayerCount = 0;
        foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
        {
            if (clientId != excludingClientId)
            {
                connectedPlayerCount++;
            }
        }

        areBothPlayersJoined.Value = connectedPlayerCount >= RequiredPlayerCount;
    }

    // MARK: Event Handlers

    private void HandleSettingsButtonClicked()
    {
        PauseMenu.Instance.Open();
        settingsButtonAnimator.Play(SettingsButtonAnimation);
        AudioManager.Instance.PlaySelectSoundEffect();
    }

    private void HandleReadyButtonClicked()
    {
        if (IsLocalPlayerReady)
        {
            readyButtonAnimator.SetBool(ReadyAnimationParameter, false);
            RequestUnreadyRpc();
            return;
        }

        TMP_InputField localNameInput = GameManager.Instance.IsLocalPlayerOne
            ? player1NameInputField
            : player2NameInputField;
        string localName = GetEnteredPlayerName(localNameInput.text);

        // Ask for the move right away; the synced ready flag confirms it a moment later.
        readyButtonAnimator.SetBool(ReadyAnimationParameter, true);
        RememberPlayerName(localName);

        Mark chosenMark = GameManager.Instance.IsLocalPlayerOne
            ? player1PreviewMark
            : player2PreviewMark;
        RequestReadyRpc(localName, chosenMark);
    }

    private void HandleReadyChanged(bool previousReady, bool currentReady) => RefreshReadyState();

    private void HandleJoinedChanged(bool previousJoined, bool currentJoined) =>
        ApplyJoinedState(currentJoined);

    private void HandleMarksChanged() => RefreshPlayerRows();

    // MARK: Joined State

    /// <summary>Switches between "waiting for the guest" and "both players are here".</summary>
    private void ApplyJoinedState(bool bothPlayersJoined)
    {
        LocalizedText.Set(
            roomStatusText,
            bothPlayersJoined ? joinedStatusString : waitingStatusString
        );

        roomCodeText.gameObject.SetActive(!bothPlayersJoined);
        playerReadyCountText.gameObject.SetActive(bothPlayersJoined);
        roomCodeInputField.text = bothPlayersJoined
            ? string.Empty
            : RelayRoomManager.Instance.GetJoinCode();
        waitingForPlayerPanel.SetActive(!bothPlayersJoined);

        RefreshReadyState();
    }

    // MARK: Lobby Refresh

    /// <summary>Updates the ready counter, the tile backgrounds and, when both are ready, closes the lobby.</summary>
    private void RefreshReadyState()
    {
        bool isPlayer1Ready = player1Ready.Value;
        bool isPlayer2Ready = player2Ready.Value;
        int readyCount = (isPlayer1Ready ? 1 : 0) + (isPlayer2Ready ? 1 : 0);

        if (areBothPlayersJoined.Value)
        {
            LocalizedText.Set(
                playerReadyCountText,
                readyCountString,
                readyCount,
                RequiredPlayerCount
            );
        }

        player1ReadyBackground.sprite = isPlayer1Ready
            ? readyBackgroundSprite
            : defaultBackgroundSprite;
        player2ReadyBackground.sprite = isPlayer2Ready
            ? readyBackgroundSprite
            : defaultBackgroundSprite;

        readyButtonAnimator.SetBool(ReadyAnimationParameter, IsLocalPlayerReady);

        RefreshPlayerRows();

        if (isPlayer1Ready && isPlayer2Ready)
        {
            CloseLobby();
        }
    }

    /// <summary>Hides the lobby and drops the menu background behind the board.</summary>
    private void CloseLobby()
    {
        gameObject.SetActive(false);
        MenuBackground.Instance.SetBehind();
    }

    /// <summary>
    /// Refreshes both rows: the local inputs, the names, the ready marks and the info panel.
    /// </summary>
    private void RefreshPlayerRows()
    {
        bool localIsPlayerOne = GameManager.Instance.IsLocalPlayerOne;

        ShowLocalPlayerInputs(localIsPlayerOne);
        ShowPlayerNames(localIsPlayerOne);
        ShowReadyMarks();
        RefreshPlayerInfoPanel();
    }

    /// <summary>Only the local player's row stays editable.</summary>
    private void ShowLocalPlayerInputs(bool localIsPlayerOne)
    {
        bool localPlayerIsReady = IsLocalPlayerReady;

        player1NameInputField.gameObject.SetActive(localIsPlayerOne);
        player1LeftSelectionButton.gameObject.SetActive(localIsPlayerOne);
        player1RightSelectionButton.gameObject.SetActive(localIsPlayerOne);

        player2NameInputField.gameObject.SetActive(!localIsPlayerOne);
        player2LeftSelectionButton.gameObject.SetActive(!localIsPlayerOne);
        player2RightSelectionButton.gameObject.SetActive(!localIsPlayerOne);

        // Once Ready is pressed the server has the final name and mark, so the inputs are locked.
        TMP_InputField localNameInput = localIsPlayerOne
            ? player1NameInputField
            : player2NameInputField;
        localNameInput.interactable = !localPlayerIsReady;

        Button localLeftButton = localIsPlayerOne
            ? player1LeftSelectionButton
            : player2LeftSelectionButton;
        Button localRightButton = localIsPlayerOne
            ? player1RightSelectionButton
            : player2RightSelectionButton;
        localLeftButton.interactable = !localPlayerIsReady;
        localRightButton.interactable = !localPlayerIsReady;
    }

    /// <summary>Labels both rows. The local row is called "You".</summary>
    private void ShowPlayerNames(bool localIsPlayerOne)
    {
        string player1DisplayName = ResolveDisplayName(
            player1Name.Value.ToString(),
            isPlayerOne: true
        );
        string player2DisplayName = ResolveDisplayName(
            player2Name.Value.ToString(),
            isPlayerOne: false
        );

        LocalizedText.Set(
            player1NameLabel,
            localIsPlayerOne ? youLabelString : player1LabelString,
            player1DisplayName
        );

        LocalizedText.Set(
            player2NameLabel,
            localIsPlayerOne ? player2LabelString : youLabelString,
            player2DisplayName
        );
    }

    /// <summary>Shows the mark of every player who is ready.</summary>
    private void ShowReadyMarks()
    {
        if (player1Ready.Value)
        {
            ShowMarkSprite(player1MarkImage, GameManager.Instance.GetMark(isPlayerOne: true));
        }

        if (player2Ready.Value)
        {
            ShowMarkSprite(player2MarkImage, GameManager.Instance.GetMark(isPlayerOne: false));
        }
    }

    /// <summary>Fills the in-game player panel with the local player first and the opponent second.</summary>
    private void RefreshPlayerInfoPanel()
    {
        bool localIsPlayerOne = GameManager.Instance.IsLocalPlayerOne;

        localPlayerNameText.text = ResolveDisplayName(
            localIsPlayerOne ? player1Name.Value.ToString() : player2Name.Value.ToString(),
            isPlayerOne: localIsPlayerOne
        );

        opponentNameText.text = ResolveDisplayName(
            localIsPlayerOne ? player2Name.Value.ToString() : player1Name.Value.ToString(),
            isPlayerOne: !localIsPlayerOne
        );

        ShowMarkSprite(localPlayerMarkImage, GameManager.Instance.GetMark(localIsPlayerOne));
        ShowMarkSprite(opponentMarkImage, GameManager.Instance.GetMark(!localIsPlayerOne));
    }

    /// <summary>
    /// Sprite for a mark, or null while the mark is still unknown. A peer can see a player as
    /// ready before that player's chosen mark arrives, so the result must not be indexed blindly.
    /// </summary>
    private Sprite GetMarkSprite(Mark mark)
    {
        int spriteIndex = (int)mark - 1;

        if (markSprites == null || spriteIndex < 0 || spriteIndex >= markSprites.Length)
        {
            return null;
        }

        return markSprites[spriteIndex];
    }

    private void ShowMarkSprite(Image image, Mark mark)
    {
        Sprite sprite = GetMarkSprite(mark);
        if (sprite != null)
        {
            image.sprite = sprite;
        }
    }

    // MARK: Mark Selection

    /// <summary>
    /// Cycles the mark shown in the local preview. The server only learns about it when Ready is
    /// pressed, so the other player keeps seeing the synced mark until then.
    /// </summary>
    private void CyclePreviewMark(bool isPlayerOne, int direction)
    {
        if (markSprites == null || markSprites.Length == 0 || IsLocalPlayerReady)
        {
            return;
        }

        Mark currentMark = isPlayerOne ? player1PreviewMark : player2PreviewMark;
        int spriteIndex =
            ((int)currentMark - 1 + direction + markSprites.Length) % markSprites.Length;
        Mark nextMark = (Mark)(spriteIndex + 1);

        if (isPlayerOne)
        {
            player1PreviewMark = nextMark;
        }
        else
        {
            player2PreviewMark = nextMark;
        }

        Image previewImage = isPlayerOne ? player1MarkImage : player2MarkImage;
        previewImage.sprite = markSprites[spriteIndex];
    }

    private void RefreshMarkPreviews()
    {
        ShowMarkSprite(player1MarkImage, player1PreviewMark);
        ShowMarkSprite(player2MarkImage, player2PreviewMark);
    }

    /// <summary>When the opponent already owns the previewed mark, preview the free one instead.</summary>
    private void SelectFreeMarkPreview()
    {
        bool localIsPlayerOne = GameManager.Instance.IsLocalPlayerOne;
        Mark opponentMark = GameManager.Instance.GetMark(!localIsPlayerOne);

        if (opponentMark == Mark.None)
        {
            return;
        }

        Mark freeMark = opponentMark == Mark.Cross ? Mark.Circle : Mark.Cross;

        if (localIsPlayerOne)
        {
            player1PreviewMark = freeMark;
        }
        else
        {
            player2PreviewMark = freeMark;
        }

        RefreshMarkPreviews();
    }

    // MARK: Player Name

    /// <summary>
    /// The name the player actually typed, trimmed and clamped. An empty result is a real state,
    /// "no name entered": the default is applied when drawing, never stored or synced.
    /// </summary>
    private static string GetEnteredPlayerName(string rawName)
    {
        string trimmedName = rawName.Trim();

        return trimmedName.Length > MaxPlayerNameLength
            ? trimmedName[..MaxPlayerNameLength]
            : trimmedName;
    }

    private void RefreshDefaultNames()
    {
        LocalizedText.Get(defaultPlayer1NameString, text => defaultPlayer1Name = text);
        LocalizedText.Get(defaultPlayer2NameString, text => defaultPlayer2Name = text);
    }

    /// <summary>
    /// Turns a synced name into something to draw. The wire carries only what a player typed, so an
    /// empty value means "this player kept the default" and is localized here, on the machine doing
    /// the drawing.
    /// </summary>
    private string ResolveDisplayName(string syncedName, bool isPlayerOne)
    {
        if (!string.IsNullOrEmpty(syncedName))
        {
            return syncedName;
        }

        RefreshDefaultNames();
        return isPlayerOne ? defaultPlayer1Name : defaultPlayer2Name;
    }

    private void LoadSavedPlayerName()
    {
        string savedName = PlayerPrefs.GetString(PlayerNamePreferenceKey, string.Empty);

        if (string.IsNullOrEmpty(savedName))
        {
            return;
        }

        // Both fields exist; only the local player's one is visible.
        player1NameInputField.text = savedName;
        player2NameInputField.text = savedName;
    }

    /// <summary>
    /// Remembers a typed name, and forgets it when the box was left empty. The default is generated
    /// per locale ("Player 1" / "玩家 1"), so storing it would pin one translation as player input.
    /// Clearing the box also drops the previous entry, so a deleted name does not come back later.
    /// </summary>
    private static void RememberPlayerName(string enteredName)
    {
        if (enteredName.Length == 0)
        {
            ClearSavedPlayerName();
            return;
        }

        SavePlayerName(enteredName);
    }

    private static void SavePlayerName(string playerName)
    {
        PlayerPrefs.SetString(PlayerNamePreferenceKey, playerName);
        PlayerPrefs.Save();
    }

    private static void ClearSavedPlayerName()
    {
        if (!PlayerPrefs.HasKey(PlayerNamePreferenceKey))
        {
            return;
        }

        PlayerPrefs.DeleteKey(PlayerNamePreferenceKey);
        PlayerPrefs.Save();
    }

    // MARK: Ready Requests

    /// <summary>Runs on the server. Stores the sender's name, mark and ready state.</summary>
    [Rpc(SendTo.Server)]
    private void RequestReadyRpc(
        FixedString64Bytes requestedName,
        Mark requestedMark,
        RpcParams rpcParams = default
    )
    {
        if (requestedMark == Mark.None)
        {
            return;
        }

        ulong senderId = rpcParams.Receive.SenderClientId;
        bool senderIsPlayerOne = senderId == NetworkManager.ServerClientId;

        // Both players cannot take the same mark.
        if (GameManager.Instance.GetMark(!senderIsPlayerOne) == requestedMark)
        {
            NotifyReadyRejectedRpc(RpcTarget.Single(senderId, RpcTargetUse.Temp));
            return;
        }

        if (senderIsPlayerOne)
        {
            player1Name.Value = requestedName;
            player1Ready.Value = true;
        }
        else
        {
            player2Name.Value = requestedName;
            player2Ready.Value = true;
        }

        GameManager.Instance.ServerAssignMark(senderIsPlayerOne, requestedMark);
        NotifyReadyAcceptedRpc(RpcTarget.Single(senderId, RpcTargetUse.Temp));
    }

    /// <summary>Runs on the server. Un-readies the sender and frees their mark.</summary>
    [Rpc(SendTo.Server)]
    private void RequestUnreadyRpc(RpcParams rpcParams = default)
    {
        bool senderIsPlayerOne = rpcParams.Receive.SenderClientId == NetworkManager.ServerClientId;
        ClearReadyState(senderIsPlayerOne);
    }

    /// <summary>Server helper: un-readies a player and releases their mark.</summary>
    private void ClearReadyState(bool isPlayerOne)
    {
        if (isPlayerOne)
        {
            player1Ready.Value = false;
            GameManager.Instance.ServerAssignMark(isPlayerOne: true, Mark.None);
        }
        else
        {
            player2Ready.Value = false;
            GameManager.Instance.ServerAssignMark(isPlayerOne: false, Mark.None);
        }
    }

    /// <summary>Sent only to the rejected client: resets Ready, plays the error sound and previews the free mark.</summary>
    [Rpc(SendTo.SpecifiedInParams)]
    private void NotifyReadyRejectedRpc(RpcParams rpcParams = default)
    {
        readyButtonAnimator.SetBool(ReadyAnimationParameter, false);
        AudioManager.Instance.PlayErrorSoundEffect();
        SelectFreeMarkPreview();
    }

    /// <summary>Sent only to the ready client: confirms the press with the select sound.</summary>
    [Rpc(SendTo.SpecifiedInParams)]
    private void NotifyReadyAcceptedRpc(RpcParams rpcParams = default)
    {
        AudioManager.Instance.PlaySelectSoundEffect();
    }
}
