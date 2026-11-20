# Incremental Explosions — Proyecto Integrador IAP 2026 (Piazza - Lutz)

## 1. Temática Activa e Identidad Visual
- **Temática:** *Charlie and the Chocolate Factory* (Fábrica de Chocolate).
- **Convención de código:** 100% de las clases, métodos, propiedades y namespaces en **inglés**.
- **Ambientación:** Grilla 2D ambientada en las salas de la fábrica de Wonka; las explosiones en cruz son estallidos de caramelo/chocolate a presión, las monedas son *Golden Tickets* / monedas de chocolate de distinto valor visual, y los impuestos cada 5 rondas son las auditorías/costos de mantenimiento de la fábrica.

---

## 2. Arquitectura MVP y Diseño Orientado a Objetos (`integrador.drawio`)

El sistema implementa **Model–View–Presenter (MVP)** estricto para desacoplar `MonoBehaviour` (Unity) de la lógica de negocio:

### Vistas (`Views` — `MonoBehaviour`)
- `IMenuView` / `UnityMenuView`: Menú principal (Nueva partida, Continuar, Idioma).
- `IGameView` / `UnityGameView`: Renderizado de la grilla, jugador, los 10 tipos de enemigos, explosiones, monedas y HUD (ronda, tiempo, saldo, ganancias), con slots `[SerializeField]` opcionales para sprites en `Assets/Sprites/` (y fallback procedural temático).
- `GameBootstrapper`: *Composition Root* de la escena con campos de depuración en el Inspector (`startRound`, `roundDuration` y niveles `radiusLevel`, `timeLevel`, `speedLevel`, `damageLevel`, `luckLevel`) aplicados al inicio y en vivo en Play Mode mediante `OnValidate()`.
- `InputView`: Captura de teclado (`WASD`/Flechas), controles táctiles en pantalla (D-Pad / swipe) y atajos de depuración para saltar de ronda en Play Mode (`1–0` rondas de desbloqueo, `+`/`-` paso de ronda).
- `GameLoopExecute`: Puente del `Update()` de Unity hacia `ExecutePresenter`.
- `ITriviaView` / `UnityTriviaView`: Pregunta de opción múltiple, ganancias en juego ($G$) y opción de plantarse.
- `IStoreView` / `UnityStoreView`: Niveles y costos exponenciales de mejoras, próximo impuesto y rondas restantes.
- `ITaxView` / `UnityTaxView`: Cobro obligatorio cada 5 rondas.
- `IGameOverView` / `UnityGameOverView`: Pantalla final diferenciando **Victoria** (pagar impuesto de ronda 50) y **Bancarrota** (Game Over).

### Presentadores (`Presenters` — C# puro)
- `MenuPresenter`: Coordina inicio/carga de partida y cambio de idioma mediante `ITranslationService`.
- `GamePresenter`, `ExecutePresenter`, `InputPresenter`: Sincronizan el ciclo de juego, colisiones y movimiento del `Player`.
- `RoundHubPresenter`: Orquesta el flujo entre rondas (**Trivia $\rightarrow$ Tienda $\rightarrow$ Impuestos $\rightarrow$ Guardado**).
- `GameOverPresenter`: Gestiona el fin de partida y reinicio.

### Modelo y Servicios (`Model` & `Services` — C# puro)
- **Grilla y Entidades:**
  - `Board` (20×20) y `Cell`: `Board` administra una matriz `Cell[,]` (20×20). Cada `Cell` mantiene una `List<Entity>` ordenada automáticamente por `Precedence` (`1 = Explosion`, `2 = Enemy / Player`, `3 = Coin`); una celda vacía simplemente tiene `Entities.Count == 0` (`IsEmpty == true`, sin clase `Air`). Máximo 1 `Coin` por celda (si se genera otra en la misma celda, acumula su valor) y máximo 1 entidad sólida (`BlocksMovement == true`) por celda.
  - `Entity` (abstracta): `Position` (`Vector2Int`), propiedades polimórficas (`Precedence`, `BlocksMovement`, `CanConsumeCoins`, `IsDestructibleByExplosion`) y métodos `CanEnterCell(Cell)` / `CheckCollision(Cell, GameManager)`. Subclases: `Player`, `Enemy`, `Coin`, `Explosion`.
  - `Player`: Hereda de `Entity` (`Precedence => 2`, `BlocksMovement => true`), con `Direction: Vector2Int`, `Balance`, `RoundEarnings`, `MoveCooldownRemaining`, `ExplosionCooldownRemaining`, `ExplosionRadius`, `ExplosionDamage` y `ExplosionCooldown`. Movimiento discreto celda a celda (`0.12s` cooldown).
  - `CollisionManager` (abstracta): `CanEnter(Entity, Cell)` y `ManageCollision(Entity, Cell, GameManager)`. Subclases: `ExplosionCollision`, `EnemyCollision`, `CoinCollision`. Cada `Cell` ejecuta `ResolveCollisions(GameManager)` sobre un *snapshot* ordenado por `Precedence` (`1 -> 2 -> 3`). Chocar con un enemigo bloquea el paso mediante `EnemyCollision` sin matar al jugador.
- **Economía:**
  - `StoreManager`: Gestiona el nivel y costo exponencial de las 5 mejoras (`Radius`, `Time`, `Speed`, `Damage`, `Luck`).
  - `TaxManager`: Calcula el impuesto cada 5 rondas (base inicial 100 monedas, escalado progresivo `100 * 1.6^(bloque-1)`) y verifica solvencia.
