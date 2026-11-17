# Diseño y Código de Referencia — Sistema de Colisiones y Grilla

---

## 1. Resumen de la Arquitectura Acordada

1. **`Board` y `Cell` (adiós a `Air`):**
   * `Board` contiene una matriz `Cell[,]`.
   * Cada `Cell` administra una `List<Entity>` que se mantiene ordenada automáticamente por precedencia al insertar entidades:
     1. **`Explosion` (Precedencia 1 — más alta)**
     2. **`Enemy` / `Player` (Precedencia 2 — entidades sólidas)**
     3. **`Coin` (Precedencia 3 — más baja)**
   * Una celda vacía es simplemente una `Cell` con `entities.Count == 0`.

2. **Restricción de Movimiento (Bloqueo de Paso):**
   * Antes de mover una entidad sólida (`Player` o `Enemy`) hacia una `Cell` destino, se consulta `targetCell.CanEnter(entity)`.
   * `EnemyCollision` bloquea el ingreso si ya hay otra entidad sólida (`BlocksMovement == true`, es decir, otro `Enemy` o el `Player`) en esa `Cell`. Así, jamás pueden superponerse dos enemigos ni un enemigo con el jugador.
   * Las monedas (`Coin`) y los rayos (`Explosion`) tienen `BlocksMovement => false`, por lo que `Player` y `Enemy` pueden entrar a una celda con moneda o rayo activo.

3. **Resolución Reactiva por Precedencia (`Cell.ResolveCollisions`):**
   * Cada vez que una entidad entra o se genera en una `Cell`, la propia `Cell` inserta la entidad en orden de precedencia y ejecuta los `CollisionManager` de sus entidades de mayor a menor prioridad (`ExplosionCollision` → `EnemyCollision` → `CoinCollision`).

---

## 2. Trazado del "Peor Caso": Enemigo (`Greedy`) pisa una `Coin` y cae un `Explosion`

Supongamos que en la celda `(4, 4)` hay una `Coin`, entra un enemigo `Greedy` (o ya estaba parado ahí) y se dispara un rayo (`Explosion`) sobre `(4, 4)`:

1. **Lista en `Cell(4, 4)` ordenada por precedencia:** `[Explosion (1), Greedy (2), Coin (3)]`.
2. **Paso 1 — Ejecuta `Explosion` (`ExplosionCollision`):**
   * Busca si hay un `Enemy` vivo en la `Cell` que aún no haya sido dañado por este rayo.
   * Le aplica daño (`enemy.TakeDamage(damage, gameManager)`).
   * **Si el `Greedy` muere por el rayo:** se elimina inmediatamente de `Cell(4, 4)` y genera nuevas monedas en celdas vecinas libres de monedas.
3. **Paso 2 — Ejecuta `Enemy` (`EnemyCollision`):**
   * Si el `Greedy` murió en el Paso 1, ya fue removido de la `Cell` y no ejecuta nada.
4. **Paso 3 — Ejecuta `Coin` (`CoinCollision`):**
   * Revisa quién está en la `Cell`:
     * Si el `Greedy` murió en el Paso 1 por el rayo, **la moneda original se salva** porque el enemigo fue eliminado antes de llegar al turno de `CoinCollision`.
     * Si el `Greedy` sobrevivió al rayo (o no había rayo), `CoinCollision` detecta una entidad con `CanConsumeCoins == true` y destruye la moneda sin darle oro al `Player`.
     * Si era un enemigo común (`Basic`, `Tank`, etc., donde `CanConsumeCoins == false`), `CoinCollision` no hace nada y la moneda sigue intacta en el piso.
     * Si quien entró era el `Player`, `CoinCollision` suma `coin.Value` a `Player.RoundEarnings` y remueve la moneda de la `Cell`.

---

## 3. Implementación de Referencia en C# (Modelo Puro)

### A. `Entity.cs` y Jerarquía de Entidades
Usamos propiedades polimórficas (`Precedence`, `BlocksMovement`, `CanConsumeCoins`) para **no usar nunca `if (entity is Greedy)`**, respetando **OCP** y **LSP**.

```csharp
using UnityEngine;

public abstract class Entity
{
    public Vector2Int Position { get; set; }
    protected CollisionManager collisionManager;

    // Orden de evaluación y de dibujado (1 = Rayo, 2 = Enemigo/Jugador, 3 = Moneda)
    public abstract int Precedence { get; }

    // Define si ocupa espacio físico impidiendo el paso a Player/Enemy
    public virtual bool BlocksMovement => false;

    // Polimorfismo para que solo Greedy (o futuros enemigos similares) destruya monedas
    public virtual bool CanConsumeCoins => false;

    public virtual bool CanEnterCell(Cell targetCell)
    {
        return collisionManager == null || collisionManager.CanEnter(this, targetCell);
    }

    public void CheckCollision(Cell currentCell, GameManager gameManager)
    {
        collisionManager?.ManageCollision(this, currentCell, gameManager);
    }
}
```

