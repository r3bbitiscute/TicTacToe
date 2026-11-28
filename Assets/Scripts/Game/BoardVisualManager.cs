using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Draws the marks and the win line on every peer and removes them when a rematch starts.
/// Only the server spawns them; the spawned NetworkObjects then replicate to the clients.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class BoardVisualManager : NetworkBehaviour
{
    // MARK: Constants

    /// <summary>Distance between the centers of two neighbouring cells.</summary>
    private const float CellSpacing = 2.5f;

    // MARK: Prefabs

    [Header("Mark Prefabs")]
    [SerializeField] private Transform crossPrefab;
    [SerializeField] private Transform circlePrefab;

    [Header("Win Line Prefabs")]
    [SerializeField] private Transform crossWinLinePrefab;
    [SerializeField] private Transform circleWinLinePrefab;

    // MARK: State

    /// <summary>Every mark and win line this peer spawned, so a rematch can remove them again.</summary>
    private readonly List<GameObject> spawnedVisuals = new List<GameObject>();

    private GameManager gameManager;

    // MARK: Lifecycle

    private void Start()
    {
        gameManager = GameManager.Instance;

        gameManager.MarkPlaced += HandleMarkPlaced;
        gameManager.GameWon += HandleGameWon;
        gameManager.RematchStarted += HandleRematchStarted;
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        // Unsubscribe from the manager this object actually listened to.
        if (gameManager == null)
        {
            return;
        }

        gameManager.MarkPlaced -= HandleMarkPlaced;
        gameManager.GameWon -= HandleGameWon;
        gameManager.RematchStarted -= HandleRematchStarted;
    }

    // MARK: Event Handlers

    private void HandleMarkPlaced(GameManager.MarkPlacedEventArgs e)
    {
        // Marks are spawned on the server and replicate to the clients on their own.
        if (!IsServer)
        {
            return;
        }

        SpawnMark(e.Cell, e.PlacedMark);
    }

    private void HandleGameWon(GameManager.GameWonEventArgs e)
    {
        // Clients get the win line from the server as a spawned object.
        if (!IsServer)
        {
            return;
        }

        // Rotate the win line so that it runs along the winning cells.
        float rotationZ = e.WinningLine.Orientation switch
        {
            LineOrientation.Horizontal => 90f,
            LineOrientation.DiagonalRising => -45f,
            LineOrientation.DiagonalFalling => 45f,
            _ => 0f,
        };

        SpawnWinLine(e.WinningLine.CenterCell, rotationZ, e.WinningMark);
    }

    /// <summary>Runs when a new round starts. Only the server may remove spawned objects.</summary>
    private void HandleRematchStarted(Mark firstMoveMark)
    {
        if (IsServer)
        {
            foreach (GameObject visual in spawnedVisuals)
            {
                if (visual != null)
                {
                    visual.GetComponent<NetworkObject>().Despawn();
                }
            }
        }

        spawnedVisuals.Clear();
    }

    // MARK: Spawning

    /// <summary>Spawns the mark that matches the player's side on the given cell.</summary>
    private void SpawnMark(Vector2Int cell, Mark mark)
    {
        Transform markPrefab = mark == Mark.Cross ? crossPrefab : circlePrefab;
        SpawnVisual(markPrefab, CellToWorldPosition(cell), Quaternion.identity);
    }

    /// <summary>Spawns the winner's win-line prefab across the middle of the winning line.</summary>
    private void SpawnWinLine(Vector2Int centerCell, float rotationZ, Mark winningMark)
    {
        Transform winLinePrefab = winningMark == Mark.Cross ? crossWinLinePrefab : circleWinLinePrefab;
        SpawnVisual(winLinePrefab, CellToWorldPosition(centerCell), Quaternion.Euler(0f, 0f, rotationZ));
    }

    /// <summary>
    /// Spawns a copy of the prefab and records it so a rematch can remove it again.
    /// The pop-in animation lives on the prefab (<see cref="PopOnSpawn"/>) and plays on every peer.
    /// </summary>
    private void SpawnVisual(Transform prefab, Vector2 position, Quaternion rotation)
    {
        Transform visual = Instantiate(prefab, position, rotation);
        visual.GetComponent<NetworkObject>().Spawn(true);
        spawnedVisuals.Add(visual.gameObject);
    }

    // MARK: Helpers

    /// <summary>Converts a board cell (0-2, 0-2) to a world position; cell 1/1 sits at the origin.</summary>
    private static Vector2 CellToWorldPosition(Vector2Int cell)
    {
        return new Vector2((cell.x - 1) * CellSpacing, (cell.y - 1) * CellSpacing);
    }
}
