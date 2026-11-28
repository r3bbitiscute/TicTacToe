/// <summary>
/// What a player puts on a cell. The enum value doubles as the side a player plays:
/// one player is always <see cref="Circle"/>, the other <see cref="Cross"/>.
/// </summary>
public enum Mark
{
    /// <summary>An empty cell, or no side at all while a round is finished.</summary>
    None = 0,

    /// <summary>The "O" side.</summary>
    Circle = 1,

    /// <summary>The "X" side. Cross always opens a round.</summary>
    Cross = 2,
}