```csharp
using System.Collections.Generic;

public class Explosion : Entity
{
    public int Damage { get; }
    public float RemainingTime { get; private set; }
    
    // Guarda a qué enemigos ya dañó este rayo para dañar máximo 1 vez por rayo
    private readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();

    public override int Precedence => 1; // Primero en evaluarse

    public Explosion(int damage, float duration)
    {
        Damage = damage;
        RemainingTime = duration;
        collisionManager = new ExplosionCollision();
    }

    public bool HasAlreadyHit(Enemy enemy) => hitEnemies.Contains(enemy);
    public void MarkAsHit(Enemy enemy) => hitEnemies.Add(enemy);
}
```

```csharp
public abstract class Enemy : Entity
{
    public int Health { get; protected set; }
    public float Speed { get; protected set; }
    public bool IsAlive => Health > 0;

    public override int Precedence => 2; // Segundo en evaluarse
    public override bool BlocksMovement => true;

    protected Enemy(int health, float speed)
    {
        Health = health;
        Speed = speed;
        collisionManager = new EnemyCollision();
    }

    // Virtual para que Ghost pueda ignorar daño cuando es invisible,
    // Teleporter pueda teletransportarse si sobrevive, y Slime dividirse al morir.
    public virtual void TakeDamage(int damage, Cell cell, GameManager gameManager, bool dropCoins = true)
    {
        Health -= damage;
        if (Health <= 0)
        {
            Die(cell, gameManager, dropCoins);
        }
    }

    protected virtual void Die(Cell cell, GameManager gameManager, bool dropCoins)
    {
        cell.RemoveEntity(this);
        gameManager.OnEnemyKilled(this, dropCoins);
    }

    public abstract void Behaviour(GameManager gameManager);
}

// Ejemplo del enemigo que roba monedas (Ronda 11)
public class Greedy : Enemy
{
    public override bool CanConsumeCoins => true;

    public Greedy() : base(health: 30, speed: 2f) { }

    public override void Behaviour(GameManager gameManager)
    {
        // Buscar moneda más cercana y moverse hacia ella
    }
}
```

```csharp
public class Player : Entity
{
    public int Balance { get; set; }
    public int RoundEarnings { get; set; }

    public override int Precedence => 2;
    public override bool BlocksMovement => true;

    public Player()
    {
        // Usa EnemyCollision (o SolidCollision) para no superponerse con enemigos
        collisionManager = new EnemyCollision();
    }

    public void AddEarnings(int amount) => RoundEarnings += amount;
}
```

```csharp
public class Coin : Entity
{
    public int Value { get; private set; }

    public override int Precedence => 3; // Último en evaluarse

    public Coin(int value)
    {
        Value = value;
        collisionManager = new CoinCollision();
    }

    public void AddValue(int extraValue) => Value += extraValue;
}
```

---

### B. `Cell.cs` y `Board.cs`
`Cell` encapsula su lista de entidades, la mantiene ordenada por `Precedence` y dispara las colisiones de forma segura.

```csharp
using System.Collections.Generic;
using UnityEngine;

public class Cell
{
    public Vector2Int Coordinates { get; }
    private readonly List<Entity> entities = new List<Entity>();

    public IReadOnlyList<Entity> Entities => entities;

    public Cell(int x, int y)
    {
        Coordinates = new Vector2Int(x, y);
    }

    public bool CanEnter(Entity incoming)
    {
        return incoming.CanEnterCell(this);
    }

    public void AddEntity(Entity incoming, GameManager gameManager)
    {
        incoming.Position = Coordinates;
        entities.Add(incoming);

        // Mantiene el orden: 1º Explosion, 2º Enemy/Player, 3º Coin
        entities.Sort((a, b) => a.Precedence.CompareTo(b.Precedence));

        ResolveCollisions(gameManager);
    }

    public void RemoveEntity(Entity entity)
    {
        entities.Remove(entity);
    }

    public void ResolveCollisions(GameManager gameManager)
    {
        // Iteramos sobre un snapshot (copia) en orden de precedencia.
        // Si Explosion mata a Enemy en el paso 1, Enemy se remueve de 'entities'
        // y verificamos que siga presente antes de ejecutar su paso.
        var snapshot = new List<Entity>(entities);

        foreach (var entity in snapshot)
        {
            if (entities.Contains(entity))
            {
                entity.CheckCollision(this, gameManager);
            }
        }
    }

    public T GetEntity<T>() where T : Entity
    {
        foreach (var e in entities)
        {
            if (e is T match) return match;
        }
        return null;
    }

    public bool HasBlockingEntity()
    {
        foreach (var e in entities)
        {
            if (e.BlocksMovement) return true;
        }
        return false;
    }
}
```

