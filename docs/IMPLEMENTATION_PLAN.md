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
   - `Model` en C# puro (solo `UnityEngine.Vector2Int` y `UnityEngine.JsonUtility`; el núcleo del modelo debe poder testearse en Unity Test Framework EditMode sin escena activa).
   - `Services` en C# puro apoyados en `IHttpClient` / `UnityHttpClient` (`UnityWebRequest` no bloqueante) e `ITranslationCache` / `PlayerPrefsTranslationCache` (WebGL-safe).
   - `GameConfig` (`ScriptableObject` en `Resources/Config/GameConfig.asset`): almacena URL del proxy Gemini (`""` por defecto), timeouts (`5s`/`3s`), tema de trivia, URL base de MyMemory y `SimulateOffline` (cero API keys en el cliente).
4. **Grilla (`Board`) de 20×20 con celdas (`Cell`):**
   - `Board` almacena una matriz `Cell[,]` de tamaño `20 × 20` (`BoardWidth = 20`, `BoardHeight = 20`).
   - Cada `Cell` administra una `List<Entity>` que se mantiene ordenada automáticamente de forma ascendente por `Precedence` (`1 = Explosion`, `2 = Enemy / Player`, `3 = Coin`). Cuando una celda no tiene entidades activas, simplemente tiene `Entities.Count == 0` (`IsEmpty == true`, **sin clase `Air`**).
   - Varias entidades pueden coexistir en la misma `Cell` (`Explosion` + `Enemy`/`Player` + `Coin`), pero entidades sólidas (`BlocksMovement == true`, es decir `Player` y `Enemy`) jamás se superponen gracias a `EnemyCollision.CanEnter`. Además, existe máximo 1 `Coin` por celda: si `Board.SpawnEntity` recibe una `Coin` en una celda que ya contiene otra `Coin`, acumula su valor (`existingCoin.AddValue(newCoin.Value)`) en lugar de duplicarla.
5. **Movimiento y Controles:**
   - `Player` hereda de `Entity` (`Precedence => 2`, `BlocksMovement => true`). Usa `Direction: Vector2Int` (eliminando `IDirectionState` y sus 4 subclases).
   - Movimiento discreto celda a celda (`PlayerMoveCooldown = 0.12f` al mantener tecla o dirección táctil; pulsación discreta responde inmediato si `MoveCooldownRemaining <= 0f`).
   - `InputView` soporta teclado (`WASD` / Flechas), D-pad táctil en pantalla (visible en móvil o toggle) y gestos *swipe*.
6. **Explosiones en Cruz:**
   - Se disparan automáticamente cada `ExplosionCooldown` segundos centradas en `Player.Position`, cubriendo el centro y 4 brazos cardinales de largo `ExplosionRadius` (recortados a los límites del tablero `0..19`).
   - El daño a enemigos se aplica **una única vez por rayo**: `Explosion` (`Precedence => 1`) registra en un `HashSet<Enemy>` (`HasAlreadyHit` / `MarkAsHit`) a los enemigos ya impactados y permanece en `Board` durante `ExplosionDuration` (`0.10s`, un destello breve) solo para renderizado visual; mientras haya rayos activos (`ActiveExplosions.Count > 0`), el movimiento del `Player` queda bloqueado.
   - Las explosiones **no dañan al `Player`**.
   - **Destrucción de monedas quebradizas:** tanto la `Explosion` del jugador como la detonación del `Immolator` destruyen cualquier `Coin` en su área con `IsDestructibleByExplosion == true` (`IsBrittle == true`).
7. **Colisiones por Precedencia (`CollisionManager`):**
   - `CollisionManager` define `CanEnter(Entity incoming, Cell targetCell)` (por defecto `true`) y `ManageCollision(Entity self, Cell currentCell, GameManager gameManager)`.
   - Al entrar o spawnear una entidad en `Cell.AddEntity`, se ordena `entities` por `Precedence` y se llama `Cell.ResolveCollisions(gameManager)`, que itera un *snapshot* (`new List<Entity>(entities)`) verificando `entities.Contains(entity)` antes de invocar `entity.CheckCollision(this, gameManager)`.
   - `ExplosionCollision` (Precedencia 1): Daña a un `Enemy` vivo en la celda (si `!explosion.HasAlreadyHit(enemy)`) mediante `enemy.TakeDamage(...)` y destruye monedas con `IsDestructibleByExplosion == true` llamando `gameManager.OnCoinDestroyed(coin)`.
   - `EnemyCollision` (Precedencia 2): Bloquea preventivamente en `CanEnter` si `incoming.BlocksMovement && targetCell.HasBlockingEntity()`. Chocar con un enemigo no mata ni daña al jugador; simplemente impide compartir celda (`Enemy–Enemy` o `Player–Enemy`).
   - `CoinCollision` (Precedencia 3): Se evalúa después de `ExplosionCollision` y `EnemyCollision`. Si en la celda está el `Player`, suma `coin.Value` a `Player.RoundEarnings`, remueve la moneda y llama `gameManager.OnCoinCollected(coin)`. Si sigue vivo un enemigo con `CanConsumeCoins == true` (`Greedy`), destruye la moneda llamando `gameManager.OnCoinDestroyed(coin)` sin sumar oro al jugador. Si una `Explosion` mató al `Greedy` en el paso 1, el enemigo ya fue removido antes de `CoinCollision` y la moneda se salva.
8. **10 Enemigos (1 nuevo cada 5 rondas: R1, R6, R11, R16, R21, R26, R31, R36, R41, R46):**
   - `Basic`, `Evasive`, `Greedy`, `Tank`, `Ghost`, `Fast`, `Mimic`, `Immolator`, `ToothDecay` (reemplaza a `Slime`), `Teleporter` (reemplaza el placeholder `PlayerEntity`).
9. **Economía y Monedas:**
   - Ronda base `20s` (`GameBalanceConfig.BaseRoundDuration = 20f`; `+3s` por nivel de `Time`). **Alcance Etapa 2 (`spawnEnemies == false`):** al llegar a `0`, reinicia automáticamente la Ronda 1; **Alcance Etapa 3 (`spawnEnemies == true`, antes de Etapas 4–5):** suma `Player.Balance += Player.RoundEarnings`, dispara `OnRoundEnded` y avanza automáticamente a `CurrentRound + 1` (volviendo a `1` tras completar la Ronda 50). En **Etapa 5+**, al terminar la ronda con `DeferEarningsSettlement = true`, la Trivia define el delta final (`+25 ₩` / `-30 ₩` deuda si `G == 0`, o `2G` / `G/2` / `G` si `G > 0`).
   - Moneda del juego (`WonkaUiFactory.CurrencySymbol = "₩"`): `Bronze` (`5 ₩`), `Silver` (`15 ₩`), `Gold` (`50 ₩`) según tier del enemigo y `Luck`; `GoldenTicket` (`100 ₩`) con **1% fijo** de probabilidad por enemigo eliminado.
   - Costo exponencial de mejoras: `Mathf.RoundToInt(baseCost * Mathf.Pow(1.5f, level))`, bases `[Radius: 25, Time: 30, Speed: 40, Damage: 35, Luck: 30]`.
   - Impuestos cada 5 rondas (R5, R10, ..., R50): `Mathf.RoundToInt(100f * Mathf.Pow(1.6f, taxBlockIndex - 1))`.
   - Victoria al pagar el impuesto de la **Ronda 50**; Bancarrota (Game Over) si en cualquier cobro `Player.Balance < TaxManager.CurrentTax`.
10. **Servicios Externos con Fallback:**
    - `ITriviaService`: `FallbackTriviaService` intenta primero `GeminiTriviaService` (`POST` JSON al endpoint proxy serverless de `proxy-example/` con mapa `LANGUAGE_NAMES` explícito e instrucción estricta para pregunta y 4 opciones, timeout `5s`, tema `"Charlie and the Chocolate Factory and general knowledge"`, cero API keys en cliente) y ante offline/error/timeout/JSON inválido recurre transparentemente a `LocalJsonTriviaService` (`Resources/Data/trivia_bank.json` con `60` preguntas cubriendo `1–50` en ES y EN). Cuando el idioma activo no es `"es"` ni `"en"`, `LocalJsonTriviaService` (y/o `FallbackTriviaService` sin doble traducción) traducen pregunta y las 4 opciones desde `"en"` vía `ITranslationService.TranslateTextsAsync`. El jugador decide **Participar** o **Abstenerse** *antes* de ver la pregunta.
    - `ITranslationService`: `SupportedLanguages` define **10 idiomas** (`es`, `en`, `de`, `fr`, `it`, `pt`, `ru`, `zh-CN`, `ja`, `ko`) y expone `TranslateTextsAsync(...)` para textos dinámicos. `FallbackTranslationService` intenta `ApiTranslationService` (MyMemory `GET` en lotes `<= 420` chars con fallback individual por ítem si MyMemory colapsa `\n`, validación `{0}`/`{1}`/`{2}`, caché en memoria + `_dynamicTextCache` + `ITranslationCache`/`PlayerPrefsTranslationCache`) y ante fallo/offline/claves faltantes respalda limpiamente con `LocalTranslationService` (`Resources/Data/i18n_fallback.json` con `73` claves ES/EN incluyendo `pause.*`, idioma inicial `"es"`).
11. **Persistencia (`ISaveStorage` / `LocalStorage` vía `PlayerPrefs`):**
    - Guardado automático al **inicio de cada ronda** (post-tienda/impuestos).
    - Guarda `CurrentRound`, `Balance`, `NextTaxAmount`, `UpgradeLevels` (5 enteros) y `LanguageCode`.
    - Se borra automáticamente el guardado al producirse **Victoria** o **Bancarrota**.

---

## 2. Estructura de Carpetas y Namespaces (`ProyectoIntegrador/Assets/`)

