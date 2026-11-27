using System.Collections.Generic;
using IncrementalExplosions.Model;
using NUnit.Framework;
using UnityEngine;

namespace IncrementalExplosions.Tests.EditMode
{
    public class CollisionSystemTests
    {
        private sealed class FakeCombatEventSink : ICombatEventSink
        {
            public Board Board { get; }
            public int TotalDamageRecorded { get; private set; }
            public int EnemyDamagedNotifications { get; private set; }
            public List<Coin> CollectedCoins { get; } = new List<Coin>();
            public List<Coin> DestroyedCoins { get; } = new List<Coin>();
            public List<Enemy> KilledEnemies { get; } = new List<Enemy>();

            public FakeCombatEventSink(Board board) => Board = board;
            public void RecordDamageDealt(int amount) => TotalDamageRecorded += amount;
            public void NotifyEnemyDamaged(Vector2Int position, int damage) => EnemyDamagedNotifications++;
            public void OnCoinCollected(Coin coin) => CollectedCoins.Add(coin);
            public void OnCoinDestroyed(Coin coin) => DestroyedCoins.Add(coin);
            public void OnEnemyKilled(Enemy enemy, bool dropCoins) => KilledEnemies.Add(enemy);
        }

        [Test]
        public void ExplosionCollision_ResolvesAgainstICombatEventSinkWithoutGameManager()
        {
            var board = new Board(10, 10);
            var sink = new FakeCombatEventSink(board);
            var pos = new Vector2Int(5, 5);
            var enemy = new BasicEnemy(health: 15);
            var brittleCoin = new Coin(5, CoinType.Bronze) { IsBrittle = true };
            var explosion = new Explosion(damage: 40);

            board.SpawnEntity(enemy, pos, sink);
            board.SpawnEntity(brittleCoin, pos, sink);
            board.SpawnEntity(explosion, pos, sink);

            Assert.AreEqual(15, sink.TotalDamageRecorded);
            Assert.AreEqual(1, sink.EnemyDamagedNotifications);
            Assert.AreEqual(1, sink.KilledEnemies.Count);
            Assert.AreEqual(1, sink.DestroyedCoins.Count);
            Assert.IsFalse(enemy.IsAlive);
        }

        [Test]
        public void Board_GetCrossCells_ClipsAtEdgesAndIncludesCenter()
        {
            var board = new Board(5, 5);
            List<Vector2Int> cells = board.GetCrossCells(new Vector2Int(0, 0), radius: 2);

            Assert.AreEqual(5, cells.Count);
            CollectionAssert.Contains(cells, new Vector2Int(0, 0));
            CollectionAssert.Contains(cells, new Vector2Int(1, 0));
            CollectionAssert.Contains(cells, new Vector2Int(2, 0));
            CollectionAssert.Contains(cells, new Vector2Int(0, 1));
            CollectionAssert.Contains(cells, new Vector2Int(0, 2));
        }
    }
}