```csharp
using UnityEngine;

public class Board
{
    private readonly Cell[,] cells;
    public int Width { get; }
    public int Height { get; }

    public Board(int width, int height)
    {
        Width = width;
        Height = height;
        cells = new Cell[width, height];

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                cells[x, y] = new Cell(x, y);
    }

    public Cell GetCell(Vector2Int pos)
    {
        int x = Mathf.Clamp(pos.x, 0, Width - 1);
        int y = Mathf.Clamp(pos.y, 0, Height - 1);
        return cells[x, y];
    }

    public bool TryMoveEntity(Entity entity, Vector2Int targetPos, GameManager gameManager)
    {
        Cell currentCell = GetCell(entity.Position);
        Cell targetCell = GetCell(targetPos);

        if (currentCell == targetCell || !targetCell.CanEnter(entity))
            return false;

        currentCell.RemoveEntity(entity);
        targetCell.AddEntity(entity, gameManager);
        return true;
    }

    public void SpawnEntity(Entity entity, Vector2Int pos, GameManager gameManager)
    {
        Cell cell = GetCell(pos);

        // Regla de máximo 1 moneda por celda: si ya hay una moneda, suma su valor
        if (entity is Coin newCoin)
        {
            Coin existingCoin = cell.GetEntity<Coin>();
            if (existingCoin != null)
            {
                existingCoin.AddValue(newCoin.Value);
                return;
            }
        }

        cell.AddEntity(entity, gameManager);
    }
}
```

---

### C. `CollisionManager.cs` y sus 3 Subclases (`ExplosionCollision`, `EnemyCollision`, `CoinCollision`)

```csharp
public abstract class CollisionManager
{
    // Por defecto no bloquea el ingreso a la celda
    public virtual bool CanEnter(Entity incoming, Cell targetCell) => true;

    public abstract void ManageCollision(Entity self, Cell currentCell, GameManager gameManager);
}
```

```csharp
// 1º en Precedencia: Evalúa el impacto del rayo sobre enemigos en la celda
public class ExplosionCollision : CollisionManager
{
    public override void ManageCollision(Entity self, Cell currentCell, GameManager gameManager)
    {
        var explosion = (Explosion)self;
        Enemy enemy = currentCell.GetEntity<Enemy>();

        if (enemy != null && enemy.IsAlive && !explosion.HasAlreadyHit(enemy))
        {
            explosion.MarkAsHit(enemy);
            enemy.TakeDamage(explosion.Damage, currentCell, gameManager);
        }
    }
}
```

```csharp
// 2º en Precedencia: Impide que dos entidades sólidas (Enemy-Enemy o Player-Enemy) compartan celda
public class EnemyCollision : CollisionManager
{
    public override bool CanEnter(Entity incoming, Cell targetCell)
    {
        if (incoming.BlocksMovement && targetCell.HasBlockingEntity())
            return false;

        return true;
    }

    public override void ManageCollision(Entity self, Cell currentCell, GameManager gameManager)
    {
        // El bloqueo físico ya ocurrió en CanEnter antes de entrar a la celda.
    }
}
```

```csharp
// 3º en Precedencia: Evalúa si la moneda es recolectada por Player o destruida por Greedy
public class CoinCollision : CollisionManager
{
    public override void ManageCollision(Entity self, Cell currentCell, GameManager gameManager)
    {
        var coin = (Coin)self;

        // Caso 1: El jugador pisa la moneda -> suma ganancias de la ronda y elimina la moneda
        Player player = currentCell.GetEntity<Player>();
        if (player != null)
        {
            player.AddEarnings(coin.Value);
            currentCell.RemoveEntity(coin);
            gameManager.OnCoinCollected(coin);
            return;
        }

        // Caso 2: Un enemigo sigue vivo en la celda -> solo si consume monedas (Greedy) la destruye
        Enemy enemy = currentCell.GetEntity<Enemy>();
        if (enemy != null && enemy.IsAlive && enemy.CanConsumeCoins)
        {
            currentCell.RemoveEntity(coin);
            gameManager.OnCoinDestroyed(coin);
        }
    }
}
```

---

## 4. Cómo defender este diseño en la entrega (SOLID + MVP)

* **Single Responsibility (SRP):**
  * `Cell` solo administra qué entidades están en esa coordenada y las mantiene ordenadas por precedencia.
  * Cada subclase de `CollisionManager` tiene una única razón para cambiar (`ExplosionCollision` para el daño de explosiones, `EnemyCollision` para la ocupación física de casillas, `CoinCollision` para la recolección/destrucción de monedas).
* **Open/Closed (OCP) y Liskov Substitution (LSP):**
  * Ningún `CollisionManager` pregunta `if (enemy is Greedy)` ni `if (enemy is Ghost)`. `CoinCollision` consulta la propiedad polimórfica `enemy.CanConsumeCoins`, y `ExplosionCollision` invoca el método virtual `enemy.TakeDamage(...)`. Si mañana agregan un enemigo nuevo que también roba monedas o reacciona distinto al daño, solo sobrescriben ese miembro en la nueva subclase sin modificar ninguna clase de colisión.
* **MVP estricto:**
  * Ninguna clase del Modelo (`Board`, `Cell`, `Entity`, `CollisionManager`) referencia a `MonoBehaviour`, `GameObject`, `Transform` ni a ningún `Presenter`.
  * `GameManager` notifica los cambios a `GamePresenter` / `ExecutePresenter`, y `UnityGameView` usa `entity.Precedence` (o el tipo de prefab) para asignar el `sortingOrder` visual y que el rayo siempre se dibuje por encima del enemigo y este por encima de la moneda.