```text
proxy-example/                        # Ejemplos serverless sin secretos embebidos (fuera de Assets/)
├── cloudflare-worker.js              # Worker CORS con env.GEMINI_API_KEY
├── vercel-api-trivia.js              # Función Vercel con process.env.GEMINI_API_KEY
└── README.md                         # Guía rápida de deploy

Assets/
├── Resources/
│   ├── Data/
│   │   ├── trivia_bank.json          # Banco local 60 preguntas (ES/EN, dificultad 1..50)
│   │   └── i18n_fallback.json        # Diccionario local ES/EN de 73 claves UI (incluye pause.*)
│   └── Config/
│       └── GameConfig.asset          # URL del proxy Gemini, timeouts (5s/3s), SimulateOffline (sin API keys)
├── Scenes/
│   └── SampleScene.unity             # Escena principal (GameBootstrapper + UnityGameView; objetivo final MainScene.unity)
├── Sprites/                          # Carpeta para PNGs personalizados de entidades (fallback procedural si está vacía)
└── Scripts/
    ├── IncrementalExplosions.Core.asmdef      # Model + Services + Presenters (C# puro; cubre Assets/Scripts/** excepto sub-asmdefs)
    ├── Model/
    │   ├── Config/
    │   │   ├── GameBalanceConfig.cs
    │   │   └── GameConfig.cs                  # ScriptableObject de endpoints/timeouts/modo offline
    │   ├── Grid/
    │   │   ├── Board.cs
    │   │   ├── Cell.cs
    │   │   ├── Entity.cs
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
    │   │   ├── UpgradeType.cs
    │   │   ├── StoreManager.cs
    │   │   ├── TaxManager.cs
    │   │   └── TriviaRewardCalculator.cs
    │   ├── Persistence/
    │   │   ├── SaveData.cs
    │   │   ├── ISaveStorage.cs
    │   │   └── LocalStorage.cs
    │   └── GameManager.cs
    ├── Services/
    │   ├── JsonFallbackUtility.cs            # Parser/serializador JSON puro para EditMode headless
    │   ├── Http/
    │   │   ├── HttpResponse.cs
    │   │   ├── IHttpClient.cs
    │   │   ├── UnityHttpClient.cs            # UnityWebRequest asíncrono no bloqueante (WebGL-safe)
    │   │   ├── ITranslationCache.cs
    │   │   └── PlayerPrefsTranslationCache.cs
    │   ├── Trivia/
    │   │   ├── TriviaQuestion.cs
    │   │   ├── ITriviaService.cs
    │   │   ├── LocalJsonTriviaService.cs     # Etapa 5 (DTOs + banco local 60 preguntas)
    │   │   ├── GeminiTriviaService.cs        # Etapa 6 (POST proxy sin API key, timeout 5s)
    │   │   └── FallbackTriviaService.cs      # Etapa 6 (GeminiTriviaService -> LocalJsonTriviaService)
    │   └── Translation/
    │       ├── ITranslationService.cs
    │       ├── SupportedLanguages.cs         # Etapa 6 (10 idiomas + NormalizeLanguageCode)
    │       ├── LocalTranslationService.cs    # Etapa 5+6 (DTOs + diccionario ES/EN 73 claves)
    │       ├── ApiTranslationService.cs      # Etapa 6+6.1 (MyMemory <= 420 chars + fallback por ítem + memoria + ITranslationCache)
    │       └── FallbackTranslationService.cs # Etapa 6+6.1 (ApiTranslationService -> LocalTranslationService)
    ├── Presenters/
    │   ├── IMenuView.cs
    │   ├── ITriviaView.cs
    │   ├── IGameView.cs
    │   ├── IPauseView.cs
    │   ├── IStoreView.cs
    │   ├── ITaxView.cs
    │   ├── IGameOverView.cs
    │   ├── MenuPresenter.cs
    │   ├── StoreItemDto.cs
    │   ├── GamePresenter.cs
    │   ├── ExecutePresenter.cs
    │   ├── InputPresenter.cs
    │   ├── PausePresenter.cs
    │   ├── RoundHubPresenter.cs
    │   └── GameOverPresenter.cs
    └── Views/
        ├── IncrementalExplosions.Views.asmdef     # Views + GameBootstrapper (depende de Core y UnityEngine.UI)
        ├── WonkaUiFactory.cs                     # Helpers internos compartidos de UI Wonka y CurrencySymbol = "₩"
        ├── GameBootstrapper.cs
        ├── GameLoopExecute.cs
        ├── InputView.cs
        ├── UnityMenuView.cs
        ├── UnityGameView.cs
        ├── UnityPauseView.cs
        ├── UnityTriviaView.cs
        ├── UnityStoreView.cs
        ├── UnityTaxView.cs
        └── UnityGameOverView.cs
Tests/
└── EditMode/
    ├── IncrementalExplosions.Tests.asmdef
    ├── Stage2CoreTests.cs                    # Núcleo de grilla, colisiones por precedencia, explosiones y presentadores
    ├── Stage3EnemyTests.cs                   # Los 10 subtipos de Enemy, hordas, drops y progresión de rondas
    ├── Stage4EconomyTests.cs                 # StoreManager, TaxManager, críticos por Luck, RoundHubPresenter y GameOverPresenter
    ├── Stage5LocalServicesAndFlowTests.cs    # TriviaRewardCalculator, LocalJsonTriviaService, LocalTranslationService, MenuPresenter y flujo completo offline
    ├── Stage6ApiServicesTests.cs             # Etapa 6+6.1 (10 tests: GameConfig, Gemini/Api/Fallback, TranslateTextsAsync, Pausa, 10 idiomas y MenuPresenter)
    └── PersistenceTests.cs                   # (Etapa 7)
```

---

## 3. Especificación Detallada de Clases (Contratos para el Swarm)

### 3.1. `Model.Config` y `Model.Grid`

#### `GameBalanceConfig` (estática)
- `public const int BoardWidth = 20;`
- `public const int BoardHeight = 20;`
- `public const float BaseRoundDuration = 20f;`
- `public const float PlayerMoveCooldown = 0.12f;`
- `public const float BaseExplosionCooldown = 1.6f;`
- `public const float ExplosionDuration = 0.10f;`
- `public const int BaseExplosionRadius = 2;`
- `public const int BaseExplosionDamage = 20;`
- `public const float WaveSpawnInterval = 0.2f;`
- `public const float EnemySpeedJitter = 0.07f;`
- `public const float BaseCritChance = 0.05f;`
- `public const float CritChancePerLuckLevel = 0.04f;`
- `public const float MaxCritChance = 0.60f;`
- `public const int RadiusPerLevel = 1;`
- `public const float TimePerLevel = 3f;`
- `public const float SpeedCooldownMultiplier = 0.88f;`
- `public const float MinExplosionCooldown = 0.30f;`
- `public const int DamagePerLevel = 12;`

#### `GameConfig : ScriptableObject` (`Assets/Resources/Config/GameConfig.asset`)
- `[CreateAssetMenu(fileName = "GameConfig", menuName = "Incremental Explosions/Game Config")]`
- **Constantes:** `DefaultResourcePath = "Config/GameConfig"`, `DefaultMyMemoryBaseUrl = "https://api.mymemory.translated.net/get"`, `DefaultTriviaTimeoutSeconds = 5f`, `DefaultTranslationTimeoutSeconds = 3f`, `DefaultTriviaTheme = "Charlie and the Chocolate Factory and general knowledge"`.
- **Propiedades:** `GeminiProxyUrl`, `TriviaTimeoutSeconds`, `TriviaTheme`, `TranslationApiBaseUrl`, `TranslationTimeoutSeconds`, `SimulateOffline` (valores por defecto: `geminiProxyUrl: ""`, `triviaTimeoutSeconds: 5`, `translationTimeoutSeconds: 3`, `simulateOffline: false`, sin API keys).
- **Métodos:** `ConfigureForRuntime(...)`, `static LoadFromResourcesOrNull()` (retorna `null` de forma segura en Mono *headless*), `static CreateRuntimeDefault()`.

#### `Cell`
- **Propiedades:**
  - `public Vector2Int Coordinates { get; }`
  - `public IReadOnlyList<Entity> Entities => entities;`
  - `public bool IsEmpty => entities.Count == 0;`
- **Constructor:** `public Cell(int x, int y)`
- **Métodos:**
  - `public bool CanEnter(Entity incoming)` — Delega a `incoming.CanEnterCell(this)`.
  - `public void AddEntity(Entity incoming, GameManager gameManager)` — Asigna `incoming.Position = Coordinates`, agrega a `entities`, ordena ascendentemente por `Precedence` (`1 = Explosion`, `2 = Enemy/Player`, `3 = Coin`) y ejecuta `ResolveCollisions(gameManager)`.
  - `public void RemoveEntity(Entity entity)` — Remueve `entity` de `entities`.
  - `public void ResolveCollisions(GameManager gameManager)` — Itera sobre un *snapshot* (`new List<Entity>(entities)`), verificando `entities.Contains(entity)` antes de invocar `entity.CheckCollision(this, gameManager)`.
  - `public T GetEntity<T>() where T : Entity` — Retorna la primera entidad de tipo `T` o `null`.
  - `public bool HasBlockingEntity()` — Retorna `true` si alguna entidad en `entities` tiene `BlocksMovement == true`.
  - `public void Clear()` — Limpia `entities`.

