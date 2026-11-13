# Plan de Implementación — *Incremental Explosions* (Wonka Edition)

> **Propósito del documento:** Especificación técnica completa, basada en `PROYECTO INTEGRADOR IAP 2026.docx.pdf`, `integrador.drawio` y `README.md`, diseñada para que un **swarm de agentes** pueda implementar las Etapas 2 a 8 de forma paralela, determinista y testeable sin ambigüedades.
>
> **Convención de idioma en código:** 100% de los namespaces, clases, enums, interfaces, métodos, propiedades, variables y tests en **inglés**. Los textos visibles al usuario usan claves de localización (ES/EN por defecto + traducción dinámica).

---

## 1. Decisiones de Diseño Acordadas

1. **Temática activa:** *Charlie and the Chocolate Factory* (Fábrica de Chocolate).
   - Grilla = salas de la fábrica; Explosiones en cruz = estallidos de caramelo/chocolate a presión; Monedas = chocolates (`Bronze`, `Silver`, `Gold`) + `GoldenTicket`; Impuestos = auditorías/mantenimiento de fábrica cada 5 rondas; `ToothDecay` añade mecánica temática destructiva sobre monedas.
2. **Escena Unity y Composition Root:** Escena única (`MainScene.unity`, o renombrando/reemplazando `SampleScene.unity`) con un `GameBootstrapper` (`MonoBehaviour`) que actúa como Composition Root: instancia los servicios, el modelo, los presentadores y conecta las vistas (paneles UI dentro de un único `Canvas` responsivo).
3. **MVP Estricto + SOLID:**
   - `Views` (`MonoBehaviour`) implementan interfaces `IMenuView`, `IGameView`, `ITriviaView`, `IStoreView`, `ITaxView`, `IGameOverView` más `InputView` y `GameLoopExecute`. No contienen reglas de negocio ni cálculos económicos.
   - `Presenters` en C# puro (sin heredar de `MonoBehaviour`).
   - `Model` y `Services` en C# puro (solo `UnityEngine.Vector2Int` y `UnityEngine.JsonUtility` / `UnityWebRequest` donde corresponda en la capa Unity/WebGL; el núcleo del modelo debe poder testearse en Unity Test Framework EditMode sin escena activa).
4. **Grilla (`Board`) de 20×20 con listas de entidades:**
   - `Board` almacena `List<Entity>[,]` de tamaño `20 × 20`.
   - Cuando una celda no tiene entidades activas, contiene el *Null Object* `Air` (nunca `null`). Al insertar una entidad real en una celda con `Air`, se remueve `Air`; al remover la última entidad real, se repone `Air`.
   - Varias entidades pueden coexistir en la misma celda (`Coin` + `Enemy` + `Explosion`, o `Player` + `Explosion`), **excepto dos `Enemy`**, lo cual `Board.CanMoveEnemyTo(Vector2Int)` / `Board.HasEnemyAt(Vector2Int)` prohíbe estrictamente.
5. **Movimiento y Controles:**
   - `Player` hereda de `Entity` (fusiona `Player` y `PlayerEntity`). Usa `Direction: Vector2Int` (eliminando `IDirectionState` y sus 4 subclases).
   - Movimiento discreto celda a celda (`MoveCooldown = 0.12s` al mantener tecla o dirección táctil; pulsación discreta responde inmediato si cooldown <= 0).
   - `InputView` soporta teclado (`WASD` / Flechas), D-pad táctil en pantalla (visible en móvil o toggle) y gestos *swipe*.
6. **Explosiones en Cruz:**
   - Se disparan automáticamente cada `ExplosionCooldown` segundos centradas en `Player.Position`, cubriendo el centro y 4 brazos cardinales de largo `Radius` (sin salirse del tablero `0..19`).
   - El daño a enemigos se aplica **instantáneamente una única vez** al crearse la explosión. Las entidades `Explosion` permanecen en `Board` durante `0.25s` solo para renderizado visual (no vuelven a dañar).
   - Las explosiones **no dañan al `Player`**.
   - **Destrucción de monedas quebradizas:** tanto la `Explosion` del jugador como la detonación del `Immolator` destruyen cualquier `Coin` en su área que tenga `IsBrittle == true`.
7. **Colisiones (`CollisionManager`):**
   - `EnemyCollision`: Chocar con un enemigo **no mata ni daña al jugador**; simplemente bloquea el movimiento hacia la celda ocupada por ese `Enemy`.
   - `CoinCollision`: Al entrar el `Player` a una celda con una o más `Coin`, las recoge, suma `coin.Value` a `Player.RoundEarnings`, notifica feedback visual/sonoro y las remueve del `Board`.
   - `ExplosionCollision`: Gestiona el impacto inicial de la explosión sobre `Enemy` (daño normal o crítico $\times 2$ según `Luck`) y sobre `Coin` con `IsBrittle == true`.
8. **10 Enemigos (1 nuevo cada 5 rondas: R1, R6, R11, R16, R21, R26, R31, R36, R41, R46):**
   - `Basic`, `Evasive`, `Greedy`, `Tank`, `Ghost`, `Fast`, `Mimic`, `Immolator`, `ToothDecay` (reemplaza a `Slime`), `Teleporter` (reemplaza el placeholder `PlayerEntity`).
