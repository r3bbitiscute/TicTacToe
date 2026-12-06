/// <summary>Why a multiplayer session ended, as shown to the player on the main menu.</summary>
public enum SessionEndReason
{
    /// <summary>The last session ended normally; nothing to report.</summary>
    None,

    /// <summary>The local player chose to leave from the pause menu.</summary>
    YouLeft,

    /// <summary>The host closed the session, which also ends it for every client.</summary>
    HostLeft,

    /// <summary>The other player disconnected while the match was still running.</summary>
    OpponentLeft,

    /// <summary>The connection dropped without either side asking to leave.</summary>
    ConnectionLost,
}

/// <summary>
/// A one-way mailbox between the scene that ends a session and the main menu that explains it.
/// The menu and the game live in different scenes, so they cannot hold references to each other:
/// the ending scene writes the reason, then re-enters the menu, whose error sign reads it once.
/// </summary>
public static class SessionEndInfo
{
    // MARK: State

    /// <summary>The reason written by the last ending scene, until it is taken.</summary>
    public static SessionEndReason Reason { get; private set; }

    // MARK: Writing

    public static void Set(SessionEndReason reason) => Reason = reason;

    // MARK: Reading

    /// <summary>Returns the pending reason and resets the mailbox, so it is shown exactly once.</summary>
    public static SessionEndReason TakeReason()
    {
        SessionEndReason reason = Reason;
        Reason = SessionEndReason.None;
        return reason;
    }
}
