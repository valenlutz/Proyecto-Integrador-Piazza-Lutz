namespace IncrementalExplosions.Model
{
    /// <summary>
    /// Defines how <see cref="GameManager"/> behaves when a round timer expires.
    /// Configured at construction so external presenters cannot mutate domain lifecycle rules.
    /// </summary>
    public enum RoundEndBehavior
    {
        /// <summary>
        /// Settles round earnings (when enemy spawning is enabled) and immediately starts the next round.
        /// </summary>
        AutoAdvance = 0,

        /// <summary>
        /// Stops the round, settles round earnings immediately (when enemy spawning is enabled), and waits for the hub flow.
        /// </summary>
        WaitAndSettle = 1,

        /// <summary>
        /// Stops the round and defers round earnings settlement to the post-round Trivia/hub flow.
        /// </summary>
        WaitAndDeferSettlement = 2
    }
}