9. **Economía y Monedas:**
   - Ronda base `20s` (`+3s` por nivel de `Time`).
   - Monedas normales: `Bronze` (`$5`), `Silver` (`$15`), `Gold` (`$50`) según tier del enemigo y `Luck`; `GoldenTicket` (`$100`) con **1% fijo** de probabilidad por enemigo eliminado.
   - Costo exponencial de mejoras: `Mathf.RoundToInt(baseCost * Mathf.Pow(1.5f, level))`, bases `[Radius: 25, Time: 30, Speed: 40, Damage: 35, Luck: 30]`.
   - Impuestos cada 5 rondas (R5, R10, ..., R50): `Mathf.RoundToInt(100f * Mathf.Pow(1.6f, taxBlockIndex - 1))`.
   - Victoria al pagar el impuesto de la **Ronda 50**; Bancarrota (Game Over) si en cualquier cobro `Player.Balance < TaxManager.CurrentTax`.
10. **Servicios Externos con Fallback:**
    - `ITriviaService`: `GeminiTriviaService` (llama a un proxy configurable Cloudflare Worker / Vercel, **sin API Key en el build WebGL**, timeout `5s`, dificultad `1..50`, idioma activo) + fallback automático a `LocalJsonTriviaService` (JSON local en `Resources/Data/trivia_bank.json` con ≥50 preguntas cubriendo 1–50 en ES y EN). El jugador decide **Participar** o **Abstenerse** *antes* de ver la pregunta.
    - `ITranslationService`: `ApiTranslationService` (MyMemory gratuita sin key, timeout `3s`, caché en memoria + `PlayerPrefs`) + fallback automático a `LocalTranslationService` (`Resources/Data/i18n_fallback.json` con claves ES/EN).
11. **Persistencia (`ISaveStorage` / `LocalStorage` vía `PlayerPrefs`):**
    - Guardado automático al **inicio de cada ronda** (post-tienda/impuestos).
    - Guarda `CurrentRound`, `Balance`, `NextTaxAmount`, `UpgradeLevels` (5 enteros) y `LanguageCode`.
    - Se borra automáticamente el guardado al producirse **Victoria** o **Bancarrota**.

---

## 2. Estructura de Carpetas y Namespaces (`ProyectoIntegrador/Assets/`)

```text
Assets/
├── Resources/
│   ├── Data/
│   │   ├── trivia_bank.json          # Banco local 50+ preguntas (ES/EN, dificultad 1..50)
│   │   └── i18n_fallback.json        # Diccionario local ES/EN de toda la UI
│   └── Config/
│       └── GameConfig.asset          # URL del proxy Gemini y parámetros de balance (sin API keys)
├── Scenes/
│   └── MainScene.unity               # Escena única con Canvas responsivo y paneles MVP
└── Scripts/
    ├── AssemblyDefinitions/
    │   ├── IncrementalExplosions.Core.asmdef      # Model + Services + Presenters (C# puro)
    │   └── IncrementalExplosions.Views.asmdef     # Views + GameBootstrapper (depende de Core)
    ├── Model/
    │   ├── Config/
    │   │   ├── GameBalanceConfig.cs
    │   │   └── UpgradeType.cs
    │   ├── Grid/
    │   │   ├── Board.cs
    │   │   ├── Entity.cs
    │   │   ├── Air.cs
    │   │   ├── Coin.cs
    │   │   ├── CoinType.cs
    │   │   ├── Explosion.cs
    │   │   └── Player.cs
    │   ├── Collisions/
    │   │   ├── CollisionManager.cs
    │   │   ├── ExplosionCollision.cs
    │   │   ├── CoinCollision.cs
    │   │   └── EnemyCollision.cs
    │   ├── Enemies/
    │   │   ├── Enemy.cs
    │   │   ├── EnemyType.cs
    │   │   ├── IEnemyFactory.cs
    │   │   ├── EnemyFactory.cs
    │   │   ├── RoundEnemiesData.cs
    │   │   └── Types/ (BasicEnemy.cs, EvasiveEnemy.cs, GreedyEnemy.cs, TankEnemy.cs,
    │   │               GhostEnemy.cs, FastEnemy.cs, MimicEnemy.cs, ImmolatorEnemy.cs,
    │   │               ToothDecayEnemy.cs, TeleporterEnemy.cs)
    │   ├── Economy/
    │   │   ├── StoreManager.cs
    │   │   ├── TaxManager.cs
    │   │   └── TriviaRewardCalculator.cs
    │   ├── Persistence/
    │   │   ├── SaveData.cs
    │   │   ├── ISaveStorage.cs
    │   │   └── LocalStorage.cs
    │   └── GameManager.cs
    ├── Services/
    │   ├── Trivia/
    │   │   ├── TriviaQuestion.cs
    │   │   ├── ITriviaService.cs
    │   │   ├── GeminiTriviaService.cs
    │   │   ├── LocalJsonTriviaService.cs
    │   │   └── FallbackTriviaService.cs
    │   └── Translation/
    │       ├── ITranslationService.cs
    │       ├── ApiTranslationService.cs
    │       ├── LocalTranslationService.cs
    │       └── FallbackTranslationService.cs
    ├── Presenters/
    │   ├── IAppNavigator.cs
    │   ├── MenuPresenter.cs
    │   ├── GamePresenter.cs
    │   ├── ExecutePresenter.cs
    │   ├── InputPresenter.cs
    │   ├── RoundHubPresenter.cs
    │   └── GameOverPresenter.cs
    └── Views/
        ├── GameBootstrapper.cs
        ├── GameLoopExecute.cs
        ├── InputView.cs
        ├── IMenuView.cs / UnityMenuView.cs
        ├── IGameView.cs / UnityGameView.cs
        ├── ITriviaView.cs / UnityTriviaView.cs
        ├── IStoreView.cs / UnityStoreView.cs
        ├── ITaxView.cs / UnityTaxView.cs
        └── IGameOverView.cs / UnityGameOverView.cs
Tests/
└── EditMode/
    ├── IncrementalExplosions.Tests.asmdef
    ├── BoardAndCollisionTests.cs
    ├── EnemyBehaviorTests.cs
    ├── EconomyAndTaxTests.cs
    ├── PersistenceTests.cs
    └── ServiceFallbackTests.cs
```