#### `Board`
- **Constantes y Propiedades:** `public const int DefaultWidth = 20; public const int DefaultHeight = 20; public int Width { get; } public int Height { get; }`
- **Atributos:** `private readonly Cell[,] cells;`
- **Métodos:**
  - `public Board(int width = DefaultWidth, int height = DefaultHeight)` — Inicializa cada posición `[x, y]` con `new Cell(x, y)`.
  - `public bool IsInside(Vector2Int pos)` — `pos.x >= 0 && pos.x < Width && pos.y >= 0 && pos.y < Height`.
  - `public Cell GetCell(Vector2Int pos)` / `public Cell GetCell(int x, int y)` — Hace *clamp* al rango `[0..Width-1, 0..Height-1]` y retorna la `Cell`.
  - `public bool TryMoveEntity(Entity entity, Vector2Int targetPos, GameManager gameManager)` — Retorna `false` si `!IsInside(targetPos)`, `currentCell == targetCell`, o `!targetCell.CanEnter(entity)`. Caso contrario, remueve de `currentCell` y llama `targetCell.AddEntity(entity, gameManager)`.
  - `public void SpawnEntity(Entity entity, Vector2Int pos, GameManager gameManager)` — Ignora si `!IsInside(pos)`. Si `entity is Coin newCoin` y `cell.GetEntity<Coin>() != null`, suma `existingCoin.AddValue(newCoin.Value)` y retorna (regla de máximo 1 `Coin` por celda); caso contrario llama `cell.AddEntity(entity, gameManager)`.
  - `public void RemoveEntity(Entity entity)` — Remueve `entity` de `GetCell(entity.Position)`.
  - `public void Clear()` — Llama `Clear()` en todas las celdas de `cells`.
  - *(Etapa 3 — helpers de enemigos y drops)*:
    - `public List<Cell> GetAdjacentValidCellsForEnemy(Vector2Int origin)`
    - `public Cell GetRandomCellWithoutBlockingEntity(Vector2Int? excludePos = null, System.Random rng = null)`
    - `public Cell GetRandomCoinDropCell(Vector2Int origin, System.Random rng = null)`

#### `Entity` (abstracta)
- **Propiedades y campos:**
  - `public Vector2Int Position { get; set; }`
  - `protected CollisionManager collisionManager;`
  - `public abstract int Precedence { get; }` (`1 = Explosion`, `2 = Enemy / Player`, `3 = Coin`)
  - `public virtual bool BlocksMovement => false;`
  - `public virtual bool CanConsumeCoins => false;`
  - `public virtual bool IsDestructibleByExplosion => false;`
- **Métodos:**
  - `public virtual bool CanEnterCell(Cell targetCell) => collisionManager == null || collisionManager.CanEnter(this, targetCell);`
  - `public void CheckCollision(Cell currentCell, GameManager gameManager) => collisionManager?.ManageCollision(this, currentCell, gameManager);`

#### `Player : Entity`
- **Propiedades:**
  - `public override int Precedence => 2;`
  - `public override bool BlocksMovement => true;`
  - `public Vector2Int Direction { get; set; } = Vector2Int.up;` (última dirección de input ingresada; usada también por `Mimic`).
  - `public int Balance { get; set; }` (dinero acumulado consolidado).
  - `public int RoundEarnings { get; set; }` (monedas recolectadas en la ronda actual $G$, sujetas a Trivia).
  - `public float MoveCooldownRemaining { get; set; }`
  - `public float ExplosionCooldownRemaining { get; set; }`
  - `public int ExplosionRadius { get; set; } = GameBalanceConfig.BaseExplosionRadius;`
  - `public int ExplosionDamage { get; set; } = GameBalanceConfig.BaseExplosionDamage;`
  - `public float ExplosionCooldown { get; set; } = GameBalanceConfig.BaseExplosionCooldown;`
  - `public int LuckLevel { get; set; }`
- **Constructor:** Asigna `collisionManager = new EnemyCollision();`.
- **Métodos:**
  - `public void AddEarnings(int amount) => RoundEarnings += amount;`
  - `public void ResetForRound(Vector2Int spawnPos)` — Asigna `Position = spawnPos`, `RoundEarnings = 0`, `MoveCooldownRemaining = 0f`, `ExplosionCooldownRemaining = ExplosionCooldown`.

#### `Coin : Entity`
- **Enum `CoinType`:** `Bronze = 5`, `Silver = 15`, `Gold = 50`, `GoldenTicket = 100`.
- **Propiedades:**
  - `public override int Precedence => 3;`
  - `public override bool IsDestructibleByExplosion => IsBrittle;`
  - `public CoinType Type { get; private set; }`
  - `public int Value { get; private set; }`
  - `public bool IsBrittle { get; set; }` (marcado `true` por `ToothDecay`; vuelve la moneda destruible por explosiones).
- **Constructor:** `public Coin(int value = 5, CoinType type = CoinType.Bronze)` — Asigna `collisionManager = new CoinCollision();`.
- **Métodos:** `public void AddValue(int extraValue) => Value += extraValue;`

#### `Explosion : Entity`
- **Propiedades:**
  - `public override int Precedence => 1;`
  - `public int Damage { get; }`
  - `public float RemainingTime { get; private set; }` (inicia en `GameBalanceConfig.ExplosionDuration = 0.10f`).
  - `public bool IsCritical { get; }`
  - `public bool IsExpired => RemainingTime <= ExpirationEpsilon;`
- **Constructor:** `public Explosion(int damage, float duration = GameBalanceConfig.ExplosionDuration, bool isCritical = false)` — Asigna `collisionManager = new ExplosionCollision();`.
- **Métodos:**
  - `public void Tick(float deltaTime) => RemainingTime -= deltaTime;`
  - `public bool HasAlreadyHit(Enemy enemy)` / `public void MarkAsHit(Enemy enemy)` (respaldados por `HashSet<Enemy>` para dañar máximo 1 vez por rayo).

---

### 3.2. `Model.Collisions`

#### `CollisionManager` (abstracta)
- `public virtual bool CanEnter(Entity incoming, Cell targetCell) => true;`
- `public abstract void ManageCollision(Entity self, Cell currentCell, GameManager gameManager);`

#### `ExplosionCollision : CollisionManager` *(Precedencia 1)*
- En `ManageCollision(Entity self, Cell currentCell, GameManager gameManager)`:
  - Castea `var explosion = self as Explosion;`.
  - Busca `Enemy enemy = currentCell.GetEntity<Enemy>();`: si `enemy != null && enemy.IsAlive && !explosion.HasAlreadyHit(enemy)`, ejecuta `explosion.MarkAsHit(enemy)`, captura `healthBefore = enemy.Health`, invoca `enemy.TakeDamage(explosion.Damage, currentCell, gameManager)`, calcula `dealt = Mathf.Max(0, healthBefore - Mathf.Max(0, enemy.Health))`, llama `gameManager?.RecordDamageDealt(dealt)` y si `dealt > 0` dispara `gameManager?.NotifyEnemyDamaged(currentCell.Coordinates, explosion.Damage)`.
  - Busca `Coin coin = currentCell.GetEntity<Coin>();`: si `coin != null && coin.IsDestructibleByExplosion`, ejecuta `currentCell.RemoveEntity(coin)` y `gameManager?.OnCoinDestroyed(coin)`.

#### `EnemyCollision : CollisionManager` *(Precedencia 2)*
- En `CanEnter(Entity incoming, Cell targetCell)`:
  - Si `incoming.BlocksMovement && targetCell.HasBlockingEntity()`, retorna `false` (impide superposición `Enemy–Enemy` o `Player–Enemy` sin dañar al jugador). En caso contrario retorna `true`.
- En `ManageCollision(Entity self, Cell currentCell, GameManager gameManager)`:
  - Sin efecto adicional (el bloqueo físico se resuelve preventivamente en `CanEnter`).

#### `CoinCollision : CollisionManager` *(Precedencia 3)*
- En `ManageCollision(Entity self, Cell currentCell, GameManager gameManager)`:
  - Castea `var coin = (Coin)self;`.
  - **Caso 1 (`Player` presente):** Si `Player player = currentCell.GetEntity<Player>()` no es `null`, ejecuta `player.AddEarnings(coin.Value)`, `currentCell.RemoveEntity(coin)`, `gameManager.OnCoinCollected(coin)` y retorna.
  - **Caso 2 (`Enemy` con `CanConsumeCoins == true` presente):** Si `Enemy enemy = currentCell.GetEntity<Enemy>()` cumple `enemy != null && enemy.IsAlive && enemy.CanConsumeCoins` (ej. `Greedy`), remueve la moneda (`currentCell.RemoveEntity(coin)`) y llama `gameManager.OnCoinDestroyed(coin)`. Si el enemigo murió en Precedencia 1 (`ExplosionCollision`), ya fue removido de `currentCell` y la moneda se salva.

---

### 3.3. `Model.Enemies` (10 Subtipos y Hordas)

#### `EnemyType` (enum)
`Basic`, `Evasive`, `Greedy`, `Tank`, `Ghost`, `Fast`, `Mimic`, `Immolator`, `ToothDecay`, `Teleporter`

#### `Enemy : Entity` (abstracta)
- **Propiedades:**
  - `public override int Precedence => 2;`
  - `public override bool BlocksMovement => true;`
  - `public virtual EnemyType Type => EnemyType.Basic;`
  - `public int Health { get; protected set; }`
  - `public int MaxHealth { get; protected set; }`
  - `public float Speed { get; protected set; }` (movimientos/seg; intervalo `1f / Speed`)
  - `public bool IsAlive => Health > 0;`
  - `public bool IsInvisible { get; protected set; }` (usado por `GhostEnemy`)
  - `public bool IsInvulnerable => IsInvisible;`
  - `public float MoveTimerValue => MoveTimer;`
  - `protected float MoveTimer { get; set; }`
  - `protected System.Random RandomSource { get; }`
