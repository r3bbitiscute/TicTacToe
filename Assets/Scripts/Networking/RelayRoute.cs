using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

/// <summary>
/// Hands the Relay allocation to the transport.
/// </summary>
public static class RelayRoute
{
    // MARK: Connection Types

    private const string SecureUdpConnectionType = RelayServerEndpoint.ConnectionTypeDtls;
    private const string WebSocketConnectionType = RelayServerEndpoint.ConnectionTypeWss;

    /// <summary>
    /// Web builds have to use WSS. Every other build uses secure UDP.
    /// </summary>
    private static string PreferredConnectionType
    {
        get
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return WebSocketConnectionType;
#else
            return SecureUdpConnectionType;
#endif
        }
    }

    // MARK: Setup

    /// <summary>
    /// Points the transport at the Relay servers.
    /// </summary>
    public static void Apply(
        UnityTransport transport,
        IEnumerable<RelayServerEndpoint> endpoints,
        byte[] allocationIdBytes,
        byte[] connectionData,
        byte[] hostConnectionData,
        byte[] key
    )
    {
        if (transport == null)
        {
            throw new ArgumentNullException(nameof(transport));
        }

        string connectionType = PreferredConnectionType;
        RelayServerEndpoint endpoint = FindEndpoint(endpoints, connectionType);

        bool usesWebSockets = string.Equals(
            connectionType,
            WebSocketConnectionType,
            StringComparison.OrdinalIgnoreCase
        );

        transport.UseWebSockets = usesWebSockets;
        transport.SetRelayServerData(
            new RelayServerData(
                endpoint.Host,
                (ushort)endpoint.Port,
                allocationIdBytes,
                connectionData,
                hostConnectionData,
                key,
                isSecure: true,
                isWebSocket: usesWebSockets
            )
        );
    }

    // MARK: Lookup

    /// <summary>
    /// Finds the server endpoint that uses the requested connection type.
    /// </summary>
    private static RelayServerEndpoint FindEndpoint(
        IEnumerable<RelayServerEndpoint> endpoints,
        string preferredConnectionType
    )
    {
        RelayServerEndpoint endpoint = endpoints.FirstOrDefault(candidate =>
            string.Equals(
                candidate.ConnectionType,
                preferredConnectionType,
                StringComparison.OrdinalIgnoreCase
            )
        );

        if (endpoint == null)
        {
            throw new InvalidOperationException(
                $"[RelayRoute] No {preferredConnectionType} endpoint was returned. "
                    + $"Available: {string.Join(", ", endpoints.Select(candidate => candidate.ConnectionType))}"
            );
        }

        return endpoint;
    }
}