---

## 3. Especificación Detallada de Clases (Contratos para el Swarm)

### 3.1. `Model.Config` y `Model.Grid`

#### `Board`
- **Constantes:** `public const int Width = 20; public const int Height = 20;`
- **Atributos:** `private readonly List<Entity>[,] _grid;`
- **Métodos:**
  - `public Board()` — Inicializa cada celda `[x, y]` con una lista que contiene una instancia de `Air(new Vector2Int(x, y))`.
  - `public bool IsInside(Vector2Int pos)` — `pos.x >= 0 && pos.x < Width && pos.y >= 0 && pos.y < Height`.
  - `public IReadOnlyList<Entity> GetEntitiesAt(Vector2Int pos)` — Retorna la lista en `[pos.x, pos.y]` (si está fuera de rango, retorna lista vacía).
  - `public void AddEntity(Entity entity)` — Remueve `Air` de esa celda si existe y agrega `entity`. Actualiza `entity.Position`.
  - `public void RemoveEntity(Entity entity)` — Remueve `entity` de `[entity.Position.x, entity.Position.y]`; si queda vacía, inserta `Air`.
  - `public bool MoveEntity(Entity entity, Vector2Int targetPos)` — Verifica `IsInside(targetPos)`. Si `entity is Enemy && HasEnemyAt(targetPos)` retorna `false`. Caso contrario remueve de `entity.Position`, actualiza `entity.Position = targetPos` y agrega en `targetPos`.
  - `public bool HasEnemyAt(Vector2Int pos)` — Retorna `true` si alguna entidad en `pos` es `Enemy`.
  - `public List<Vector2Int> GetAdjacentEmptyForEnemy(Vector2Int origin)` — Devuelve las 4 celdas cardinales dentro de `Board` que no tienen `Enemy` ni `Player`.
  - `public Vector2Int? GetRandomCellWithoutEnemy(Vector2Int? excludePos = null)` — Usado para spawn y `Teleporter`.
  - `public void Clear()` — Resetea todas las celdas a `[Air]`.

#### `Entity` (abstracta)
- **Propiedades:** `public Vector2Int Position { get; set; }`
- **Constructor:** `protected Entity(Vector2Int position)`
- **Método:** `public abstract void CheckCollision(GameManager gameManager);`

#### `Air : Entity`
- *Null Object* para celdas sin entidades activas. `CheckCollision(GameManager)` no hace nada.

#### `Player : Entity`
- **Propiedades:**
  - `public Vector2Int Direction { get; set; }` (última dirección de input ingresada; default `Vector2Int.up`; usada también por `Mimic`).
  - `public int Balance { get; set; }` (dinero acumulado consolidado).
  - `public int RoundEarnings { get; set; }` (monedas recolectadas en la ronda actual $G$, sujetas a Trivia).
  - `public float MoveCooldownRemaining { get; set; }`
  - `public float ExplosionCooldownRemaining { get; set; }`
- **Métodos:**
  - `public void ResetForRound(Vector2Int spawnPos, float explosionCooldown)` — Resetea `RoundEarnings = 0`, `Position = spawnPos`, `ExplosionCooldownRemaining = explosionCooldown`.
  - `public override void CheckCollision(GameManager gameManager)` — Ejecuta `CoinCollision` (si hay monedas en `Position`) y respeta `EnemyCollision` al intentar moverse.

#### `Coin : Entity`
- **Enum `CoinType`:** `Bronze` (`$5`), `Silver` (`$15`), `Gold` (`$50`), `GoldenTicket` (`$100`).
- **Propiedades:**
  - `public CoinType Type { get; }`
  - `public int Value { get; }`
  - `public bool IsBrittle { get; set; }` (marcado `true` por `ToothDecay`; vuelve la moneda destruible por explosiones).
