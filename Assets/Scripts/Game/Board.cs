using System.Collections.Generic;
using UnityEngine;

/// <summary>Direction of a winning line, used to rotate the win-line sprite that is drawn over it.</summary>
public enum LineOrientation
{
    /// <summary>Runs bottom to top.</summary>
    Vertical,

    /// <summary>Runs left to right.</summary>
    Horizontal,

    /// <summary>Runs from the bottom-left corner up to the top-right corner.</summary>
    DiagonalRising,

    /// <summary>Runs from the top-left corner down to the bottom-right corner.</summary>
    DiagonalFalling,
}

/// <summary>Three cells that win a round, ordered from one end of the line to the other.</summary>
public sealed class WinningLine
{
    public WinningLine(int index, Vector2Int first, Vector2Int second, Vector2Int third, LineOrientation orientation)
    {
        Index = index;
        Cells = new[] { first, second, third };
        Orientation = orientation;
    }

    /// <summary>Position in <see cref="Board.WinningLines"/>. It is sent over the network instead of the three cells.</summary>
    public int Index { get; }

    public Vector2Int[] Cells { get; }

    /// <summary>Middle cell of the line, where the win-line sprite is placed.</summary>
    public Vector2Int CenterCell => Cells[1];

    public LineOrientation Orientation { get; }
}

/// <summary>
/// The rules of tic-tac-toe and nothing else: which mark owns each cell, which of the eight lines
/// are complete, and whether the board is full. Keeping Unity and network code out of it makes the
/// turn logic in <see cref="GameManager"/> short enough to read in one pass.
/// </summary>
public sealed class Board
{
    // MARK: Constants

    public const int Size = 3;

    // MARK: State

    private static readonly WinningLine[] AllWinningLines = BuildWinningLines();

    private readonly Mark[,] cells = new Mark[Size, Size];

    // MARK: Lines

    /// <summary>
    /// The eight winning lines, in a fixed order. Server and clients agree on it, which is why
    /// only a line's index has to travel over the network.
    /// </summary>
    public static IReadOnlyList<WinningLine> WinningLines => AllWinningLines;

    // MARK: Cells

    /// <summary>True when the column and the row are on the board.</summary>
    public bool IsInside(int column, int row) =>
        column >= 0 && column < Size && row >= 0 && row < Size;

    /// <summary>True when the cell is on the board and still empty.</summary>
    public bool IsEmpty(int column, int row) =>
        IsInside(column, row) && cells[column, row] == Mark.None;

    public void Place(int column, int row, Mark mark) => cells[column, row] = mark;

    public void Clear()
    {
        for (int column = 0; column < Size; column++)
        {
            for (int row = 0; row < Size; row++)
            {
                cells[column, row] = Mark.None;
            }
        }
    }

    public bool IsFull()
    {
        foreach (Mark cell in cells)
        {
            if (cell == Mark.None)
            {
                return false;
            }
        }

        return true;
    }

    // MARK: Result

    /// <summary>Returns the first complete line, or null when nobody has won yet.</summary>
    public WinningLine FindWinner(out Mark winner)
    {
        foreach (WinningLine line in AllWinningLines)
        {
            Mark first = cells[line.Cells[0].x, line.Cells[0].y];
            bool isComplete = first != Mark.None
                && first == cells[line.Cells[1].x, line.Cells[1].y]
                && first == cells[line.Cells[2].x, line.Cells[2].y];

            if (isComplete)
            {
                winner = first;
                return line;
            }
        }

        winner = Mark.None;
        return null;
    }

    // MARK: Setup

    /// <summary>Builds the eight lines: three rows, three columns and the two diagonals.</summary>
    private static WinningLine[] BuildWinningLines()
    {
        var lines = new List<WinningLine>(8);

        for (int i = 0; i < Size; i++)
        {
            // Rows run along the columns, columns along the rows.
            lines.Add(
                new WinningLine(
                    lines.Count,
                    new Vector2Int(0, i),
                    new Vector2Int(1, i),
                    new Vector2Int(2, i),
                    LineOrientation.Horizontal
                )
            );
            lines.Add(
                new WinningLine(
                    lines.Count,
                    new Vector2Int(i, 0),
                    new Vector2Int(i, 1),
                    new Vector2Int(i, 2),
                    LineOrientation.Vertical
                )
            );
        }

        lines.Add(
            new WinningLine(
                lines.Count,
                new Vector2Int(0, 0),
                new Vector2Int(1, 1),
                new Vector2Int(2, 2),
                LineOrientation.DiagonalRising
            )
        );
        lines.Add(
            new WinningLine(
                lines.Count,
                new Vector2Int(0, 2),
                new Vector2Int(1, 1),
                new Vector2Int(2, 0),
                LineOrientation.DiagonalFalling
            )
        );

        return lines.ToArray();
    }
}