- **Constructor:** `protected Enemy(int health, float speed, System.Random rng = null)` — Asigna `Health = MaxHealth = health`, `Speed = speed`, `RandomSource = rng ?? new System.Random()` y `collisionManager = new EnemyCollision()`.
- **Métodos:**
  - `public virtual void Tick(float deltaTime, GameManager gameManager)` — Acumula `MoveTimer`; mientras alcance `1f / Speed` y `IsAlive`, ejecuta `Behaviour(gameManager)`. Subclases como `GhostEnemy` e `ImmolatorEnemy` actualizan sus temporizadores propios antes de `base.Tick(...)`.
  - `public virtual void OnSpawned(GameManager gameManager) { }`
  - `public virtual void OnPlayerMoved(Vector2Int playerDirection, GameManager gameManager) { }`
  - `public virtual void ApplySpawnVariation(System.Random rng = null)` — Aplica jitter de velocidad `±7%` (`GameBalanceConfig.EnemySpeedJitter`, clamp `> 0.05f`) y un desfase aleatorio inicial de `MoveTimer` en `[0, 1f / Speed)` para evitar movimiento sincronizado en bloque.
  - `protected virtual void OnMoved(GameManager gameManager) { }`
  - `public virtual int GetCoinDropCount(System.Random rng)` (default `1`)
  - `public virtual CoinType RollCoinType(int luckLevel, System.Random rng)` (1% fijo de `GoldenTicket`, probabilidades base `Bronze`/`Silver`/`Gold` + `+4%` por nivel de `Luck`)
  - `public abstract void Behaviour(GameManager gameManager);`
  - `public virtual void TakeDamage(int damage, Cell cell, GameManager gameManager, bool dropCoins = true)` — Ignora si `!IsAlive || IsInvulnerable || damage <= 0`; resta `damage` a `Health` y si `Health <= 0`, llama `Die(cell, gameManager, dropCoins)`.
  - `protected virtual void Die(Cell cell, GameManager gameManager, bool dropCoins)` — Remueve `this` de `cell` (`cell?.RemoveEntity(this)`) y llama `gameManager?.OnEnemyKilled(this, dropCoins)`.
- **Helpers protegidos compartidos:** `GetValidCardinalMoves(Board)`, `TryMoveTo(Vector2Int, GameManager)`, `TryMoveRandomly(GameManager)`, `GetManhattanDistance(Vector2Int, Vector2Int)`, `FindNearestEntity<T>(Board, Func<T, bool>)`, `StepTowards(Vector2Int, GameManager)`, `StepAwayFrom(Vector2Int, GameManager)`.

#### Comportamiento exacto de los 10 enemigos

| Ronda Desbloqueo | Clase | Vida Base | Vel. (celdas/s) | Drop Base (monedas) | Comportamiento (`Behaviour` y reglas especiales) |
| :---: | :--- | :---: | :---: | :---: | :--- |
| **1** | `BasicEnemy` | 20 | 1.2 | 1 | Elige al azar una celda cardinal adyacente válida sin entidad sólida (`!cell.HasBlockingEntity()`) y se mueve allí (`TryMoveRandomly`). |
| **6** | `EvasiveEnemy` | 30 | 1.8 | 1–2 | Si distancia Manhattan al `Player` $\le 6$ (`FleeDistanceThreshold`), elige la celda adyacente válida que **maximiza** la distancia al `Player` (`StepAwayFrom`); si no, deambula como `BasicEnemy`. |
| **11** | `GreedyEnemy` | 30 | 1.8 | 1–2 | Sobrescribe `public override bool CanConsumeCoins => true;`. Busca la `Coin` más cercana en el `Board` (`FindNearestEntity<Coin>`) y se mueve hacia ella (`StepTowards`); al entrar a la `Cell`, `CoinCollision` consume la moneda si el `GreedyEnemy` sigue vivo tras `ExplosionCollision`. Si no hay monedas, deambula. |
| **16** | `TankEnemy` | 90 | 0.7 | 3–4 (mayor prob. Silver/Gold) | Se mueve lento con sesgo al centro (`StepTowards(center)` al 50% o `TryMoveRandomly`). Sobrescribe `BaseSilverChance => 0.45f` y `BaseGoldChance => 0.30f`. |
| **21** | `GhostEnemy` | 40 | 1.6 | 2 | Ciclo continuo: **3.0s visible** (`VisibleDuration = 3.0f`, `IsInvisible = false`) $\rightarrow$ **2.0s invisible** (`InvisibleDuration = 2.0f`, `IsInvisible = true`, inmune a daño de explosión en `TakeDamage`). En `ApplySpawnVariation`, randomiza su fase inicial dentro del ciclo completo de `5.0s`. Se mueve con `TryMoveRandomly`. |
| **26** | `FastEnemy` | 20 | 3.2 | 1–2 | Movimiento errático (`TryMoveRandomly`) a alta frecuencia (`3.2` celdas/s). |
| **31** | `MimicEnemy` | 45 | Reactivo (`0f` base) | 2 | Movimiento reactivo inmediato en **dirección opuesta (`-playerDirection`)** al ritmo exacto del `Player`: ctor `: base(health, 0f, rng)`, `Tick`/`Behaviour`/`ApplySpawnVariation` son *no-op*, y `OnPlayerMoved(playerDirection, gameManager)` ejecuta `TryMoveTo(Position - playerDirection, gameManager)` (respetando límites del tablero y `EnemyCollision.CanEnter`). |
| **36** | `ImmolatorEnemy` | 40 | 1.5 | 2 (si lo mata el jugador) | Expone `public float DetonationTimeRemaining { get; private set; } = 5.0f;` (`DefaultDetonationTime = 5.0f`, `DetonationRadius = 2`). En `ApplySpawnVariation`, randomiza `DetonationTimeRemaining` en `[4.2f, 5.8f]` (el constructor directo conserva `5.0f` determinista). Al llegar a `0`, detona en cruz radio `2`: **mata instantáneamente a todos los `Enemy` en esa cruz con `dropCoins: false`** (hace perder esas monedas), destruye `Coin` con `IsDestructibleByExplosion == true`, muere él mismo con `dropCoins: false` y notifica `gameManager.NotifyImmolatorDetonated(affectedCells)`. No daña al `Player`. |
| **41** | `ToothDecayEnemy` | 50 | 1.3 | 2–3 | Se mueve hacia la `Coin` normal (`!c.IsBrittle`) más cercana o aleatoriamente. En `OnSpawned` y `OnMoved` (y tras cada `Behaviour`), marca toda `Coin` en su celda o en las 4 celdas adyacentes cardinales con `coin.IsBrittle = true` (`IsDestructibleByExplosion == true`). |
| **46** | `TeleporterEnemy` | 55 | 1.7 | 3 | Se mueve aleatoriamente o evadiendo si distancia al `Player` $\le 4$ (`EvasiveDistanceThreshold`). Al recibir daño (`TakeDamage`) y **sobrevivir** (`IsAlive`), se teletransporta inmediatamente vía `Board.TryMoveEntity` a `Board.GetRandomCellWithoutBlockingEntity(Position, RandomSource)`. |

> **Escalado leve de vida por ronda (para que las mejoras de `Damage` sigan importando hasta R50):**
> `scaledHealth = Mathf.RoundToInt(baseHealth * (1f + Mathf.Max(0, round - unlockRound) * 0.04f))`

#### `RoundEnemiesData`, `IEnemyFactory` y `EnemyFactory`
- `RoundEnemiesData`:
  - `public const int MaxSimultaneousEnemies = 35;`
  - `public RoundEnemiesData(System.Random rng = null)`
  - `public int GetUnlockRound(EnemyType type)` — `1, 6, 11, 16, 21, 26, 31, 36, 41, 46`.
  - `public List<EnemyType> GetUnlockedTypes(int round)` — Todos los `EnemyType` con `GetUnlockRound(type) <= round`.
  - `public int GetWaveEnemyCount(int round, int waveIndex)` — `Mathf.Min(35, 4 + Mathf.FloorToInt(round * 0.65f) + waveIndex * 2)`.
  - `public Dictionary<EnemyType, int> BuildWave(int round, int waveIndex)` / `BuildWave(int round, int waveIndex, System.Random rng)` — Distribución ponderada hacia tipos recientes, garantizando al menos `1` ejemplar del tipo recién desbloqueado en su ronda de desbloqueo.
- `IEnemyFactory`:
  - `Enemy Create(EnemyType type, Vector2Int position, int round, System.Random rng = null, bool applyVariation = false);`
- `EnemyFactory : IEnemyFactory`:
  - `public EnemyFactory(RoundEnemiesData roundEnemiesData = null, System.Random defaultRng = null)`
  - `public int GetBaseHealth(EnemyType type)` / `public int GetScaledHealth(EnemyType type, int round)`
  - `public Enemy Create(EnemyType type, Vector2Int position, int round, System.Random rng = null, bool applyVariation = false)` — Cuando `applyVariation == true` (usado al spawnear hordas), invoca `enemy.ApplySpawnVariation(enemyRng)`.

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
- **Constante:** `public const float CostGrowthMultiplier = 1.5f;`
- **Enum `UpgradeType`:** `Radius`, `Time`, `Speed`, `Damage`, `Luck` (`Assets/Scripts/Model/Economy/UpgradeType.cs`).
- **Costos base:** `{ Radius: 25, Time: 30, Speed: 40, Damage: 35, Luck: 30 }`.
- **Fórmula de precio:** `GetCost(UpgradeType type) = Mathf.RoundToInt(GetBaseCost(type) * Mathf.Pow(CostGrowthMultiplier, GetLevel(type)))`.
- **Métodos:**
  - `public int GetLevel(UpgradeType type)`
  - `public int GetBaseCost(UpgradeType type)`
  - `public int GetCost(UpgradeType type)`
  - `public bool CanAfford(UpgradeType type, Player player)`
  - `public bool BuyUpgrade(UpgradeType type, Player player)` — Si `player != null && player.Balance >= cost`, descuenta `cost`, incrementa `levels[type]` y retorna `true`.
  - `public Dictionary<UpgradeType, int> ExportLevels()` / `public void LoadLevels(Dictionary<UpgradeType, int> saved)` / `public void Reset()`

#### `TaxManager`
- **Constantes y Propiedades:**
  - `public const int RoundsPerTax = 5;`
  - `public const int BaseTaxAmount = 100;`
  - `public const float TaxGrowthMultiplier = 1.6f;`
  - `public int CurrentTax { get; private set; }` (inicia en `100` para Bloque 1 / Ronda 5).