- **Método:** `public override void CheckCollision(GameManager gameManager)` — Delega a `CoinCollision` si el `Player` está en `Position`.

#### `Explosion : Entity`
- **Propiedades:**
  - `public int Damage { get; }`
  - `public bool IsCritical { get; }`
  - `public float RemainingVisualTime { get; set; }` (inicia en `0.25f`).
  - `public bool HasDealtDamage { get; set; }` (se marca `true` inmediatamente tras aplicar daño en `ExplosionCollision` para garantizar 1 solo impacto).
- **Método:** `public override void CheckCollision(GameManager gameManager)` — Si `!HasDealtDamage`, delega a `ExplosionCollision`.

---

### 3.2. `Model.Collisions`

#### `CollisionManager` (abstracta)
- `public abstract void ManageCollision(GameManager gameManager, Entity source);`

#### `ExplosionCollision : CollisionManager`
- Recibe la `Explosion` recién creada (o cada celda del patrón en cruz).
- Por cada entidad en `explosion.Position` (copia de la lista para evitar modificación concurrente):
  - Si `entity is Enemy enemy` y `!enemy.IsInvulnerable`: llama `enemy.TakeDamage(explosion.Damage, gameManager)` (si `enemy.Health <= 0`, ejecuta muerte + drop de monedas; si `enemy is Teleporter` y sobrevive, dispara teletransporte).
  - Si `entity is Coin coin` y `coin.IsBrittle`: remueve `coin` del `Board` (destruida).
- Marca `explosion.HasDealtDamage = true`.

#### `CoinCollision : CollisionManager`
- Busca todas las `Coin` en `gameManager.Player.Position`:
  - Suma `coin.Value` a `gameManager.Player.RoundEarnings`.
  - Remueve `coin` de `Board`.
  - Emite evento `OnCoinCollected(coin.Position, coin.Value)`.

#### `EnemyCollision : CollisionManager`
- Valida si el `Player` puede moverse a `targetPos`:
  - Si `Board.HasEnemyAt(targetPos)` es `true`, bloquea el movimiento del jugador (no hay daño al jugador ni Game Over).

---

### 3.3. `Model.Enemies` (10 Subtipos y Hordas)

#### `EnemyType` (enum)
`Basic`, `Evasive`, `Greedy`, `Tank`, `Ghost`, `Fast`, `Mimic`, `Immolator`, `ToothDecay`, `Teleporter`

#### `Enemy : Entity` (abstracta)
- **Propiedades:**
  - `public EnemyType Type { get; }`
  - `public int Health { get; protected set; }`
  - `public int MaxHealth { get; }`
  - `public float Speed { get; protected set; }` (movimientos/seg o intervalo `MoveInterval = 1f / Speed`)
  - `public bool IsInvisible { get; protected set; }`
  - `public bool IsInvulnerable => IsInvisible;`
  - `protected float MoveTimer { get; set; }`
- **Métodos:**
  - `public void Tick(float deltaTime, GameManager gameManager)` — Acumula `MoveTimer`; cuando alcanza `1f / Speed`, ejecuta `Behaviour(gameManager)`. Actualiza temporizadores propios (ej. `Ghost`, `Immolator`).
  - `public abstract void Behaviour(GameManager gameManager);`
  - `public virtual void TakeDamage(int amount, GameManager gameManager, bool dropCoins = true)` — Resta `Health`. Si `Health <= 0`, llama `Die(gameManager, dropCoins)`.
  - `protected virtual void Die(GameManager gameManager, bool dropCoins)` — Remueve de `Board` y `GameManager.Enemies`; si `dropCoins == true`, genera monedas según `CoinDropTier` y `Luck` (más 1% fijo de `GoldenTicket`).

#### Comportamiento exacto de los 10 enemigos