- **Servicios Externos con Fallback:**
  - `ITriviaService`: `GeminiTriviaService` (vía proxy ligero Cloudflare Worker / Vercel para no exponer la API Key en el cliente WebGL) + `LocalJsonTriviaService` (banco local JSON clasificado por dificultad 1–50 ante corte de red, timeout o error).
  - `ITranslationService`: `ApiTranslationService` (API pública sin clave como MyMemory con caché en memoria/`PlayerPrefs`) + `LocalTranslationService` (diccionario local de respaldo ES/EN).
- **Persistencia (`ISaveStorage` / `LocalStorage` vía `PlayerPrefs`):**
  - **Punto de recuperación documentado:** Se guarda automáticamente **al inicio de cada ronda** (inmediatamente después de cerrar la tienda/impuestos de la ronda previa) y se limpia al ocurrir **Victoria** o **Bancarrota**.
  - **Datos persistidos:** Ronda actual, dinero disponible (`Balance`), valor del próximo impuesto (`CurrentTax`) y nivel de cada una de las 5 mejoras. Al cargar, la ronda se reconstruye limpia desde su segundo inicial.

---

## 3. Progresión de Enemigos (10 Tipos — 1 nuevo cada 5 rondas)

Ningún enemigo puede superponerse con otro en la misma casilla de `Board`.

| Ronda | Clase (`Enemy`) | Temática Wonka | Vida | Velocidad | Comportamiento (`Behaviour()`) |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | `BasicEnemy` | Choco-Mite | Baja (`20`) | `1.2` | Deambula aleatoriamente por casillas adyacentes válidas. |
| **6** | `EvasiveEnemy` | Sour Dodger | Media (`30`) | `1.8` | Se aleja del `Player` cuando la distancia Manhattan es $\le 6$. |
| **11** | `GreedyEnemy` | Golden Glutton | Media (`30`) | `1.8` | `CanConsumeCoins => true`: busca la `Coin` más cercana en el `Board` y la destruye al pisarla. |
| **16** | `TankEnemy` | Fudge Golem | Muy Alta (`90`) | `0.7` | Movimiento lento con leve sesgo al centro; suelta `3–4` monedas (mayor prob. `Silver`/`Gold`). |
| **21** | `GhostEnemy` | Cotton Phantom | Media (`40`) | `1.6` | Alterna intervalos regulares (`3.0s` visible / `2.0s` invisible e inmune al daño). |
| **26** | `FastEnemy` | Espresso Bean | Baja (`20`) | `3.2` | Movimiento errático básico a alta velocidad de casillas/seg. |
| **31** | `MimicEnemy` | Mirror Taffy | Media (`45`) | Reactivo (`Player`) | Se mueve de forma reactiva en la **dirección opuesta (`-direction`)** en el mismo instante y ritmo en que se mueve el `Player` (`OnPlayerMoved`). |
| **36** | `ImmolatorEnemy` | Pop-Rock Bomb | Media (`40`) | `1.5` | Detona a los `5.0s` en cruz radio `2`: elimina enemigos cercanos **sin que generen monedas**, destruye monedas quebradizas y no daña al `Player`. |
| **41** | `ToothDecayEnemy` | Cavity Crunch | Media (`50`) | `1.3` | Al spawnear o moverse, marca toda `Coin` en su celda o en las 4 adyacentes cardinales como quebradiza (`IsBrittle = true`). |
| **46** | `TeleporterEnemy` | WonkaVision | Media (`55`) | `1.7` | Al recibir daño no letal, se teletransporta a una celda aleatoria sin entidad bloqueante. |

---

## 4. Mejoras de la Tienda (`StoreManager`)

1. **`Radius` (Radio):** Aumenta en casillas la longitud de los brazos en cruz de `Explosion`.
2. **`Time` (Tiempo):** Suma segundos al temporizador base de cada ronda.
3. **`Speed` (Velocidad):** Reduce el enfriamiento entre explosiones automáticas del jugador.
4. **`Damage` (Daño):** Aumenta los puntos de vida que quita cada impacto de explosión.
5. **`Luck` (Suerte):** Aumenta la probabilidad de golpe crítico ($\times 2$ daño) y de generar monedas de mayor denominación.

---

## 5. Hoja de Ruta y Entregables

- [x] **Etapa 1 — Diseño y planificación:** Temática, 10 enemigos, arquitectura MVP y diagrama de clases (`integrador.drawio`).
- [x] **Etapa 2 — Núcleo del juego:** `Board` (`Cell[,]` 20×20), `Entity`, `Player` (`Vector2Int`), `Explosion` en cruz, `CollisionManager` por precedencia y temporizador de rondas (`20s`; en Etapa 2, antes de Etapas 4–5, al llegar a `0` reinicia la Ronda 1).
- [x] **Etapa 3 — Enemigos y combate:** Los 10 subtipos de `Enemy`, hordas escalonadas (`WaveSpawnInterval = 0.2s`, `PendingWaveSpawnCount`, variación al spawnear en `ApplySpawnVariation`, `RoundEnemiesData`, `IEnemyFactory`/`EnemyFactory`), recolección y drops de `Coin`, slots `[SerializeField]` de sprites en `Assets/Sprites/` sobre `UnityGameView`, parámetros debug en Inspector (`GameBootstrapper`) y progresión continua de rondas en Play Mode.
- [ ] **Etapa 4 — Progresión y economía:** `StoreManager`, `TaxManager`, condiciones de victoria (ronda 50) y bancarrota.
- [ ] **Etapa 5 — Versión local completa (Hito 17/11):** Flujo completo de pantallas con `LocalJsonTriviaService` y `LocalTranslationService`.
- [ ] **Etapa 6 — Integración de APIs (Hito 20/11 - Preliminar):** `GeminiTriviaService` y `ApiTranslationService` con fallback transparente.
- [ ] **Etapa 7–9 — Persistencia, WebGL y Entrega Final (27/11):** Guardado en `LocalStorage`, controles táctiles/responsivos, build WebGL, diapositivas y video tráiler.