- **Métodos:**
  - `public int CalculateTaxForRound(int round)` — Bloque `k = Mathf.Max(1, Mathf.CeilToInt(round / (float)RoundsPerTax))`; `Mathf.RoundToInt(BaseTaxAmount * Mathf.Pow(TaxGrowthMultiplier, k - 1))` (R5: `$100`, R10: `$160`, R15: `$256`, R20: `$410`, R25: `$655`, R30: `$1049`, R35: `$1678`, R40: `$2684`, R45: `$4295`, R50: `$6872`).
  - `public bool IsTaxRound(int round) => round > 0 && round % RoundsPerTax == 0;`
  - `public int GetRoundsUntilNextTax(int currentRound)` — Retorna `0` si `IsTaxRound(currentRound)`, o `RoundsPerTax - (currentRound % RoundsPerTax)`.
  - `public bool CanAffordTax(Player player) => player != null && player.Balance >= CurrentTax;`
  - `public void SyncForRound(int round)` — Sincroniza `currentBlockIndex` y `CurrentTax` al saltar/cargar ronda.
  - `public bool TryPayTax(Player player)` — Si `CanAffordTax(player)`, descuenta `CurrentTax`, avanza al siguiente bloque (`CurrentTax = CalculateTaxForRound(currentBlockIndex * RoundsPerTax)`) y retorna `true`; si no, retorna `false` (dispara Bancarrota).
  - `public void Reset()` — Restaura bloque `1` y `CurrentTax = BaseTaxAmount` (`100`).

#### `TriviaRewardCalculator`
- **Constantes:**
  - `public const int ZeroEarningsCorrectBonus = 25;`
  - `public const int ZeroEarningsWrongPenalty = -30;`
- **Método:** `public int ApplyChoice(int roundEarnings, bool participated, bool isCorrect)`:
  - Si `!participated`: retorna `Mathf.Max(0, roundEarnings)` ($G$, o `0` si $G \le 0$).
  - Si `roundEarnings <= 0`: retorna `isCorrect ? ZeroEarningsCorrectBonus : ZeroEarningsWrongPenalty` (`+25` o `-30` permitiendo saldo negativo/deuda en `Player.Balance`).
  - Si `roundEarnings > 0`: retorna `isCorrect ? roundEarnings * 2 : roundEarnings / 2` ($2G$ o $G/2$ división entera).

---

### 3.5. `Model.GameManager` (Orquestador del Combate de Ronda)

- **Constantes:** `public const int MaxRound = 50;`, `public const int MinEnemySpawnDistanceFromPlayer = 3;`
- **Atributos/Propiedades:**
  - `public Board Board { get; }`
  - `public Player Player { get; }`
  - `public IEnemyFactory EnemyFactory { get; }`
  - `public RoundEnemiesData RoundEnemiesData { get; }`
  - `public StoreManager Store { get; }`
  - `public TaxManager Tax { get; }`
  - `public int CurrentRound { get; private set; }` (inicia en `1`)
  - `public int CurrentWaveIndex { get; private set; }`
  - `public int PendingWaveSpawnCount { get; }` (cantidad restante en la cola `pendingWaveSpawns` de la horda actual)
  - `public float RoundDuration { get; set; }` (`GameBalanceConfig.BaseRoundDuration = 20f`; escalado por mejora `Time`)
  - `public float RoundTimeRemaining { get; private set; }`
  - `public bool IsRoundActive { get; private set; }`
  - `public bool IsPaused { get; private set; }` (`false` fuera de ronda; cuando `true`, congela `Tick` y `TryMovePlayer`)
  - `public int TotalDamageDealtThisRound { get; private set; }`
  - `public bool AutoAdvanceOnRoundEnd { get; set; } = true;` (`RoundHubPresenter` lo fija en `false` para ceder el control entre rondas)
  - `public bool DeferEarningsSettlement { get; set; } = false;` (`RoundHubPresenter` lo fija en `true` cuando `ITriviaView` y `ITriviaService` están activos para liquidar ganancias tras la Trivia)
  - `public IReadOnlyList<Explosion> ActiveExplosions { get; }`
  - `public IReadOnlyList<Enemy> Enemies { get; }`
  - **Eventos C#:** `OnStateChanged`, `OnRoundStarted` (`Action<int>`), `OnExplosionTriggered` (`Action<IReadOnlyList<Vector2Int>>`), `OnExplosionTriggeredWithCrit` (`Action<IReadOnlyList<Vector2Int>, bool>`), `OnImmolatorDetonated` (`Action<IReadOnlyList<Vector2Int>>`), `OnCoinCollectedEvent` (`Action<Coin>`), `OnCoinDestroyedEvent` (`Action<Coin>`), `OnEnemyDamaged` (`Action<Vector2Int, int>`), `OnEnemyKilledEvent` (`Action<Enemy, bool>`), `OnRoundEnded` (`Action<int>`).
- **Métodos clave:**
  - `public GameManager(int width = Board.DefaultWidth, int height = Board.DefaultHeight, System.Random rng = null)`
  - `public void StartNewGame(bool spawnEnemies = true, float baseRoundDuration = GameBalanceConfig.BaseRoundDuration)` — Resetea `Store`, `Tax`, `Player.Balance = 0`, llama `ApplyUpgradesFromStore(baseRoundDuration)` e inicia Ronda 1 (`StartRound(1, false, spawnEnemies)`).
  - `public void LoadGame(SaveData data)` *(Etapa 7)* — Valida `data.IsValid()`, restaura los 5 niveles en `Store`, recalcula estadísticas con `ApplyUpgradesFromStore`, restaura `Player.Balance` (incluyendo deuda negativa) y `Tax.RestoreTax(CurrentRound, NextTaxAmount)`, e inicia `CurrentRound` limpia desde su segundo inicial (`LoadGame(SaveData, bool spawnEnemies = true, float baseRoundDuration = 20f)`).
  - `public SaveData ExportSaveData(string languageCode = "es")` *(Etapa 7)* — Genera el snapshot `SaveData` con ronda actual, saldo, próximo impuesto, niveles de mejoras e idioma activo.
  - `public void StartRound(int roundNumber = 1, bool spawnTestCoins = false, bool spawnEnemies = false)` — Resetea `IsPaused = false`, limpia `Board`, `ActiveExplosions`, `Enemies` y `pendingWaveSpawns`, resetea `TotalDamageDealtThisRound = 0`, fija `CurrentRound` (`1..MaxRound`), `CurrentWaveIndex = 0`, `RoundTimeRemaining = RoundDuration`, `IsRoundActive = true`, reinicia `Player` en `(width / 2, height / 2)` y lo spawnea vía `Board.SpawnEntity`. Si `spawnTestCoins == true` spawnea monedas de prueba; si `spawnEnemies == true` construye y mezcla la horda con Fisher-Yates en `pendingWaveSpawns`, spawnea **1 enemigo inmediato** (`applyVariation: true`) y programa el resto cada `WaveSpawnInterval` (`0.2s`) en celdas libres a distancia Manhattan $\ge 3$ del `Player`. Dispara `OnRoundStarted` y `OnStateChanged`.
  - `public void SetPaused(bool paused)` — Si `!IsRoundActive`, fija `IsPaused = false` y retorna; en caso contrario actualiza `IsPaused = paused` e invoca `OnStateChanged`.
  - `public void StopRound()` — Fija `IsRoundActive = false` y `IsPaused = false`, limpia `activeExplosions`, `enemies`, `pendingWaveSpawns`, ejecuta `Board.Clear()` (dejando el tablero limpio al volver al Menú Principal) e invoca `OnStateChanged`.
  - `public void JumpToRound(int roundNumber)` — Hace *clamp* `1..MaxRound`, llama `Tax.SyncForRound(clamped)` y ejecuta `StartRound(clamped, spawnTestCoins: false, spawnEnemies: true)` (usado por atajos de depuración).
  - `public void ApplyUpgradesFromStore(float baseRoundDuration = GameBalanceConfig.BaseRoundDuration)` — Recalcula `RoundDuration`, `Player.ExplosionRadius`, `Player.ExplosionDamage`, `Player.ExplosionCooldown` (clamp `ExplosionCooldownRemaining`) y `Player.LuckLevel` a partir de `Store.GetLevel(...)`.
  - `public float GetCritChance()` — `Mathf.Min(MaxCritChance, BaseCritChance + Player.LuckLevel * CritChancePerLuckLevel)`.
  - `public void RecordDamageDealt(int amount)` — Suma `Mathf.Max(0, amount)` a `TotalDamageDealtThisRound`.
  - `public void SettleRoundEarnings(int settledDelta)` — Suma `settledDelta` a `Player.Balance` (permite saldo negativo / deuda), resetea `Player.RoundEarnings = 0` e invoca `OnStateChanged`.
  - `public void NotifyEnemyDamaged(Vector2Int position, int damage)` — Si `damage > 0`, invoca `OnEnemyDamaged?.Invoke(position, damage)` (usado para el *Damage Pop* en `UnityGameView`).
  - `public void SetDebugRoundDuration(float duration, bool resetRemainingIfLargerOrChanged = false)` — Actualiza `RoundDuration` (mínimo `1f`) y ajusta/reinicia `RoundTimeRemaining` para pruebas en vivo desde `GameBootstrapper`.
  - `public void ApplyDebugPlayerStats(int explosionRadius, int explosionDamage, float explosionCooldown, int luckLevel)` — Actualiza las estadísticas activas de `Player` y ajusta `ExplosionCooldownRemaining` desde `GameBootstrapper`.
  - `public Enemy SpawnEnemy(EnemyType type, Vector2Int pos, bool applyVariation = false)` / `public bool SpawnEnemy(Enemy enemy, Vector2Int pos)` — Valida límites y ausencia de entidad bloqueante, agrega a `Enemies`, spawnea en `Board` e invoca `enemy.OnSpawned(this)`.
  - `public void Tick(float deltaTime)` — Si `!IsRoundActive || IsPaused`, retorna sin avanzar temporizador, explosiones, hordas ni enemigos. Decrementa `Player.MoveCooldownRemaining` y `Player.ExplosionCooldownRemaining` (clamp $\ge 0$). Actualiza `RemainingTime` de cada `Explosion` activa y remueve las expiradas (`IsExpired`) de `Board` y `ActiveExplosions`. Si `ExplosionCooldownRemaining <= 0f`, ejecuta `TriggerCrossExplosion()` y reinicia el cooldown a `Player.ExplosionCooldown`. Si `spawnEnemiesEnabled && PendingWaveSpawnCount > 0`, drena la cola `pendingWaveSpawns` cada `WaveSpawnInterval` (`0.2s`) spawneando enemigos con `applyVariation: true`. Actualiza `Tick(deltaTime, this)` sobre un snapshot de `Enemies` vivos; **solo cuando `spawnEnemiesEnabled && Enemies.Count == 0 && PendingWaveSpawnCount == 0`**, incrementa `CurrentWaveIndex` y prepara la siguiente horda. Decrementa `RoundTimeRemaining`: cuando llega a `<= 0f`, fija `IsRoundActive = false`; si `!AutoAdvanceOnRoundEnd`, suma `Player.Balance += Player.RoundEarnings` únicamente si `spawnEnemiesEnabled && !DeferEarningsSettlement` (cuando `DeferEarningsSettlement == true`, deja `RoundEarnings` intacto para Trivia y se liquida luego vía `SettleRoundEarnings`), dispara `OnRoundEnded(endedRound)` y retorna. Si `AutoAdvanceOnRoundEnd == true`, mantiene el auto-avance de Etapas 2–3. Dispara `OnStateChanged`.
  - `public List<Vector2Int> TriggerCrossExplosion()` — Sortea `bool isCritical = rng.NextDouble() < GetCritChance();` una vez por cruz (`damage = isCritical ? Player.ExplosionDamage * 2 : Player.ExplosionDamage`), genera `Explosion(damage, ExplosionDuration, isCritical)` en `Player.Position` y en los 4 brazos cardinales hasta `Player.ExplosionRadius` (solo dentro de `Board.IsInside`), las registra en `ActiveExplosions`, las spawnea con `Board.SpawnEntity` (disparando `ExplosionCollision` por precedencia) e invoca `OnExplosionTriggeredWithCrit(affectedCells, isCritical)` y `OnExplosionTriggered(affectedCells)`.
  - `public bool TryMovePlayer(Vector2Int direction)` — Verifica `!IsPaused`, `IsRoundActive`, `ActiveExplosions.Count == 0` (congela al jugador mientras duren los rayos), `direction != Vector2Int.zero`, `Player.MoveCooldownRemaining <= 0f`, `Board.IsInside(targetPos)` y `Board.TryMoveEntity(Player, targetPos, this)`. Si tiene éxito, fija `Player.MoveCooldownRemaining = GameBalanceConfig.PlayerMoveCooldown`, notifica `enemy.OnPlayerMoved(direction, this)` a todos los enemigos vivos (desplaza inmediatamente en `-direction` a `MimicEnemy`), invoca `OnStateChanged` y retorna `true`.
  - **Callbacks:** `NotifyImmolatorDetonated(IReadOnlyList<Vector2Int> cells)`, `OnCoinCollected(Coin)`, `OnCoinDestroyed(Coin)`, `OnEnemyKilled(Enemy, bool)` (remueve de `Enemies`; si `dropCoins == true`, genera monedas en `Board.GetRandomCoinDropCell(enemy.Position, rng)` usando `enemy.GetCoinDropCount(rng)` y `enemy.RollCoinType(Player.LuckLevel, rng)`, e invoca `OnEnemyKilledEvent`).