| Ronda Desbloqueo | Clase | Vida Base | Vel. (celdas/s) | Drop Base (monedas) | Comportamiento (`Behaviour` y reglas especiales) |
| :---: | :--- | :---: | :---: | :---: | :--- |
| **1** | `BasicEnemy` | 20 | 1.2 | 1 | Elige al azar una celda cardinal adyacente válida sin enemigo ni jugador y se mueve allí. |
| **6** | `EvasiveEnemy` | 30 | 1.8 | 1–2 | Si distancia Manhattan al `Player` $\le 6$, elige la celda adyacente válida que **maximiza** la distancia al `Player`; si no, deambula como `Basic`. |
| **11** | `GreedyEnemy` | 30 | 1.8 | 1–2 | Busca la `Coin` más cercana en el `Board` (distancia Manhattan). Se mueve hacia ella 1 paso cardinal; si pisa una celda con `Coin`, consume todas las `Coin` de esa celda (se eliminan sin sumar al jugador). Si no hay monedas, deambula. |
| **16** | `TankEnemy` | 90 | 0.7 | 3–4 (mayor prob. Silver/Gold) | Se mueve lento hacia casillas válidas (sesgo leve hacia el centro o aleatorio). Gran recompensa al morir. |
| **21** | `GhostEnemy` | 40 | 1.6 | 2 | Ciclo continuo: **3.0s visible** (`IsInvisible = false`) $\rightarrow$ **2.0s invisible** (`IsInvisible = true`, inmune a daño de explosión). Se mueve de forma errática. |
| **26** | `FastEnemy` | 20 | 3.2 | 1–2 | Movimiento errático como `Basic` pero a alta frecuencia (`3.2` celdas/s). |
| **31** | `MimicEnemy` | 45 | 2.0 | 2 | Cuando el `Player` realiza un movimiento válido con dirección `dir`, el `Mimic` intenta moverse exactamente en `dir` en su siguiente paso (respetando límites del tablero y sin superponerse a otro `Enemy`). |
| **36** | `ImmolatorEnemy` | 40 | 1.5 | 2 (si lo mata el jugador) | Inicia un temporizador de **5.0s** al spawnear. Al llegar a `0`, detona en cruz radio `2`: **mata instantáneamente a todos los enemigos en esa cruz con `dropCoins = false`** (hace perder esas monedas), destruye `Coin` con `IsBrittle == true`, y muere él mismo con `dropCoins = false`. No daña al `Player`. |
| **41** | `ToothDecayEnemy` | 50 | 1.3 | 2–3 | Se mueve aleatoriamente o hacia la `Coin` normal (`!IsBrittle`) más cercana. En cada paso (y al spawnear), toda `Coin` en su celda o en las 4 celdas adyacentes cardinales pasa a `coin.IsBrittle = true`. |
| **46** | `TeleporterEnemy` | 55 | 1.7 | 3 | Se mueve normalmente (evasivo suave). Al recibir daño (`TakeDamage`) y **sobrevivir** (`Health > 0`), se teletransporta inmediatamente a una celda aleatoria sin enemigo (`Board.GetRandomCellWithoutEnemy(Position)`). |

> **Escalado leve de vida por ronda (para que las mejoras de `Damage` sigan importando hasta R50):**
> `scaledHealth = Mathf.RoundToInt(baseHealth * (1f + (round - unlockRound) * 0.06f))`

#### `RoundEnemiesData` y `IEnemyFactory`
- `RoundEnemiesData`:
  - `public Dictionary<EnemyType, int> BuildWave(int round, int waveIndex)`
  - Tipos disponibles en ronda `R`: todos los `EnemyType` cuyo `UnlockRound <= R`.
  - Cantidad total por horda: `Mathf.Min(35, 4 + Mathf.FloorToInt(round * 0.65f) + waveIndex * 2)` (tope máximo 35 enemigos simultáneos en el tablero `20×20` para mantener jugabilidad).
  - Distribución ponderada: mayor peso a tipos recientes, garantizando al menos 1 ejemplar del tipo recién desbloqueado en rondas múltiplo de 5+1 (R6, R11, ..., R46).
- `EnemyFactory : IEnemyFactory`:
  - `public Enemy Create(EnemyType type, Vector2Int position, int round)`

---

### 3.4. `Model.Economy` y Balance Numérico (`GameBalanceConfig`)

#### Parámetros base del `Player` y Ronda
- `BaseRoundDuration = 20f` segundos; cada nivel de `Time` suma `+3f` segundos (`duration = 20f + timeLevel * 3f`).
- `BaseExplosionRadius = 2` celdas; cada nivel de `Radius` suma `+1` celda (`radius = 2 + radiusLevel`).
- `BaseExplosionCooldown = 1.6f` segundos; cada nivel de `Speed` multiplica por `0.88f`, con piso mínimo de `0.30f` (`cooldown = Mathf.Max(0.30f, 1.6f * Mathf.Pow(0.88f, speedLevel))`).
- `BaseExplosionDamage = 20`; cada nivel de `Damage` suma `+12` (`damage = 20 + damageLevel * 12`).
- `Luck`:
  - Probabilidad de golpe crítico ($\times 2$ daño): `Mathf.Min(0.60f, 0.05f + luckLevel * 0.04f)` (5% base hasta 60%).
  - Probabilidad de mejorar tier de moneda (`Bronze` $\rightarrow$ `Silver` $\rightarrow$ `Gold`): `+4%` por nivel de `Luck`.
  - **`GoldenTicket` ($100):** probabilidad fija del **1%** (`0.01f`) al morir cualquier enemigo con `dropCoins == true`.

#### `StoreManager`
- **Enum `UpgradeType`:** `Radius`, `Time`, `Speed`, `Damage`, `Luck`.
- **Costos base:** `{ Radius: 25, Time: 30, Speed: 40, Damage: 35, Luck: 30 }`.
- **Fórmula de precio:** `GetCost(UpgradeType type) = Mathf.RoundToInt(baseCost * Mathf.Pow(1.5f, levels[type]))`.
- **Métodos:**
  - `public int GetLevel(UpgradeType type)`
  - `public int GetCost(UpgradeType type)`
  - `public bool CanAfford(UpgradeType type, Player player)`
  - `public bool BuyUpgrade(UpgradeType type, Player player)` — Si alcanza `player.Balance >= cost`, descuenta, incrementa `levels[type]` y retorna `true`.
  - `public Dictionary<UpgradeType, int> ExportLevels()` / `public void LoadLevels(Dictionary<UpgradeType, int> saved)`

