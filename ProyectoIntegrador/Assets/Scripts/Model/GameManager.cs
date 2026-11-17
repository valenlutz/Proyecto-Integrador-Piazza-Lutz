using System;
using System.Collections.Generic;
using UnityEngine;

namespace IncrementalExplosions.Model
{
    public class GameManager
    {
        private static readonly Vector2Int[] CardinalDirections =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        private readonly List<Explosion> activeExplosions = new List<Explosion>();
        private readonly List<Enemy> enemies = new List<Enemy>();

        public Board Board { get; }
        public Player Player { get; }
        public int CurrentRound { get; private set; } = 1;
        public float RoundDuration { get; set; } = GameBalanceConfig.BaseRoundDuration;
        public float RoundTimeRemaining { get; private set; }
        public bool IsRoundActive { get; private set; }

        public IReadOnlyList<Explosion> ActiveExplosions => activeExplosions;
        public IReadOnlyList<Enemy> Enemies => enemies;

        public event Action OnStateChanged;
        public event Action<IReadOnlyList<Vector2Int>> OnExplosionTriggered;
        public event Action<Coin> OnCoinCollectedEvent;
        public event Action<Coin> OnCoinDestroyedEvent;
        public event Action<Enemy, bool> OnEnemyKilledEvent;
        public event Action<int> OnRoundEnded;

        public GameManager(int width = Board.DefaultWidth, int height = Board.DefaultHeight)
        {
            Board = new Board(width, height);
            Player = new Player();
        }

        public void StartRound(int roundNumber = 1, bool spawnTestCoins = true)
        {
            Board.Clear();
            activeExplosions.Clear();
            enemies.Clear();

            CurrentRound = roundNumber;
            RoundTimeRemaining = RoundDuration;
            IsRoundActive = true;

            Vector2Int spawnPos = new Vector2Int(Board.Width / 2, Board.Height / 2);
            Player.ResetForRound(spawnPos);
            Board.SpawnEntity(Player, spawnPos, this);

            if (spawnTestCoins)
            {
                SpawnStage2TestCoins(spawnPos);
            }

            OnStateChanged?.Invoke();
        }

        public void Tick(float deltaTime)
        {
            if (!IsRoundActive)
            {
                return;
            }

            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            Player.MoveCooldownRemaining = Mathf.Max(0f, Player.MoveCooldownRemaining - deltaTime);
            Player.ExplosionCooldownRemaining = Mathf.Max(0f, Player.ExplosionCooldownRemaining - deltaTime);

            for (int i = activeExplosions.Count - 1; i >= 0; i--)
            {
                Explosion explosion = activeExplosions[i];
                explosion.Tick(deltaTime);
                if (explosion.IsExpired)
                {
                    Board.RemoveEntity(explosion);
                    activeExplosions.RemoveAt(i);
                }
            }

            if (Player.ExplosionCooldownRemaining <= 0f)
            {
                TriggerCrossExplosion();
                Player.ExplosionCooldownRemaining = Player.ExplosionCooldown;
            }

            RoundTimeRemaining = Mathf.Max(0f, RoundTimeRemaining - deltaTime);
            if (RoundTimeRemaining <= 0f)
            {
                int endedRound = CurrentRound;
                IsRoundActive = false;
                OnRoundEnded?.Invoke(endedRound);
                StartRound(1, spawnTestCoins: true);
                return;
            }

            OnStateChanged?.Invoke();
        }

        public List<Vector2Int> TriggerCrossExplosion()
        {
            var affectedCells = new List<Vector2Int>();
            Vector2Int center = Player.Position;

            SpawnExplosionAt(center, affectedCells);

            foreach (Vector2Int dir in CardinalDirections)
            {
                for (int step = 1; step <= Player.ExplosionRadius; step++)
                {
                    Vector2Int targetPos = center + dir * step;
                    if (!Board.IsInside(targetPos))
                    {
                        break;
                    }

                    SpawnExplosionAt(targetPos, affectedCells);
                }
            }

            OnExplosionTriggered?.Invoke(affectedCells);
            OnStateChanged?.Invoke();
            return affectedCells;
        }

        public bool TryMovePlayer(Vector2Int direction)
        {
            if (!IsRoundActive || activeExplosions.Count > 0 || direction == Vector2Int.zero || Player.MoveCooldownRemaining > 0f)
            {
                return false;
            }

            Player.Direction = direction;
            Vector2Int targetPos = Player.Position + direction;

            if (!Board.IsInside(targetPos))
            {
                return false;
            }

            if (!Board.TryMoveEntity(Player, targetPos, this))
            {
                return false;
            }

            Player.MoveCooldownRemaining = GameBalanceConfig.PlayerMoveCooldown;
            OnStateChanged?.Invoke();
            return true;
        }

        public void OnCoinCollected(Coin coin)
        {
            OnCoinCollectedEvent?.Invoke(coin);
        }

        public void OnCoinDestroyed(Coin coin)
        {
            OnCoinDestroyedEvent?.Invoke(coin);
        }

        public void OnEnemyKilled(Enemy enemy, bool dropCoins)
        {
            enemies.Remove(enemy);
            OnEnemyKilledEvent?.Invoke(enemy, dropCoins);
        }

        private void SpawnExplosionAt(Vector2Int pos, List<Vector2Int> affectedCells)
        {
            if (!Board.IsInside(pos))
            {
                return;
            }

            var explosion = new Explosion(Player.ExplosionDamage);
            activeExplosions.Add(explosion);
            Board.SpawnEntity(explosion, pos, this);
            affectedCells.Add(pos);
        }

        private void SpawnStage2TestCoins(Vector2Int playerPos)
        {
            var testCoins = new (Vector2Int offset, CoinType type)[]
            {
                (new Vector2Int(2, 0), CoinType.Bronze),
                (new Vector2Int(-2, 0), CoinType.Bronze),
                (new Vector2Int(0, 3), CoinType.Silver),
                (new Vector2Int(0, -3), CoinType.Silver),
                (new Vector2Int(4, 4), CoinType.Gold),
                (new Vector2Int(-4, -4), CoinType.Gold),
                (new Vector2Int(-5, 5), CoinType.GoldenTicket)
            };

            foreach ((Vector2Int offset, CoinType type) in testCoins)
            {
                Vector2Int pos = playerPos + offset;
                if (Board.IsInside(pos) && pos != playerPos)
                {
                    Board.SpawnEntity(new Coin((int)type, type), pos, this);
                }
            }
        }
    }
}
