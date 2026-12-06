using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Signs the player in anonymously and creates or joins a Unity Relay room, so the two players can
/// connect without port forwarding. Owns the only path from the menu into a network session.
/// </summary>
public class RelayRoomManager : MonoBehaviour
{
    // MARK: Constants

    public const int MaxPlayers = 2;

    private const string GameSceneName = "MultiplayerGameScene";
    private const string MainMenuSceneName = "MainMenu";

    /// <summary>Netcode sends this sentence to every client when the host shuts down normally.</summary>
    private const string HostShutdownReason = "host shutting down";

    // MARK: Instance

    public static RelayRoomManager Instance { get; private set; }

    // MARK: State

    private Task servicesInitialization;
    private string roomCode;
    private bool isReturningToMenu;

    // MARK: Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[RelayRoomManager] A duplicate instance was found and destroyed.");
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        // Sign in while the player is still in the menu, so Create or Join does not wait for it.
        servicesInitialization = InitializeServicesAsync();

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientStopped += HandleClientStopped;
        }
        else
        {
            Debug.LogError(
                "[RelayRoomManager] No NetworkManager was found; multiplayer will not work."
            );
        }
    }

    private void OnDestroy()
    {
        if (Instance == this && NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientStopped -= HandleClientStopped;
        }
    }

    // MARK: Connection Loss

    /// <summary>
    /// Runs when the local client stops. A client that was kicked, lost the connection or saw the
    /// host leave goes back to the menu with the matching message. Deliberate exits are ignored
    /// because the caller has already picked the message.
    /// </summary>
    private void HandleClientStopped(bool wasHost)
    {
        if (wasHost || isReturningToMenu)
        {
            return;
        }

        string disconnectReason =
            NetworkManager.Singleton != null
                ? NetworkManager.Singleton.DisconnectReason
                : string.Empty;

        Debug.LogWarning(
            $"[RelayRoomManager] The client was disconnected. Reason: {disconnectReason}"
        );

        SessionEndInfo.Set(GetSessionEndReason(disconnectReason));
        ReturnToMainMenu();
    }

    private static SessionEndReason GetSessionEndReason(string disconnectReason)
    {
        bool hostShutDownCleanly =
            !string.IsNullOrEmpty(disconnectReason)
            && disconnectReason.Contains(HostShutdownReason, StringComparison.OrdinalIgnoreCase);

        return hostShutDownCleanly ? SessionEndReason.HostLeft : SessionEndReason.ConnectionLost;
    }

    // MARK: Room API

    /// <summary>Join code of the current room, or null when not in a room.</summary>
    public string GetJoinCode() => roomCode;

    /// <summary>Creates a Relay room, starts the host and loads the game scene.</summary>
    /// <param name="maxPlayers">Maximum number of players that may join the room.</param>
    public async Task CreateRoomAsync(int maxPlayers = MaxPlayers)
    {
        // Do the cheap checks first: a relay allocation is wasted if the local transport is missing.
        UnityTransport relayTransport = RequireTransport();
        NetworkManager networkManager = RequireNetworkManager();

        isReturningToMenu = false;

        await EnsureServicesReadyAsync();

        Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxPlayers);
        roomCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

        RelayRoute.Apply(
            relayTransport,
            allocation.ServerEndpoints,
            allocation.AllocationIdBytes,
            allocation.ConnectionData,
            allocation.ConnectionData,
            allocation.Key
        );

        networkManager.StartHost();
        networkManager.SceneManager.LoadScene(GameSceneName, LoadSceneMode.Single);
    }

    /// <summary>Joins an existing Relay room and starts the client.</summary>
    /// <param name="code">Join code shared by the host.</param>
    public async Task JoinRoomAsync(string code)
    {
        string normalizedCode = NormalizeJoinCode(code);

        if (string.IsNullOrEmpty(normalizedCode))
        {
            throw new ArgumentException("A join code is required.", nameof(code));
        }

        UnityTransport relayTransport = RequireTransport();
        NetworkManager networkManager = RequireNetworkManager();

        isReturningToMenu = false;

        await EnsureServicesReadyAsync();

        JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(
            normalizedCode
        );

        RelayRoute.Apply(
            relayTransport,
            joinAllocation.ServerEndpoints,
            joinAllocation.AllocationIdBytes,
            joinAllocation.ConnectionData,
            joinAllocation.HostConnectionData,
            joinAllocation.Key
        );

        roomCode = normalizedCode;
        networkManager.StartClient();
    }

    /// <summary>Trims a typed join code and upper-cases it, because Relay codes are case-insensitive.</summary>
    public static string NormalizeJoinCode(string code) =>
        code == null ? string.Empty : code.Trim().ToUpperInvariant();

    // MARK: Navigation

    /// <summary>Shuts the session down and returns to the main menu. Safe to call more than once.</summary>
    public void ReturnToMainMenu()
    {
        if (isReturningToMenu)
        {
            return;
        }

        isReturningToMenu = true;
        roomCode = null;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
        }

        SceneManager.LoadScene(MainMenuSceneName);
        MenuBackground.Instance.SetBehind();
    }

    // MARK: Service Setup

    /// <summary>Signs in anonymously, once. Later calls reuse the same task.</summary>
    private Task EnsureServicesReadyAsync() => servicesInitialization ??= InitializeServicesAsync();

    private static async Task InitializeServicesAsync()
    {
        await UnityServices.InitializeAsync();

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }

    private static NetworkManager RequireNetworkManager()
    {
        return NetworkManager.Singleton != null
            ? NetworkManager.Singleton
            : throw new InvalidOperationException(
                "[RelayRoomManager] No NetworkManager was found in the scene."
            );
    }

    private static UnityTransport RequireTransport()
    {
        NetworkManager networkManager = RequireNetworkManager();
        UnityTransport relayTransport = networkManager.GetComponent<UnityTransport>();

        return relayTransport != null
            ? relayTransport
            : throw new InvalidOperationException(
                "[RelayRoomManager] The NetworkManager needs a UnityTransport component to use Relay."
            );
    }
}