#### `TaxManager`
- **Propiedades:**
  - `public int CurrentTax { get; private set; }`
  - `public int RoundsPerTax => 5;`
- **Métodos:**
  - `public int CalculateTaxForRound(int round)` — Bloque `k = Mathf.CeilToInt(round / 5f)`; `Mathf.RoundToInt(100f * Mathf.Pow(1.6f, k - 1))` (R5: `$100`, R10: `$160`, R15: `$256`, R20: `$410`, R25: `$655`, R30: `$1049`, R35: `$1678`, R40: `$2684`, R45: `$4295`, R50: `$6872`).
  - `public bool IsTaxRound(int round) => round % 5 == 0 && round > 0;`
  - `public int GetRoundsUntilNextTax(int currentRound)` — Retorna `5 - (currentRound % 5)` (o `0` si ya es ronda de impuesto).
  - `public bool TryPayTax(Player player)` — Si `player.Balance >= CurrentTax`, descuenta `CurrentTax`, actualiza el próximo impuesto y retorna `true`; si no, retorna `false` (dispara Bancarrota).

#### `TriviaRewardCalculator`
- `public int ApplyChoice(int roundEarnings, bool participated, bool isCorrect)`:
  - Si `!participated`: retorna `roundEarnings` ($G$).
  - Si `isCorrect`: retorna `roundEarnings * 2` ($2G$).
  - Si `!isCorrect`: retorna `roundEarnings / 2` ($G/2$, división entera).

---

### 3.5. `Model.GameManager` (Orquestador del Combate de Ronda)

- **Atributos/Propiedades:**
  - `public Board Board { get; }`
  - `public Player Player { get; }`
  - `public StoreManager Store { get; }`
  - `public TaxManager Tax { get; }`
  - `public int CurrentRound { get; private set; }`
  - `public float RoundTimeRemaining { get; private set; }`
  - `public int TotalDamageDealtThisRound { get; private set; }` (para indicador opcional de daño del PDF Sección 6)
  - `public IReadOnlyList<Enemy> Enemies => _enemies;`
  - **Eventos C#:** `OnStateUpdated`, `OnExplosionSpawned(List<Vector2Int> cells, bool isCrit)`, `OnCoinCollected(Vector2Int pos, int value)`, `OnEnemyDied(Vector2Int pos)`, `OnRoundEnded(int roundNumber, int roundEarnings)`.
- **Métodos clave:**
  - `public void StartNewGame()` — Resetea `CurrentRound = 1`, `Player.Balance = 0`, `Store` a niveles `0`, `Tax` a ronda 5 (`$100`), inicia ronda 1.
  - `public void LoadGame(SaveData data)` — Restaura `CurrentRound`, `Player.Balance`, `Store` levels, `Tax.CurrentTax`, e inicia `CurrentRound`.
  - `public void StartRound(int roundNumber)` — Limpia `Board`, ubica `Player` en `(10, 10)`, calcula `RoundTimeRemaining` según mejora `Time`, resetea `waveIndex = 0` y spawnea la primera horda en celdas sin enemigo a distancia Manhattan $\ge 3$ del `Player`.
  - `public void Tick(float deltaTime)` — Decrementa `RoundTimeRemaining`. Si llega a `<= 0`, finaliza combate y dispara `OnRoundEnded`. Actualiza tiempo visual de `Explosion` activas (las elimina al vencer `0.25s`). Decrementa `Player.ExplosionCooldownRemaining`; si `<= 0`, dispara explosión en cruz y reinicia cooldown. Actualiza `Tick` de cada `Enemy`. Si `_enemies.Count == 0`, spawnea nueva horda (`waveIndex++`).
  - `public void TryMovePlayer(Vector2Int dir)` — Actualiza `Player.Direction = dir`. Si `MoveCooldownRemaining <= 0`, verifica `Board.IsInside(target)` y `EnemyCollision`: si no hay `Enemy`, mueve `Player`, resetea `MoveCooldownRemaining = 0.12f`, ejecuta `CoinCollision` y notifica a todos los `MimicEnemy` activos la dirección `dir`.

---

### 3.6. `Services` (Trivia IA + Traducción + Persistencia)

#### `ITriviaService` y Cadena de Fallback
```csharp
public class TriviaQuestion
{
    public string Question;
    public string[] Options; // 4 opciones
    public int CorrectIndex; // 0..3
    public int Difficulty;   // 1..50
    public bool IsFromFallback;
}

public interface ITriviaService
{
    Task<TriviaQuestion> GetQuestionAsync(int difficulty, string languageCode, CancellationToken ct = default);
}
```
- **`GeminiTriviaService`:** Envía `POST` vía `UnityWebRequest` al endpoint proxy configurado en `GameConfig.asset` (`{ "difficulty": 1..50, "language": "es"|"en", "theme": "Charlie and the Chocolate Factory / general knowledge" }`) con timeout `5s`. Parsea JSON validando que haya 4 opciones y `0 <= CorrectIndex < 4`.
- **`LocalJsonTriviaService`:** Carga `Resources/Data/trivia_bank.json`. Filtra por rango cercano a `difficulty` ($\pm 5$, ampliando si hace falta) e idioma activo, evitando repetir la última pregunta usada.
- **`FallbackTriviaService`:** Intenta `GeminiTriviaService`; ante excepción, HTTP error, JSON inválido o timeout, devuelve sin lanzar error una pregunta de `LocalJsonTriviaService`.

