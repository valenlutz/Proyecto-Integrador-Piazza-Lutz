using System;

namespace IncrementalExplosions.Model
{
    /// <summary>
    /// Polymorphic strategy defining how <see cref="GameManager"/> behaves when a round timer expires.
    /// Configured at construction so external presenters cannot mutate domain lifecycle rules.
    /// </summary>
    public interface IRoundEndPolicy
    {
        bool AdvancesAutomatically { get; }
        bool DefersSettlement { get; }
        void OnRoundExpired(
            GameManager gameManager,
            int endedRound,
            bool spawnEnemiesEnabled,
            Action<int> notifyRoundEnded);
    }

    /// <summary>
    /// Settles round earnings (when enemy spawning is enabled) and immediately starts the next round.
    /// </summary>
    public sealed class AutoAdvanceRoundEndPolicy : IRoundEndPolicy
    {
        public static readonly AutoAdvanceRoundEndPolicy Instance = new AutoAdvanceRoundEndPolicy();

        public bool AdvancesAutomatically => true;
        public bool DefersSettlement => false;

        public void OnRoundExpired(
            GameManager gameManager,
            int endedRound,
            bool spawnEnemiesEnabled,
            Action<int> notifyRoundEnded)
        {
            if (spawnEnemiesEnabled)
            {
                gameManager.Player.SettleRoundEarningsToBalance();
                notifyRoundEnded?.Invoke(endedRound);
                int nextRound = endedRound >= GameManager.MaxRound ? 1 : endedRound + 1;
                gameManager.StartRound(nextRound, spawnTestCoins: false, spawnEnemies: true);
            }
            else
            {
                notifyRoundEnded?.Invoke(endedRound);
                gameManager.StartRound(1, spawnTestCoins: false, spawnEnemies: false);
            }
        }
    }

    /// <summary>
    /// Stops the round, settles round earnings immediately (when enemy spawning is enabled), and waits for the hub flow.
    /// </summary>
    public sealed class WaitAndSettleRoundEndPolicy : IRoundEndPolicy
    {
        public static readonly WaitAndSettleRoundEndPolicy Instance = new WaitAndSettleRoundEndPolicy();

        public bool AdvancesAutomatically => false;
        public bool DefersSettlement => false;

        public void OnRoundExpired(
            GameManager gameManager,
            int endedRound,
            bool spawnEnemiesEnabled,
            Action<int> notifyRoundEnded)
        {
            if (spawnEnemiesEnabled)
            {
                gameManager.Player.SettleRoundEarningsToBalance();
            }

            notifyRoundEnded?.Invoke(endedRound);
        }
    }

    /// <summary>
    /// Stops the round and defers round earnings settlement to the post-round Trivia/hub flow.
    /// </summary>
    public sealed class WaitAndDeferSettlementRoundEndPolicy : IRoundEndPolicy
    {
        public static readonly WaitAndDeferSettlementRoundEndPolicy Instance = new WaitAndDeferSettlementRoundEndPolicy();

        public bool AdvancesAutomatically => false;
        public bool DefersSettlement => true;

        public void OnRoundExpired(
            GameManager gameManager,
            int endedRound,
            bool spawnEnemiesEnabled,
            Action<int> notifyRoundEnded)
        {
            notifyRoundEnded?.Invoke(endedRound);
        }
    }
}
