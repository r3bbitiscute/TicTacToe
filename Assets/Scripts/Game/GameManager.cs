using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Owns the multiplayer match: which mark each player uses, whose turn it is, the score and the
/// board rules. The server validates every move; clients only ask for one and follow the events.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class GameManager : NetworkBehaviour
{
    // MARK: Instance

    public static GameManager Instance { get; private set; }

    // MARK: Types

    /// <summary>A mark was placed on the board and is about to be drawn.</summary>
    public sealed class MarkPlacedEventArgs
    {
        public Vector2Int Cell { get; set; }
        public Mark PlacedMark { get; set; }
    }

    /// <summary>A player completed a line.</summary>
    public sealed class GameWonEventArgs
    {
        public WinningLine WinningLine { get; set; }
        public Mark WinningMark { get; set; }

        /// <summary>
        /// Score after this win. It travels with the event because the score NetworkVariables are
        /// sent at the end of the tick and would still show the old score when the event arrives.
        /// </summary>
        public int Player1Score { get; set; }

        /// <inheritdoc cref="Player1Score"/>
        public int Player2Score { get; set; }
    }

    // MARK: Events

    /// <summary>Raised on the server when a move is accepted; the board visuals spawn from it.</summary>
    public event Action<MarkPlacedEventArgs> MarkPlaced;

    /// <summary>Raised on every peer when a player completes a line.</summary>
    public event Action<GameWonEventArgs> GameWon;

    /// <summary>Raised on every peer when the board fills up without a winner.</summary>
    public event Action GameTie;

    /// <summary>
    /// Raised on every peer when a rematch starts and the board is empty again. It carries the mark
    /// that opens the round, because the turn NetworkVariable may still hold the old value when the
    /// event arrives.
    /// </summary>
    public event Action<Mark> RematchStarted;

    /// <summary>Raised when the side to move changes. Not raised for "no turn", which ends a round.</summary>
    public event Action<Mark> TurnChanged;

    /// <summary>Raised when either player's mark is assigned, including the first sync.</summary>
    public event Action MarksChanged;

    // MARK: Network State

    // Player 1 is the host, player 2 is the joining client. The lobby picks which mark each gets.
    [SerializeField, FormerlySerializedAs("player1PlayerType")]
    private NetworkVariable<Mark> player1Mark = new NetworkVariable<Mark>();

    [SerializeField, FormerlySerializedAs("player2PlayerType")]
    private NetworkVariable<Mark> player2Mark = new NetworkVariable<Mark>();

    private readonly NetworkVariable<Mark> currentTurn = new NetworkVariable<Mark>(Mark.Cross);
    private readonly NetworkVariable<int> player1Score = new NetworkVariable<int>(0);
    private readonly NetworkVariable<int> player2Score = new NetworkVariable<int>(0);

    // MARK: Local State

    private readonly Board board = new Board();
    private bool hasMatchStarted;
    private bool shouldLeaveAfterOpponentLeft;

    // MARK: Properties

    /// <summary>True on the host, which always plays as player 1.</summary>
    public bool IsLocalPlayerOne => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

    /// <summary>Mark this client plays; <see cref="Mark.None"/> until the lobby assigns one.</summary>
    public Mark LocalMark => GetMark(IsLocalPlayerOne);

    /// <summary>Mark allowed to move now, or <see cref="Mark.None"/> while a round is finished.</summary>
    public Mark CurrentTurn => currentTurn.Value;

    // MARK: Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[GameManager] A duplicate instance was found; the newest one is kept.");
        }

        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        player1Mark.OnValueChanged += HandleMarkChanged;
        player2Mark.OnValueChanged += HandleMarkChanged;
        currentTurn.OnValueChanged += HandleTurnChanged;
        NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();

        player1Mark.OnValueChanged -= HandleMarkChanged;
        player2Mark.OnValueChanged -= HandleMarkChanged;
        currentTurn.OnValueChanged -= HandleTurnChanged;

        if (NetworkManager != null)
        {
            NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
        }
    }

    private void Update()
    {
        if (!shouldLeaveAfterOpponentLeft)
        {
            return;
        }

        shouldLeaveAfterOpponentLeft = false;

        // The disconnect arrives inside a Netcode callback, so the shutdown waits for the next
        // frame. The reason is written first; ReturnToMainMenu only tears the session down.
        SessionEndInfo.Set(SessionEndReason.OpponentLeft);
        RelayRoomManager.Instance.ReturnToMainMenu();
    }

    // MARK: Marks

    public Mark GetMark(bool isPlayerOne) => isPlayerOne ? player1Mark.Value : player2Mark.Value;

    /// <summary>Mark of a specific client: the host is player 1, everyone else is player 2.</summary>
    public Mark GetMarkFor(ulong clientId) => GetMark(clientId == NetworkManager.ServerClientId);

    /// <summary>Server only. Gives a player the mark they picked in the lobby.</summary>
    public void ServerAssignMark(bool isPlayerOne, Mark mark)
    {
        if (!IsServer)
        {
            return;
        }

        if (isPlayerOne)
        {
            player1Mark.Value = mark;
        }
        else
        {
            player2Mark.Value = mark;
        }
    }

    // MARK: Moves

    public bool IsCellEmpty(int column, int row) => board.IsEmpty(column, row);

    /// <summary>
    /// Runs on the server. Checks the move, places the mark, passes the turn and checks for a
    /// winner. The mark comes from the sender, so a client cannot play for the opponent.
    /// </summary>
    /// <param name="x">Horizontal board index (0-2).</param>
    /// <param name="y">Vertical board index (0-2).</param>
    [Rpc(SendTo.Server)]
    public void RequestPlaceMarkRpc(int column, int row, RpcParams rpcParams = default)
    {
        if (!IsMatchRunning())
        {
            return;
        }

        Mark senderMark = GetMarkFor(rpcParams.Receive.SenderClientId);

        // Ignore clicks from the wrong side, or on a cell that is already taken.
        if (senderMark == Mark.None || senderMark != currentTurn.Value || !board.IsEmpty(column, row))
        {
            return;
        }

        board.Place(column, row, senderMark);
        MarkPlaced?.Invoke(new MarkPlacedEventArgs
        {
            Cell = new Vector2Int(column, row),
            PlacedMark = senderMark,
        });

        AdvanceTurn();
        ResolveRound();
    }

    /// <summary>Hands the turn to the other player. Clients hear about it through the NetworkVariable.</summary>
    private void AdvanceTurn()
    {
        currentTurn.Value = currentTurn.Value == Mark.Cross ? Mark.Circle : Mark.Cross;
    }

    // MARK: Round Result

    /// <summary>Awards the win, or ends the round as a tie when the board is full.</summary>
    private void ResolveRound()
    {
        WinningLine winningLine = board.FindWinner(out Mark winner);

        if (winningLine != null)
        {
            AwardPointTo(winner);
            currentTurn.Value = Mark.None;
            NotifyGameWonRpc(winningLine.Index, winner, player1Score.Value, player2Score.Value);
            return;
        }

        if (board.IsFull())
        {
            currentTurn.Value = Mark.None;
            NotifyGameTieRpc();
        }
    }

    /// <summary>Adds one point to the player who owns the winning mark.</summary>
    private void AwardPointTo(Mark winner)
    {
        if (player1Mark.Value == winner)
        {
            player1Score.Value++;
        }
        else
        {
            player2Score.Value++;
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void NotifyGameWonRpc(int winningLineIndex, Mark winningMark, int scoreForPlayer1, int scoreForPlayer2)
    {
        GameWon?.Invoke(new GameWonEventArgs
        {
            WinningLine = Board.WinningLines[winningLineIndex],
            WinningMark = winningMark,
            Player1Score = scoreForPlayer1,
            Player2Score = scoreForPlayer2,
        });
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void NotifyGameTieRpc()
    {
        GameTie?.Invoke();
    }

    // MARK: Rematch

    /// <summary>Server only. Clears the board and lets everyone play the next round.</summary>
    public void StartRematch()
    {
        if (!IsServer)
        {
            return;
        }

        board.Clear();
        currentTurn.Value = Mark.Cross;
        NotifyRematchRpc(Mark.Cross);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void NotifyRematchRpc(Mark firstMoveMark)
    {
        RematchStarted?.Invoke(firstMoveMark);
    }

    // MARK: Match State

    /// <summary>No move is accepted before both players ready up in the lobby.</summary>
    private static bool IsMatchRunning()
    {
        return LobbyManager.Instance != null && LobbyManager.Instance.AreAllPlayersReady;
    }

    private void HandleMarkChanged(Mark previousMark, Mark currentMark)
    {
        // Both marks are assigned once both players have readied up, so a match is under way.
        // The flag is only latched: the lobby clears the marks again when the guest disconnects.
        if (GetMark(isPlayerOne: true) != Mark.None && GetMark(isPlayerOne: false) != Mark.None)
        {
            hasMatchStarted = true;
        }

        MarksChanged?.Invoke();
    }

    private void HandleTurnChanged(Mark previousMark, Mark currentMark)
    {
        // The end of a round is announced by GameWon / GameTie instead, with a proper message.
        if (currentMark != Mark.None)
        {
            TurnChanged?.Invoke(currentMark);
        }
    }

    // MARK: Disconnection

    /// <summary>Runs on the host when the guest leaves. Ends the match and goes back to the menu.</summary>
    private void HandleClientDisconnected(ulong clientId)
    {
        // Ignore our own disconnect; leaving is already handled by RelayRoomManager.
        if (clientId == NetworkManager.LocalClientId)
        {
            return;
        }

        // In the lobby a disconnect should only reset the lobby, not close the scene.
        if (!IsServer || !hasMatchStarted)
        {
            return;
        }

        shouldLeaveAfterOpponentLeft = true;
    }
}