#### `ITranslationService` y Cadena de Fallback
```csharp
public interface ITranslationService
{
    string CurrentLanguage { get; }
    Task SetLanguageAsync(string languageCode, CancellationToken ct = default);
    string GetText(string key);
    event Action OnLanguageChanged;
}
```
- **`LocalTranslationService`:** Lee `Resources/Data/i18n_fallback.json` con todas las claves de UI en `es` y `en` (mínimo ~55 claves: menú, HUD, trivia, tienda, impuestos, fin de partida, nombres/descripciones de mejoras).
- **`ApiTranslationService`:** Usa las claves base en inglés/español y consulta MyMemory (`https://api.mymemory.translated.net/get?q=...&langpair=en|es`, timeout `3s`), cacheando resultados en diccionario en memoria y `PlayerPrefs` para no bloquear ni repetir llamadas.
- **`FallbackTranslationService`:** Si la API falla o expira el timeout, utiliza inmediatamente el diccionario local de `LocalTranslationService` sin dejar jamás textos vacíos o claves crudas en pantalla.

#### `ISaveStorage` / `LocalStorage`
```csharp
[Serializable]
public class SaveData
{
    public int CurrentRound;
    public int Balance;
    public int NextTaxAmount;
    public int RadiusLevel;
    public int TimeLevel;
    public int SpeedLevel;
    public int DamageLevel;
    public int LuckLevel;
    public string LanguageCode;
}

public interface ISaveStorage
{
    void Save(SaveData data);
    SaveData Load();
    bool HasSave();
    void ClearSave();
}
```
- **`LocalStorage : ISaveStorage`:** Serializa `SaveData` con `JsonUtility.ToJson` en `PlayerPrefs` bajo la clave `"IE_WONKA_SAVE_V1"` y llama `PlayerPrefs.Save()` (en WebGL escribe directo en IndexedDB del navegador).

---

### 3.7. `Presenters` y `Views` (Flujo Completo de Pantallas)

```text
[MenuPresenter] --(New / Continue)--> [GamePresenter + ExecutePresenter + InputPresenter]
      ^                                              |
      |                                      (RoundTime <= 0)
      |                                              v
      |                                    [RoundHubPresenter]
      |                            1. Trivia (Play/Skip antes de ver pregunta)
      |                            2. Store (comprar mejoras, ver próximo impuesto)
      |                            3. Tax (si Round % 5 == 0 -> Cobrar)
      |                              |-- Si falla cobro --> [GameOverPresenter: Bankruptcy]
      |                              |-- Si paga R50    --> [GameOverPresenter: Victory]
      |                              '-- Si sigue       --> Save(Round + 1) -> [GamePresenter]
      |                                              |
      +------------(Back to Menu / Restart)----------+
```

#### Contratos de Vistas e Interfaces
- **`IMenuView`:** `Show()`, `Hide()`, `SetContinueEnabled(bool)`, `UpdateTexts(Func<string, string> t)`, eventos `OnNewGameClicked`, `OnContinueClicked`, `OnLanguageChanged(string lang)`.
- **`IGameView`:** `Show()`, `Hide()`, `RenderBoard(Board board, Player player)`, `UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamage)`, `PlayExplosionVfx(List<Vector2Int> cells, bool isCrit)`, `PlayCoinVfx(Vector2Int pos, int value)`.
- **`InputView`:** Captura teclado (`WASD`/Flechas) + botones táctiles (D-Pad UI) + detección de swipe táctil $\rightarrow$ invoca `InputPresenter.OnDirectionInput(Vector2Int)`.
- **`GameLoopExecute`:** `Update()` invoca `ExecutePresenter.Tick(Time.deltaTime)` solo cuando la fase de combate está activa.
- **`ITriviaView`:** `Show()`, `Hide()`, `ShowParticipationPrompt(int roundEarnings)` (muestra $G$ y botones *Participar* / *Abstenerse* **sin mostrar la pregunta**), `ShowLoading()`, `ShowQuestion(TriviaQuestion q)`, `ShowResult(bool isCorrect, int newEarnings, bool usedFallback)`, eventos `OnParticipateClicked`, `OnAbstainClicked`, `OnAnswerSelected(int index)`, `OnContinueClicked`.
- **`IStoreView`:** `Show()`, `Hide()`, `RenderStore(int balance, IReadOnlyList<StoreItemDto> items, int nextTaxAmount, int roundsUntilTax)`, eventos `OnBuyUpgradeClicked(UpgradeType)`, `OnNextRoundClicked`.
- **`ITaxView`:** `Show()`, `Hide()`, `ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round)`, evento `OnConfirmTaxClicked`.
- **`IGameOverView`:** `Show()`, `Hide()`, `RenderOutcome(bool isVictory, int finalRound, int finalBalance)`, eventos `OnRestartClicked`, `OnMainMenuClicked`.