---

### 3.6. `Services` (HTTP, Caché, Trivia IA + Traducción + Persistencia)

#### Abstracciones HTTP y Caché (`Services/Http/`)
- **`HttpResponse`:** `{ bool IsSuccess; long StatusCode; string Body; string Error; bool IsTimeout; }`.
- **`IHttpClient` y `UnityHttpClient`:** `Task<HttpResponse> GetAsync(string url, float timeoutSeconds, CancellationToken ct = default)` y `Task<HttpResponse> PostJsonAsync(string url, string jsonBody, float timeoutSeconds, CancellationToken ct = default)`. `UnityHttpClient` envuelve `UnityWebRequest` (`Get` / `Post` con `UploadHandlerRaw` UTF-8 y `Content-Type: application/json`) usando `TaskCompletionSource` + `AsyncOperation.completed` (asíncrono no bloqueante compatible con WebGL).
- **`ITranslationCache` y `PlayerPrefsTranslationCache`:** `bool TryGet(string key, out string value)` y `void Set(string key, string value)` respaldados por `PlayerPrefs` (con try/catch seguro en Mono *headless*).

#### `ITriviaService` y Cadena de Fallback (`Services/Trivia/` + `proxy-example/`)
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
- **`LocalJsonTriviaService`:** Implementa `ITriviaService`. Constructor `LocalJsonTriviaService(string rawJson = null, System.Random rng = null, ITranslationService translationService = null)` (lee `Resources.Load<TextAsset>("Data/trivia_bank")` cuando `rawJson == null`; parsea `TriviaBankDto` / `TriviaEntryDto` / `TriviaLocalizedTextDto` mediante `UnityEngine.JsonUtility` con respaldo `JsonFallbackUtility` en C# puro para tests EditMode *headless*). Carga `60` preguntas curadas (12 por banda `1–10`, `11–20`, `21–30`, `31–40`, `41–50`) en ES y EN, filtra por rango cercano a `difficulty` ($\pm 5$, ampliando si hace falta), evita repetir la última pregunta usada, marca `IsFromFallback = true` y expone `QuestionCount` y `HasTranslator`. Normaliza `languageCode` con `SupportedLanguages.NormalizeLanguageCode`: usa `entry.es` o `entry.en` nativos para `"es"`/`"en"`, y para los otros 8 idiomas (`de, fr, it, pt, ru, zh-CN, ja, ko`) traduce pregunta y 4 opciones desde `"en"` vía `ITranslationService.TranslateTextsAsync`.
- **`GeminiTriviaService`:** Implementa `ITriviaService`. Constructor `(string proxyUrl, IHttpClient httpClient = null, float timeoutSeconds = 5f, string theme = DefaultTheme, Func<bool> isOfflineProvider = null)`. Envía `POST` JSON `{ "difficulty", "language", "theme" }` mediante `IHttpClient` al endpoint serverless de `proxy-example/` (`cloudflare-worker.js` o `vercel-api-trivia.js`, que leen `GEMINI_API_KEY` en servidor con CORS, mapa `LANGUAGE_NAMES` para los 10 idiomas e instrucción estricta para generar pregunta y 4 opciones en el idioma solicitado). Parsea `GeminiTriviaResponseDto` (vía `JsonUtility` + `JsonFallbackUtility`), valida `4` opciones no vacías y `correctIndex` en `0..3`, devuelve `TriviaQuestion` con `IsFromFallback = false` y lanza excepción ante offline, URL vacía, timeout, error HTTP o JSON inválido.
- **`FallbackTriviaService`:** Implementa `ITriviaService`. Constructor `(ITriviaService primary, ITriviaService fallback, ITranslationService translationService = null)`. Intenta `primary.GetQuestionAsync(...)` y ante cualquier fallo, excepción o payload inválido (respetando cancelación explícita de `ct`) delega transparentemente a `fallback` asegurando `IsFromFallback = true`; si `_translationService != null` y `_fallback` no cuenta ya con traductor propio (`!(_fallback is LocalJsonTriviaService local && local.HasTranslator)`), traduce pregunta y 4 opciones al idioma activo sin doble traducción.

#### `ITranslationService` y Cadena de Fallback (`Services/Translation/`)
```csharp
public interface ITranslationService
{
    string CurrentLanguage { get; }
    Task SetLanguageAsync(string languageCode, CancellationToken ct = default);
    string GetText(string key);
    Task<string[]> TranslateTextsAsync(IReadOnlyList<string> texts, string sourceLanguage, string targetLanguage, CancellationToken ct = default);
    event Action OnLanguageChanged;
}
```
- **`SupportedLanguages`:** Define `readonly struct LanguageOption(Code, ShortLabel, NativeName)` y `All` con los **10 idiomas soportados**: `es` (`ES`), `en` (`EN`), `de` (`DE`), `fr` (`FR`), `it` (`IT`), `pt` (`PT`), `ru` (`RU`), `zh-CN` (`ZH`), `ja` (`JA`), `ko` (`KO`), además de `NormalizeLanguageCode(string)`, `IsSupported(string)` y `GetShortLabel(string)`.
- **`LocalTranslationService`:** Implementa `ITranslationService`. Constructor `LocalTranslationService(string rawJson = null, string initialLanguage = "es")` (lee `Resources/Data/i18n_fallback.json` con `73` claves ES/EN —incluyendo `menu.translating`, `trivia.source_ai` y 6 claves `pause.*`— usando `TranslationCatalogDto` / `TranslationEntryDto` y moneda `"₩"`). Normaliza código, invoca `OnLanguageChanged`, hace fallback `idioma activo -> "es" -> "en" -> key`, expone `EntryCount`, `HasKey(string)`, `GetAllKeys()`, `GetSourceTextsForApi()`, `GetSpanishTextsForApi()`, `GetTextForLanguage(string, string)` y `TranslateTextsAsync` (retorna copia superficial sin llamadas de red).
- **`ApiTranslationService`:** Implementa `ITranslationService`. Constantes `DefaultApiBaseUrl`, `DefaultTimeoutSeconds = 3f`, `MaxChunkChars = 420`, `CacheKeyPrefix = "IE_WONKA_I18N_V1_"`. Constructor `(LocalTranslationService localCatalog, IHttpClient httpClient = null, ITranslationCache persistentCache = null, string apiBaseUrl = DefaultApiBaseUrl, float timeoutSeconds = 3f, Func<bool> isOfflineProvider = null)`. Para `"es"` usa catálogo local inmediatamente; para los otros 9 idiomas consulta caché en memoria $\rightarrow$ `persistentCache` (`IE_WONKA_I18N_V1_{lang}`, `CachedLanguageCatalogDto`) $\rightarrow$ MyMemory `GET` en lotes por salto de línea ($\le 420$ chars por query, `es|en` para `"en"` y `en|{lang}` para el resto, `MyMemoryResponseDto`), validando integridad de placeholders `{0}`/`{1}`/`{2}` (`ArePlaceholdersValid`) y respaldando por clave si se corrompen. Tanto `SetLanguageAsync` como `TranslateTextsAsync` (con caché en memoria `_dynamicTextCache` por `"{source}|{target}|{text}"`) aplican **fallback individual por ítem** (`TranslateSingleItemAsync`) si MyMemory colapsa `\n` (`lines.Length != chunk.Count`); `SetLanguageAsync` lanza si está offline o traduce 0 claves, y dispara `OnLanguageChanged`.
- **`FallbackTranslationService`:** Implementa `ITranslationService`. Constructor `(ITranslationService primary, LocalTranslationService fallback)`. Expone `IsUsingFallback`, delega `SetLanguageAsync` y `TranslateTextsAsync` a `_primary` (rethrowing solo si `ct.IsCancellationRequested`), resuelve claves faltantes por clave desde `fallback`, y ante cualquier error/timeout/offline cambia limpio al catálogo local ES/EN (o copia original en `TranslateTextsAsync`) sin lanzar ni mostrar claves crudas, disparando siempre `OnLanguageChanged`.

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
- **`LocalStorage : ISaveStorage`:** Serializa `SaveData` con `JsonUtility.ToJson` en `PlayerPrefs` bajo la clave `"IE_WONKA_SAVE_V1"` (y preferencia de idioma en `"IE_WONKA_LANG_V1"`) llamando a `PlayerPrefs.Save()` (en WebGL escribe directo en IndexedDB del navegador), con validación de frontera `SaveData.IsValid()` y respaldo seguro en memoria para tests Mono *headless*. Auto-guarda al iniciar cada ronda (incluyendo Ronda 1 al iniciar Nueva Partida y conservando el guardado si se vuelve al Menú Principal desde Pausa) y se limpia (`ClearSave()`) al ocurrir **Victoria**, **Bancarrota** o **Reinicio**.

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

#### Contratos de Presentadores, DTOs y Vistas
- **`StoreItemDto`:** DTO inmutable con `UpgradeType Type`, `string DisplayName`, `string Description`, `int Level`, `int Cost`, `bool CanAfford`.
- **`IMenuView` / `UnityMenuView`:** `Show()`, `Hide()`, `SetContinueEnabled(bool enabled)`, `SetLanguageLoading(bool isLoading)`, `UpdateTexts(Func<string, string> translate, string currentLanguage)`, eventos `OnNewGameClicked`, `OnContinueClicked`, `OnLanguageChanged(string lang)`. `UnityMenuView` renderiza la pantalla inicial Wonka con *Nueva Partida / New Game*, *Continuar / Continue*, un **menú desplegable colapsable (*Dropdown*)** con los **10 idiomas** de `SupportedLanguages.All` (`LanguageDropdownButton` mostrando `"{NativeName} ({ShortLabel})  ▼/▲"` + `LanguageDropdownOverlay` con cierre fuera/al elegir, resaltando el activo en oro `ActionGoldColor`, colapsando en `Hide()` y bloqueándose durante `SetLanguageLoading(true)` mostrando `menu.translating`). La carga de fuente en `WonkaUiFactory.LoadBuiltinFont()` intenta `Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Microsoft YaHei", "Meiryo", "Malgun Gothic", "Arial Unicode MS", "Arial" }, 24)` antes de `LegacyRuntime.ttf`/`Arial.ttf` para cubrir cirílico y CJK.
- **`MenuPresenter` (`IDisposable`):** Constructor `(IMenuView view, ITranslationService translationService, Action onNewGameRequested, Action onContinueRequested = null, Func<bool> hasSaveProvider = null)`. Expone `Show()`, `Hide()`, `SwitchLanguageAsync(string lang)` (con guarda de concurrencia `_isSwitchingLanguage`, `_view.SetLanguageLoading(true)` -> `await _translationService.SetLanguageAsync(lang)` -> `finally { SetLanguageLoading(false); UpdateTexts(...); }`) y `Dispose()`.
- **`IGameView` / `UnityGameView`:**
  - Interfaz `IGameView`: `Show()`, `Hide()`, `RenderBoard(Board board, Player player)`, `UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt)`, `ShowExplosionEffect(IReadOnlyList<Vector2Int> cells, bool isCritical)`, `ShowImmolatorDetonationEffect(IReadOnlyList<Vector2Int> cells)`, `ShowCoinCollectedEffect(Vector2Int position, int value)`, `ShowDamagePopup(Vector2Int position, int damage)`, `UpdateTexts(Func<string, string> translate)`, evento `OnPauseClicked`.
  - `UnityGameView` (adjunto a `GameBootstrapper` en `SampleScene.unity`): expone en el Inspector slots `[SerializeField]` opcionales para sprites de `Assets/Sprites/` (`playerSprite`, `explosionSprite`, `coinBronzeSprite`, `coinSilverSprite`, `coinGoldSprite`, `goldenTicketSprite`, `basicEnemySprite`, `evasiveEnemySprite`, `greedyEnemySprite`, `tankEnemySprite`, `ghostEnemySprite`, `fastEnemySprite`, `mimicEnemySprite`, `immolatorEnemySprite`, `toothDecayEnemySprite`, `teleporterEnemySprite`) con fallback procedural temático Wonka si alguno queda en `null`. Renderiza `GhostEnemy.IsInvisible` con alpha `0.25f`, pulso de advertencia en `ImmolatorEnemy` (`DetonationTimeRemaining <= 1.5f`) + overlay en `ShowImmolatorDetonationEffect`, tinte grisáceo en `Coin.IsBrittle`, explosiones críticas (`isCritical == true`) con tinte dorado, pulso `1.22f` y feedback `"CRIT!"`, **Damage Pop** animado (`0.4s` entrada / `0.7s` hold / `0.3s` salida, rojo con borde blanco), HUD izquierdo (`ROUND` + `TIME`), botón compacto de Pausa (`PauseButton` en `anchorMin (0.015f, 0.76f)`, `anchorMax (0.145f, 0.825f)`, localizado vía `pause.button`, disparando `OnPauseClicked`) y HUD derecho (`Balance` rojo si negativo + `RoundEarnings` verde, moneda `₩`, sin `DMG` visible).
- **`GamePresenter` / `ExecutePresenter`:** `GamePresenter` (`IDisposable`, ctor `(GameManager, IGameView, ITranslationService = null, Action onPauseRequested = null)`) expone `Show()`, `Hide()`, `RefreshView()`, suscribe a `OnExplosionTriggeredWithCrit`, `OnEnemyDamaged` (`ShowDamagePopup`), `OnLanguageChanged` (`UpdateTexts`) y `_view.OnPauseClicked` (`onPauseRequested`). `ExecutePresenter.Tick(float)` retorna sin efecto cuando `!_gameManager.IsRoundActive || _gameManager.IsPaused`.
- **`IPauseView` / `UnityPauseView` & `PausePresenter` (`IDisposable`):**
  - Interfaz `IPauseView`: `Show()`, `Hide()`, `UpdateTexts(Func<string, string> translate)`, eventos `OnResumeClicked`, `OnRestartClicked`, `OnMainMenuClicked`. `UnityPauseView` renderiza el modal centrado de pausa dentro de `UnityGameView.UiCanvasTransform` (`pause.title`, `pause.subtitle`, `pause.resume`, `pause.restart`, `pause.main_menu`).
  - `PausePresenter`: constructor `(GameManager gameManager, IPauseView view, Action onRestartRequested, Action onMainMenuRequested, ITranslationService translationService = null)`. Expone `IsPaused`, `TogglePause()`, `Pause()`, `Resume()`, `Hide()` y `Dispose()`. Al pulsar **Continuar** llama `Resume()` (`SetPaused(false)`); al pulsar **Reiniciar** oculta y reinicia Ronda 1; al pulsar **Menú Principal** oculta, llama `GameManager.StopRound()` y regresa al Menú Principal; oculta automáticamente ante `OnRoundStarted`/`OnRoundEnded`.
- **`RoundHubPresenter` (`IDisposable`):** Constructor `(GameManager, GamePresenter, IStoreView, ITaxView, GameOverPresenter, Func<float> getBaseRoundDuration = null, ITriviaView triviaView = null, ITriviaService triviaService = null, ITranslationService translationService = null)`. Fija `AutoAdvanceOnRoundEnd = false` y (cuando Trivia está cableada) `DeferEarningsSettlement = true`. Ante `OnRoundEnded(completedRound)` oculta `GamePresenter` y muestra `ITriviaView.ShowParticipationPrompt` **sin obtener pregunta todavía**; al abstenerse liquida `G` y abre Tienda; al participar llama `LoadCurrentTriviaQuestionAsync()`, muestra `ShowLoading` -> `ShowQuestion` -> `ShowResult` aplicando `TriviaRewardCalculator` (`+25 ₩` / `-30 ₩` deuda si `G == 0`) y `GameManager.SettleRoundEarnings`; luego Tienda localizada -> Impuestos cada 5 rondas -> `GameOverPresenter` (Bancarrota o Victoria R50) o siguiente ronda.
- **`GameOverPresenter` (`IDisposable`):** Constructor `(IGameOverView, Action onRestartRequested, Action onMainMenuRequested = null, ITranslationService translationService = null)`. Expone `ShowOutcome(bool isVictory, int finalRound, int finalBalance)` y `Hide()`; `OnRestartClicked` inicia nueva partida y `OnMainMenuClicked` regresa al Menú Principal (`MenuPresenter.Show()`).
- **`InputView` / `InputPresenter`:** `InputPresenter` acepta parámetro opcional `Action onPauseRequested = null` y expone `OnPauseInput()`. `InputView` captura teclado (`WASD`/Flechas), `Esc` o `P` ($\rightarrow$ `InputPresenter.OnPauseInput()`), botones táctiles (D-Pad UI con `SetControlsVisible(bool)` para ocultarse cuando hay modales abiertos), swipe táctil $\rightarrow$ invoca `InputPresenter.OnMoveInput(Vector2Int)`, además de teclas debug (`1–0` $\rightarrow$ `OnDebugJumpRound`, `+`/`-`, `PageUp`/`PageDown` o `F1`/`F2` $\rightarrow$ `OnDebugStepRound`).
- **`GameBootstrapper` (Composition Root):** Arranca siempre en el **Menú Principal** (`_menuPresenter.Show()`). Resuelve configuración efectiva desde `GameConfig` (`Resources/Config/GameConfig.asset` vía `LoadFromResourcesOrNull()`) más los campos `[Header("API & Fallback Overrides (Stage 6)")]` (`gameConfig`, `useInspectorApiOverrides`, `geminiProxyUrlOverride`, `triviaTimeoutSecondsOverride`, `translationTimeoutSecondsOverride`, `simulateOffline`), e instancia `UnityHttpClient`, `PlayerPrefsTranslationCache`, `LocalTranslationService` (`"es"`) -> `ApiTranslationService` -> `FallbackTranslationService`, `LocalJsonTriviaService(..., _translationService)` -> `GeminiTriviaService` -> `FallbackTriviaService(..., _translationService)` (con `IsOfflineSimulated()` en vivo y traducción dinámica de trivia para los 10 idiomas), `UnityMenuView`, `UnityPauseView`, `UnityTriviaView`, `UnityStoreView`, `UnityTaxView`, `UnityGameOverView` y `PausePresenter` (conectado a `GamePresenter`, `InputPresenter`, reinicio y menú principal, limpiado en `OnDestroy()`) sobre el `Canvas` compartido (`WonkaUiFactory.CurrencySymbol = "₩"`). Expone campos `[SerializeField]` de depuración en el Inspector (`startRound`, `roundDuration`, `startingBalance` y niveles `radiusLevel`, `timeLevel`, `speedLevel`, `damageLevel`, `luckLevel`) que se aplican al pulsar *Nueva Partida* y en vivo mediante `OnValidate()`.
- **`GameLoopExecute`:** `Update()` invoca `ExecutePresenter.Tick(Time.deltaTime)` solo cuando la fase de combate está activa.
- **`ITriviaView` / `UnityTriviaView`:** `Show()`, `Hide()`, `ShowParticipationPrompt(int round, int roundEarnings, int zeroCorrectBonus, int zeroWrongPenalty)`, `ShowLoading()`, `ShowQuestion(TriviaQuestion question, int roundEarnings)`, `ShowResult(bool participated, bool isCorrect, int settledDelta, int newBalance, bool usedFallback)` (`UnityTriviaView` destaca `trivia.source_ai` en cian cuando `!usedFallback` y `trivia.source_local` cuando `usedFallback`), `UpdateTexts(Func<string, string> translate)`, eventos `OnParticipateClicked`, `OnAbstainClicked`, `OnAnswerSelected(int index)`, `OnContinueClicked`.
- **`IStoreView` / `UnityStoreView`:** `Show()`, `Hide()`, `RenderStore(int balance, IReadOnlyList<StoreItemDto> items, int nextTaxAmount, int roundsUntilTax, int currentRound)`, `UpdateTexts(Func<string, string> translate)`, eventos `OnBuyUpgradeClicked(UpgradeType)`, `OnNextRoundClicked`.
- **`ITaxView` / `UnityTaxView`:** `Show()`, `Hide()`, `ShowTaxPayment(int requiredAmount, int playerBalance, bool canAfford, int round)`, `UpdateTexts(Func<string, string> translate)`, evento `OnConfirmTaxClicked`.
- **`IGameOverView` / `UnityGameOverView`:** `Show()`, `Hide()`, `RenderOutcome(bool isVictory, int finalRound, int finalBalance)`, `UpdateTexts(Func<string, string> translate)`, eventos `OnRestartClicked`, `OnMainMenuClicked`.

---

## 4. Plan de Ejecución por Swarm (Shards Sin Solapamiento de Archivos)

Una vez aprobado este plan, un coordinador puede lanzar un swarm con workers paralelos usando `workspace:"share"` (o secuenciales por dependencia) respetando estas fronteras de archivos:

1. **Worker 1 — `core-model` (Etapas 2, 3, 4, 6 Config/Pausa y 7.5 Modelo):**
   - **Archivos:** `Assets/Scripts/IncrementalExplosions.Core.asmdef`, `Assets/Scripts/Model/**`, `Assets/Resources/Config/GameConfig.asset`.
   - **Entregable:** `Board` (20×20 `Cell[,]`), `Cell` (`List<Entity>` ordenada por `Precedence`), `Entity` (propiedades polimórficas `Precedence`, `BlocksMovement`, `CanConsumeCoins`, `IsDestructibleByExplosion`), `Player`, `Coin`, `Explosion`, `CollisionManager` + 3 subclases (`ExplosionCollision`, `EnemyCollision`, `CoinCollision`), `Enemy` + 10 subclases (`Basic`, `Evasive`, `Greedy`, `Tank`, `Ghost`, `Fast`, `Mimic`, `Immolator`, `ToothDecay`, `Teleporter`), `RoundEnemiesData`, `EnemyFactory`, `StoreManager`, `TaxManager`, `TriviaRewardCalculator`, `GameConfig`, `SaveData`/`ISaveStorage`/`LocalStorage`, `GameManager` (con `IsPaused`, `SetPaused`, `StopRound`).

2. **Worker 2 — `external-services` (Etapas 5 y 6 Servicios + JSONs):**
   - **Archivos:** `Assets/Scripts/Services/**`, `Assets/Resources/Data/trivia_bank.json`, `Assets/Resources/Data/i18n_fallback.json`, `proxy-example/**`.
   - **Entregable:** `HttpResponse`, `IHttpClient`, `UnityHttpClient`, `ITranslationCache`, `PlayerPrefsTranslationCache`, `ITriviaService` (`LocalJsonTriviaService` en Etapa 5+6.1; `GeminiTriviaService` + `FallbackTriviaService` en Etapa 6+6.1 con traducción a los 10 idiomas), `SupportedLanguages` (10 idiomas), `ITranslationService` (`LocalTranslationService` en Etapa 5; `ApiTranslationService` con `_dynamicTextCache` + fallback individual de `\n` + `FallbackTranslationService` en Etapa 6+6.1), banco JSON de 60 preguntas (dificultad 1–50, ES/EN), diccionario ES/EN completo (`73` claves con `pause.*`) y `proxy-example/` (`cloudflare-worker.js`, `vercel-api-trivia.js`, `README.md`) con `LANGUAGE_NAMES` y cero claves embebidas.

3. **Worker 3 — `presenters-and-tests` (MVP Presentadores + EditMode Tests):**
   - **Archivos:** `Assets/Scripts/Presenters/**`, `Tests/EditMode/**`.
   - **Entregable:** `MenuPresenter`, `GamePresenter`, `ExecutePresenter`, `InputPresenter`, `PausePresenter`, `RoundHubPresenter`, `GameOverPresenter`, `StoreItemDto` + interfaces `I*View` (`IMenuView`, `IGameView`, `IPauseView`, `ITriviaView`, `IStoreView`, `ITaxView`, `IGameOverView`) + suite completa de tests EditMode (`Stage2CoreTests`, `Stage3EnemyTests`, `Stage4EconomyTests`, `Stage5LocalServicesAndFlowTests`, `Stage6ApiServicesTests` con 10 tests, etc.).

4. **Worker 4 — `unity-views-and-scene` (Vistas Unity, Temática Wonka, UI Responsiva y WebGL):**
   - **Archivos:** `Assets/Scripts/Views/**`, `Assets/Scripts/Views/IncrementalExplosions.Views.asmdef`, `Assets/Scenes/SampleScene.unity` (y `Assets/Sprites/` para sprites personalizados con fallback procedural).
   - **Entregable:** `WonkaUiFactory` (incluyendo fuente multi-escritura), `GameBootstrapper` (con `GameConfig`, overrides API, `PausePresenter` y traductor para Trivia), `GameLoopExecute`, `InputView` (teclado + `Esc`/`P` + D-pad táctil + swipe + debug), `UnityMenuView` (dropdown colapsable de 10 idiomas + estado de carga), `UnityGameView` (con `PauseButton`), `UnityPauseView`, `UnityTriviaView`, `UnityStoreView`, `UnityTaxView`, `UnityGameOverView` con `CanvasScaler` (*Scale With Screen Size*) responsivo para desktop y móvil y verificación de compilación WebGL.

---

## 5. Criterios de Aceptación y Verificación Final

- [ ] **Coherencia UML:** Cada clase, interfaz y relación en `integrador.drawio` coincide exactamente con el código bajo `Assets/Scripts/`.
- [ ] **Tests EditMode en verde:** Todos los tests en `Tests/EditMode/` pasan en Unity sin errores ni advertencias de compilación.
- [ ] **Verificación sin conexión (Etapa 5):** Con red desactivada o proxy inválido, el juego permite jugar rondas, responder trivia local acorde a la ronda (1–50), cambiar idioma ES/EN, comprar en tienda, pagar impuestos y guardar/cargar desde `LocalStorage`.
- [ ] **Verificación de 10 enemigos y reglas críticas:** Nunca se superponen 2 enemigos; `ToothDecay` vuelve quebradizas las monedas y las explosiones las destruyen; `Immolator` mata enemigos sin generar monedas; `GoldenTicket` tiene 1% de drop; en Ronda 50 al pagar el impuesto se muestra pantalla de Victoria.
- [ ] **Build WebGL:** Exportación limpia a WebGL sin claves secretas embebidas y jugable tanto con teclado como en viewport móvil táctil.