---

## 4. Plan de Ejecución por Swarm (Shards Sin Solapamiento de Archivos)

Una vez aprobado este plan, un coordinador puede lanzar un swarm con workers paralelos usando `workspace:"share"` (o secuenciales por dependencia) respetando estas fronteras de archivos:

1. **Worker 1 — `core-model` (Etapas 2, 3, 4 y 7.5 Modelo):**
   - **Archivos:** `Assets/Scripts/AssemblyDefinitions/IncrementalExplosions.Core.asmdef`, `Assets/Scripts/Model/**`.
   - **Entregable:** `Board` (20×20 `List<Entity>[,]`), `Entity`, `Air`, `Player`, `Coin`, `Explosion`, `CollisionManager` + 3 subclases, `Enemy` + 10 subclases (`Basic`, `Evasive`, `Greedy`, `Tank`, `Ghost`, `Fast`, `Mimic`, `Immolator`, `ToothDecay`, `Teleporter`), `RoundEnemiesData`, `EnemyFactory`, `StoreManager`, `TaxManager`, `TriviaRewardCalculator`, `SaveData`/`ISaveStorage`/`LocalStorage`, `GameManager`.

2. **Worker 2 — `external-services` (Etapas 5 y 6 Servicios + JSONs):**
   - **Archivos:** `Assets/Scripts/Services/**`, `Assets/Resources/Data/trivia_bank.json`, `Assets/Resources/Data/i18n_fallback.json`, `Assets/Scripts/Model/Config/GameConfig.cs`.
   - **Entregable:** `ITriviaService` (`GeminiTriviaService` + `LocalJsonTriviaService` + `FallbackTriviaService`), `ITranslationService` (`ApiTranslationService` + `LocalTranslationService` + `FallbackTranslationService`), banco JSON de ≥50 preguntas (dificultad 1–50, ES/EN) y diccionario ES/EN completo.
   - **Extra:** Carpeta `proxy-example/` (o doc breve) con un Cloudflare Worker mínimo de ejemplo para el proxy de Gemini.

3. **Worker 3 — `presenters-and-tests` (MVP Presentadores + EditMode Tests):**
   - **Archivos:** `Assets/Scripts/Presenters/**`, `Tests/EditMode/**`.
   - **Entregable:** `MenuPresenter`, `GamePresenter`, `ExecutePresenter`, `InputPresenter`, `RoundHubPresenter`, `GameOverPresenter`, `IAppNavigator` + interfaces `I*View` + suite completa de tests EditMode cubriendo `Board`, colisiones (`Explosion`, `Coin`, `Enemy`), comportamientos de los 10 enemigos (incluyendo `ToothDecay` + moneda quebradiza, `Immolator`, `Ghost`, `Teleporter`, `Mimic`), `StoreManager`, `TaxManager`, `LocalStorage` y fallbacks de Trivia/Traducción.

4. **Worker 4 — `unity-views-and-scene` (Vistas Unity, Temática Wonka, UI Responsiva y WebGL):**
   - **Archivos:** `Assets/Scripts/Views/**`, `Assets/Scripts/AssemblyDefinitions/IncrementalExplosions.Views.asmdef`, `Assets/Scenes/MainScene.unity` (y prefabs/sprites simples generados o configurados para la grilla 20×20 y temática Charlie & the Chocolate Factory).
   - **Entregable:** `GameBootstrapper`, `GameLoopExecute`, `InputView` (teclado + D-pad táctil + swipe), `UnityMenuView`, `UnityGameView`, `UnityTriviaView`, `UnityStoreView`, `UnityTaxView`, `UnityGameOverView` con `CanvasScaler` (*Scale With Screen Size*) responsivo para desktop y móvil, Build Settings con `MainScene.unity` y verificación de compilación WebGL.

---

## 5. Criterios de Aceptación y Verificación Final

- [ ] **Coherencia UML:** Cada clase, interfaz y relación en `integrador.drawio` coincide exactamente con el código bajo `Assets/Scripts/`.
- [ ] **Tests EditMode en verde:** Todos los tests en `Tests/EditMode/` pasan en Unity sin errores ni advertencias de compilación.
- [ ] **Verificación sin conexión (Etapa 5):** Con red desactivada o proxy inválido, el juego permite jugar rondas, responder trivia local acorde a la ronda (1–50), cambiar idioma ES/EN, comprar en tienda, pagar impuestos y guardar/cargar desde `LocalStorage`.
- [ ] **Verificación de 10 enemigos y reglas críticas:** Nunca se superponen 2 enemigos; `ToothDecay` vuelve quebradizas las monedas y las explosiones las destruyen; `Immolator` mata enemigos sin generar monedas; `GoldenTicket` tiene 1% de drop; en Ronda 50 al pagar el impuesto se muestra pantalla de Victoria.
- [ ] **Build WebGL:** Exportación limpia a WebGL sin claves secretas embebidas y jugable tanto con teclado como en viewport móvil táctil.
