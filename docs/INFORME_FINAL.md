# Informe Final — *Incremental Explosions* (Wonka Edition)

**Materia:** Ingeniería de Aplicaciones (IAP) · 2026  
**Proyecto:** Proyecto Integrador — *Incremental Explosions*  
**Comisión:** Piazza – Lutz  
**Tecnología:** Unity `2022.3.62f3` (WebGL) · C# · Cloudflare Workers (Gemini API) · MyMemory API · NUnit (EditMode)

---

## 1. Definición y Objetivos de la Actividad

### 1.1. Propósito del proyecto
Diseñar e implementar un videojuego de acción y progresión incremental en Unity exportable a **WebGL**, aplicando principios de arquitectura de software, diseño orientado a objetos (SOLID y Clean Code), patrón **Modelo–Vista–Presentador (MVP)**, persistencia de estado en navegador e integración segura y tolerante a fallos con servicios externos de inteligencia artificial y traducción.

### 1.2. Reglas generales y bucle de juego
*Incremental Explosions* se desarrolla en una grilla bidimensional de **20 × 20** donde el personaje genera explosiones automáticas en forma de cruz a intervalos regulares. Cada ronda sigue el flujo:

1. **Combate (temporizador base de 20 s, ampliable con mejoras):** el jugador se desplaza para dañar hordas crecientes de enemigos y recolectar físicamente las monedas que sueltan al morir.
2. **Trivia con IA:** al finalizar el reloj, el jugador decide si participa (antes de ver la pregunta) arriesgando las ganancias $G$ de la ronda: si $G > 0$, acierto = $2G$, error = $G/2$ y abstención = $G$. En caso de no haber recolectado monedas durante la ronda ($G = 0$), abstenerse conserva `0 ₩`, mientras que participar aplica montos fijos definidos en `TriviaRewardCalculator`: acierto = `+25 ₩` (`ZeroEarningsCorrectBonus`) y error = `-30 ₩` (`ZeroEarningsWrongPenalty`).
3. **Tienda de mejoras:** permite invertir el saldo en 5 mejoras de costo exponencial (*Radio*, *Tiempo*, *Velocidad*, *Daño*, *Suerte*).
4. **Impuestos obligatorios (cada 5 rondas):** exige un monto creciente; si `Balance < CurrentTax`, se produce la bancarrota (**Game Over**).
5. **Condición de victoria:** completar la **Ronda 50** y pagar su impuesto final (`6,872 ₩`).

### 1.3. Temática activa: *Charlie and the Chocolate Factory* (Wonka Edition)
Se adoptó una estética y narrativa coherente con la fábrica de chocolate:
- **Escenario y entidades:** salas de la fábrica (grilla 20 × 20), explosiones en cruz de caramelo/chocolate a presión y 10 tipos de enemigos temáticos (incluyendo *ToothDecay* que vuelve quebradizas las monedas cercanas y *Immolator* que detona en cruz).
- **Economía:** moneda `₩` representada por chocolates (`Bronze`, `Silver`, `Gold`) y `GoldenTicket` (1% de probabilidad fija), con auditorías de mantenimiento como impuestos periódicos.
- **Identidad visual y sonora:** paleta dorada/púrpura/chocolate (`WonkaUiFactory`), sprites pixel-art procedurales 16×16 (`WonkaProceduralSpriteCatalog`), popups en mundo con *screen-shake* y banda sonora CC-BY 4.0 con SFX dedicados.

---

## 2. Diseño del Sistema y Arquitectura

### 2.1. Arquitectura modular en 5 capas (`.asmdef`)
El código fuente (`119` archivos `.cs` de producción + `10` suites de tests) se organiza en **5 ensamblados de producción** con dependencias estrictamente acíclicas, verificadas automáticamente por reflexión en `CorePurityTests`:

```mermaid
flowchart TD
    Views["IncrementalExplosions.Views<br/>(MonoBehaviours, UI Wonka, Audio, GameBootstrapper)"]
    Infra["IncrementalExplosions.Infrastructure<br/>(UnityHttpClient, LocalStorage, PlayerPrefs*, GameConfig)"]
    Presenters["IncrementalExplosions.Presenters<br/>(noEngineReferences: true · C# puro)"]
    Contracts["IncrementalExplosions.ViewContracts<br/>(noEngineReferences: true · I*View y DTOs)"]
    Core["IncrementalExplosions.Core<br/>(noEngineReferences: true · Model + Services)"]

    Views --> Contracts
    Views --> Presenters
    Views --> Infra
    Views --> Core
    Presenters --> Contracts
    Presenters --> Core
    Contracts --> Core
    Infra --> Core
```

- **`Core` (`noEngineReferences: true`, 0 dependencias):** contiene `Model` y `Services` en C# puro. Reemplaza `UnityEngine.Vector2Int` por `GridPos`, `Mathf` por `System.Math` y `Resources.Load` por `ITextResourceLoader`.
- **`ViewContracts` (`noEngineReferences: true`):** aísla las interfaces `I*View` (`IMenuView`, `IGameView`, `IPauseView`, `ITutorialView`, `ITriviaView`, `IStoreView`, `ITaxView`, `IGameOverView`) y DTOs (`StoreItemDto`, `TutorialEnemyEntryDto`), impidiendo que las vistas concretas dependan de `Presenters`.
- **`Presenters` (`noEngineReferences: true`):** coordina el estado de pantalla, la localización dinámica y las reglas de interacción sin acoplarse a `UnityEngine`.
- **`Infrastructure`:** implementa los adaptadores concretos sobre Unity (`UnityHttpClient`, `LocalStorage`, `PlayerPrefsTranslationCache`, `PlayerPrefsAudioPreferencesStorage`, `PlayerPrefsTutorialPreferencesStorage`, `UnityTextResourceLoader`, `GameConfig`).
- **`Views`:** concentra el *Composition Root* (`GameBootstrapper` en escena única `SampleScene.unity`), las vistas pasivas `MonoBehaviour`, el catálogo procedural, los popups en mundo y `UnityAudioService`.

### 2.2. Patrón MVP y distribución de responsabilidades
- **Modelo (`Core/Model`):** encapsula reglas de dominio e invariantes (`GameManager`, `Board`, `Player`, `Enemy`, `StoreManager`, `TaxManager`, `ExplosionSystem`, `WaveSpawner`). Expone únicamente vistas de solo lectura (`IReadOnlyBoard`, `IReadOnlyCell`, `IReadOnlyPlayerState`) y eventos de dominio.
- **Vista (`Views` implementando `ViewContracts`):** pasiva y reactiva. Renderiza el tablero y HUD, captura entradas del usuario (teclado/táctil/botones) y las reenvía por eventos al presentador. No toma decisiones económicas ni de combate.
- **Presentador (`Presenters`):** media entre Modelo/Servicios y Vista. Se dividió por responsabilidad única (`MenuPresenter`, `GamePresenter`, `PausePresenter`, `TutorialPresenter`, `TriviaPresenter`, `StorePresenter`, `TaxPresenter`, `GameOverPresenter`, `RoundHubPresenter`, `InputPresenter`, `ExecutePresenter`). La suscripción a cambios de idioma se unificó en `LocalizationSubscription` (`IDisposable`).

### 2.3. Principios SOLID y patrones de diseño aplicados

| Principio / Patrón | Implementación concreta en el proyecto | Beneficio obtenido |
|---|---|---|
| **SRP** | Descomposición de `RoundHubPresenter` en `TriviaPresenter`, `StorePresenter`, `TaxPresenter`; extracción de `WaveSpawner`, `ExplosionSystem`, `PlayerStatsCalculator` y `WonkaProceduralSpriteCatalog`. | Clases pequeñas, cohesivas y testeables de forma aislada. |
| **OCP + Prototype / Factory** | `Enemy` declara `Type`, `BaseHealth`, `UnlockRound` y `Create(...)` en `EnemyFactory`/`RoundEnemiesData`; `UpgradeDefinition` (`Radius`, `Time`, `Speed`, `Damage`, `Luck`) encapsula `Type`, `BaseCost` y `CalculateCost(level)` en `StoreManager` sobre diccionarios sin `switch`. | Agregar un enemigo o una mejora nueva no modifica la fábrica, la tabla de rondas ni `StoreManager`. |
| **Visitor (Double Dispatch)** | `Entity.Accept<TResult>(IEntityVisitor<TResult>)` consumido por `UnityGameView.EntityVisualVisitor` (`VisitPlayer`, `VisitExplosion`, `VisitCoin`, `VisitEnemy`, `VisitGhostEnemy`, `VisitImmolatorEnemy`, `VisitTeleporterEnemy`). | Cero chequeos `is <TipoConcreto>` en la capa de renderizado. |
| **Strategy / Reglas desacopladas** | Colisiones separadas en `IEntryRule` (`SolidBodyEntryRule`), `ICollisionResolver` (`ExplosionCollision`, `CoinCollision`), `ICombatEventSink` y política de fin de ronda `IRoundEndPolicy` (`AutoAdvanceRoundEndPolicy`, `WaitAndSettleRoundEndPolicy`, `WaitAndDeferSettlementRoundEndPolicy`). | Elimina *downcasting* inseguro, quita chequeos condicionales por enum en `GameManager`/`RoundHubPresenter` y desacopla colisiones y fin de ronda. |
| **Decorator / Fallback** | `FallbackTriviaService` (Gemini → JSON local) y `FallbackTranslationService` (MyMemory → ES/EN local). | Tolerancia total a fallos de red sin condicionales dispersos en UI. |
| **DIP + Composition Root** | `GameBootstrapper` instancia y cablea todas las dependencias contra interfaces (`IGameConfig`, `IHttpClient`, `ISaveStorage`, `IAudioService`, `ITriviaService`, `ITranslationService`). | Permite reemplazar Unity por *fakes* en tests EditMode en milisegundos. |

### 2.4. Diagrama de clases UML simplificado

```mermaid
classDiagram
    class GameBootstrapper {
        +Awake()
    }
    class GameManager {
        +IRoundEndPolicy RoundEndPolicy
        +StartNewGame()
        +Tick(float dt)
    }
    class Board {
        +GetCrossCells(GridPos, int)
        +SpawnEntity(Entity, GridPos, ICombatEventSink)
    }
    class Entity {
        <<abstract>>
        +int Precedence
        +TryMergeInto(Cell) bool
        +MarkBrittle()
        +Accept(IEntityVisitor)
    }
    class Enemy {
        <<abstract>>
        +EnemyType Type
        +int BaseHealth
        +int UnlockRound
        +Create(int, Random) Enemy
        +TakeDamage(int) int
    }
    class IEntityVisitor~T~ {
        <<interface>>
    }
    class IGameView {
        <<interface>>
        +RenderBoard(IReadOnlyBoard, IReadOnlyPlayerState)
        +ShowNewEnemyPopup(EnemyType, string, string)
    }
    class GamePresenter
    class RoundHubPresenter
    class ITriviaService {
        <<interface>>
        +bool HandlesTranslation
        +GetQuestionAsync(int, string)
    }
    class ITranslationService {
        <<interface>>
        +CheckApiAvailabilityAsync(CancellationToken)
        +SetLanguageAsync(string)
    }
    class ISaveStorage {
        <<interface>>
        +Save(SaveData)
        +Load() SaveData
    }

    GameBootstrapper ..> GameManager : wires
    GameBootstrapper ..> GamePresenter : wires
    GameManager --> Board
    GameManager --> StoreManager
    GameManager --> TaxManager
    Board o-- Entity
    Entity <|-- Player
    Entity <|-- Enemy
    Entity <|-- Coin
    Entity <|-- Explosion
    Entity ..> IEntityVisitor
    GamePresenter --> GameManager
    GamePresenter --> IGameView
    RoundHubPresenter --> TriviaPresenter
    RoundHubPresenter --> StorePresenter
    RoundHubPresenter --> TaxPresenter
    TriviaPresenter --> ITriviaService
    MenuPresenter --> ITranslationService
    GameManager ..> ISaveStorage
```

*(El diagrama completo de clases se mantiene en [`docs/integrador.drawio`](integrador.drawio) como entregable del repositorio).*

---

## 3. Implementación: Tecnologías, Mecánicas y Servicios

### 3.1. Stack tecnológico y herramientas
- **Motor y target:** Unity `2022.3.62f3`, exportación **WebGL** sobre escena única [`SampleScene.unity`](../ProyectoIntegrador/Assets/Scenes/SampleScene.unity) con `Canvas` responsivo (`ScaleWithScreenSize`).
- **Backend serverless de IA:** Cloudflare Workers (`https://wonka-trivia-proxy.iap-wonka.workers.dev`, configurado en [`proxy-example/wrangler.toml`](../proxy-example/wrangler.toml) y [`proxy-example/cloudflare-worker.js`](../proxy-example/cloudflare-worker.js)) + alternativa equivalente para Vercel.
- **Generación de SFX WebGL-safe:** script offline [`tools/generate_sfx.py`](../tools/generate_sfx.py) que sintetiza efectos `.wav` a 22050 Hz evitando incompatibilidades de `AudioClip.Create` en navegadores.
- **Pruebas unitarias:** Unity Test Framework (NUnit, EditMode) en `IncrementalExplosions.Tests.asmdef`.

### 3.2. Combate y progresión de los 10 enemigos
La grilla 20×20 administra celdas con listas ordenadas por `Precedence` (`1 = Explosion`, `2 = Player/Enemy`, `3 = Coin`), garantizando mediante `SolidBodyEntryRule` que nunca se superpongan dos enemigos ni el jugador sobre un enemigo. Cada 5 rondas se desbloquea un enemigo nuevo y `GamePresenter` dispara un banner semitransparente de 2 segundos anunciándolo:

| Ronda | Enemigo | Comportamiento principal |
|---:|---|---|
| **1** | `BasicEnemy` | Deambula aleatoriamente; baja vida y velocidad lenta. |
| **6** | `EvasiveEnemy` | Detecta al jugador y busca maximizar la distancia. |
| **11** | `GreedyEnemy` | Persigue y consume las monedas disponibles más cercanas. |
| **16** | `TankEnemy` | Desplazamiento lento, alta vida y mayor recompensa en monedas. |
| **21** | `GhostEnemy` | Alterna ciclos periódicos de invisibilidad. |
| **26** | `FastEnemy` | Alta velocidad de desplazamiento en grilla. |
| **31** | `MimicEnemy` | Replica/adapta patrones de movimiento reactivos. |
| **36** | `ImmolatorEnemy` | Al morir detona en cruz (reutilizando `Board.GetCrossCells` y destruyendo monedas quebradizas). |
| **41** | `ToothDecayEnemy` | Marca polimórficamente (`entity.MarkBrittle()`) las monedas cercanas como quebradizas. |
| **46** | `TeleporterEnemy` | Se teletransporta periódicamente exponiendo `TeleportAppearRemaining` para animación de fade-in/parpadeo. |

### 3.3. Economía, mejoras, impuestos y seguridad numérica
- **Monedas:** `Bronze` (`5 ₩`), `Silver` (`15 ₩`), `Gold` (`50 ₩`) y `GoldenTicket` (`100 ₩`, 1% fijo). Apilado polimórfico vía `Coin.TryMergeInto(Cell)`.
- **Mejoras:** `Radius` (brazos de la cruz), `Time` (`+3 s` por nivel), `Speed` (enfriamiento de explosiones), `Damage` (daño base) y `Luck` (probabilidad de crítico ×2 y mejores monedas).
- **Seguridad de frontera:** `StoreManager.GetCost` y `TaxManager.CalculateTaxForRound` calculan en `double` saturando en `int.MaxValue` (evitando overflows negativos en niveles extremos), `PlayerStatsCalculator` protege radio/daño con `long`, y `Player.TryDebit` rechaza montos negativos.

### 3.4. Trivia con IA, seguridad de credenciales y fallback offline
- **Protección de credenciales:** la `GEMINI_API_KEY` nunca se incluye en el build WebGL; reside como secreto en Cloudflare Workers. El cliente envía `{ difficulty: 1..50, language }` al proxy.
- **Optimización de calidad y latencia:** el Worker consulta `gemini-3.1-flash-lite` con `thinkingConfig: { thinkingLevel: "minimal" }`, `maxOutputTokens: 256`, **20 subtemas aleatorios**, semilla de variación, regla anti-cliché (`temperature: 1.1`) y mezcla **Fisher-Yates** de las 4 opciones en el servidor.
- **Fallback sin conexión:** si la API falla, supera el timeout o el juego está offline, `FallbackTriviaService` selecciona automáticamente una pregunta de [`trivia_bank.json`](../ProyectoIntegrador/Assets/Resources/Data/trivia_bank.json) (`60` preguntas clasificadas de dificultad 1 a 50 en ES/EN) sin bloquear la partida.

### 3.5. Internacionalización (10 idiomas) y detección offline real
- Soporta **10 idiomas**: `es` y `en` integrados localmente en [`i18n_fallback.json`](../ProyectoIntegrador/Assets/Resources/Data/i18n_fallback.json), más 8 idiomas dinámicos traducidos vía **MyMemory API** (`ApiTranslationService`, lotes `<= 420` caracteres con validación de *placeholders* y caché en `PlayerPrefsTranslationCache`).
- **Bloqueo offline proactivo:** al solicitar abrir el desplegable de idiomas en el menú, `MenuPresenter.RequestLanguageDropdownAsync()` ejecuta `ITranslationService.CheckApiAvailabilityAsync(ct)` (sonda HTTP `GET` real con timeout `<= 2 s`). Sin conexión, `UnityMenuView` habilita solo `es`/`en`, atenúa/bloquea los 8 idiomas remotos y muestra un aviso claro al usuario (`menu.offline_languages_only`), cancelando sondas pendientes ante cambios de pantalla (`CancellationTokenSource`).

### 3.6. Persistencia de datos (Punto 7.5)
- **Punto de recuperación elegido:** **inicio de cada ronda** (una vez resueltas trivia, tienda e impuestos de la ronda anterior). Esta elección garantiza un estado 100% consistente sin necesidad de serializar posiciones transitorias de enemigos, rayos o monedas.
- **Datos persistidos (`IE_WONKA_SAVE_V1` vía `LocalStorage`):** `CurrentRound`, `Balance`, `NextTaxAmount`, niveles de las 5 mejoras y `LanguageCode`. El guardado se limpia automáticamente al ganar (Ronda 50), caer en bancarrota o iniciar una partida nueva.
- **Preferencias independientes del save:** idioma (`IE_WONKA_LANG_V1`), volumen de música/SFX (`IE_WONKA_MUSIC_VOL_V1`, `IE_WONKA_SFX_VOL_V1`) y estado del tutorial (`PlayerPrefsTutorialPreferencesStorage`).

### 3.7. Interfaz responsiva, onboarding, popups y audio
- **Controles:** teclado (`WASD`/Flechas, `Esc`/`P` para pausa) y soporte táctil completo (D-pad en pantalla y *swipe*) en `InputView`.
- **Tutorial interactivo:** `TutorialPresenter` + `UnityTutorialView` presentan controles visuales y catálogo scrolleable de los 10 enemigos localizado dinámicamente; aparece en el primer inicio y es accesible desde Pausa.
- **Feedback visual y sonoro:** `WorldPopupController` renderiza daño, críticos de 2 líneas (`¡CRÍTICO!` + daño) y recolección `+₩` con trayectoria angular anti-solapamiento y micro *screen-shake*; `UnityAudioService` gestiona 5 pistas CC-BY 4.0 ([`AUDIO_CREDITS.md`](AUDIO_CREDITS.md)) con `ShuffleBagSelector`, *crossfade* de 2.5 s, *ducking* al 35% en pantallas intermedias y sliders sincronizados entre Menú y Pausa.

---

## 4. Desafíos Encontrados y Soluciones Adoptadas

| Desafío | Causa raíz | Solución adoptada |
|---|---|---|
| **Acoplamiento oculto a `UnityEngine` en lógica** | Uso inicial de `Vector2Int`, `Resources.Load` y `ScriptableObject` dentro de `Core`. | Creación de `GridPos`, `ITextResourceLoader`, `IGameConfig` y 3 ensamblados con `"noEngineReferences": true` (`Core`, `ViewContracts`, `Presenters`) protegidos por `CorePurityTests`. |
| **Exposición de API Key en build WebGL** | Cualquier clave embebida en el cliente JS/WASM queda expuesta en el navegador. | Despliegue de proxy serverless en **Cloudflare Workers** guardando `GEMINI_API_KEY` como variable secreta de entorno. |
| **Latencia y preguntas repetitivas en Gemini** | Respuestas lentas en modelos con razonamiento extenso y sesgo a preguntas clichés. | Migración a `gemini-3.1-flash-lite` con `thinkingLevel: "minimal"`, 20 subtemas aleatorios, regla anti-cliché y mezcla Fisher-Yates server-side. |
| **Fallo silencioso al cambiar de idioma sin red** | Al seleccionar un idioma remoto offline, la UI caía silenciosamente a inglés sin informar. | Sonda HTTP real (`<= 2 s`) antes de abrir el selector, bloqueo/atenuación de los 8 idiomas remotos y mensaje de estado en `UnityMenuView`. |
| **Overflows económicos y doble disparo en UI** | Cast directo `(int)` en fórmulas exponenciales y llamadas redundantes a `RefreshView()` / doble clic en Trivia y Tax. | Saturación `double -> int.MaxValue`, guarda `long` en `PlayerStatsCalculator`, bloqueo de débito negativo e idempotencia con máquinas de estado (`TriviaPhase`, `RoundHubPhase`). |
| **Texto duplicado en botones dorados y audio en WebGL** | `Outline` negro grueso sobre texto oscuro y restricciones de `AudioClip.Create` en navegadores. | `Outline` condicional por luminancia (`grayscale >= 0.35f`) en `WonkaUiFactory` y generación offline de `.wav` con `tools/generate_sfx.py`. |
| **Chequeos condicionales de tipo por enum en fin de ronda (`Model/`)** | `GameManager.HandleRoundExpired` y `RoundHubPresenter` ramificaban con `if` sobre el enum `RoundEndBehavior`. | Reemplazo del enum por la estrategia polimórfica `IRoundEndPolicy` (`AutoAdvanceRoundEndPolicy`, `WaitAndSettleRoundEndPolicy`, `WaitAndDeferSettlementRoundEndPolicy`) inyectada en `GameManager` y validada por capacidades (`AdvancesAutomatically`, `DefersSettlement`) en `RoundHubPresenter`. |
| **`switch` sobre `UpgradeType` en tienda (`Model/Economy/`)** | `StoreManager.GetBaseCost` resolvía costos base con `switch (type)` y mantenía un array estático `AllUpgradeTypes`. | Extracción de la jerarquía polimórfica `UpgradeDefinition` (`RadiusUpgradeDefinition`, `TimeUpgradeDefinition`, `SpeedUpgradeDefinition`, `DamageUpgradeDefinition`, `LuckUpgradeDefinition`) inyectable en `StoreManager`, delegando `BaseCost` y `CalculateCost(level)` por diccionario. |
| **Chequeos por enum en `EnemyFactory` y `Enemy` (`Model/Enemies/`)** | `EnemyFactory.BuildPrototypeMap` comparaba `prototype.Type == EnemyType.Basic` para el fallback y `Enemy.RollCoinType` comparaba `CoinType.Gold`/`CoinType.Bronze` al ascender drops por `Luck`. | Propiedad polimórfica `Enemy.IsDefaultFallback` (sobrescrita en `BasicEnemy`) y jerarquía `CoinTier` (`BronzeCoinTier`, `SilverCoinTier`, `GoldCoinTier`, `GoldenTicketCoinTier`) con `CanUpgradeByLuck` y `Upgrade()`. |
| **Despacho por `switch`/`if` de enums en capa `Views/`** | `WorldPopupController`, `WorldPopupMath`, `WonkaAudioLibrary`, `UnityAudioService` y `UnityTriviaView` ramificaban por `WorldPopupKind`, `CoinValueTier`, `MusicContext` y `TriviaPanelState`. | Extracción de estrategias/estados polimórficos: `CoinPopupProfile` + `IPopupVisualBehavior` (popups), `CoinAudioTierProfile` + `IMusicContextState` (audio) e `ITriviaPanelState` (paneles de trivia). |

---

## 5. Alcance de la Solución y Verificación

### 5.1. Cumplimiento funcional y calidad de código
- **Requisitos cubiertos:** 100% de las pantallas mínimas (Menú, Juego, Pausa, Tutorial, Trivia, Tienda, Impuestos, Fin de Juego), 10 enemigos, 5 mejoras, impuestos hasta Ronda 50, trivia IA + fallback, i18n externa + fallback, persistencia WebGL y controles PC/móvil.
- **Trazabilidad en Git:** `64` commits incrementales siguiendo *Conventional Commits*, reflejando la evolución desde el núcleo de grilla hasta los refactors de arquitectura y pulido final.

### 5.2. Suite de pruebas automatizadas (EditMode — 10 suites / 86 tests)

| Suite de tests (`Assets/Tests/EditMode/`) | Tests | Cobertura principal |
|---|---:|---|
| `CorePurityTests.cs` | 5 | Cero referencias a `UnityEngine`/`UnityEditor` y fronteras acíclicas entre `Core`, `ViewContracts` y `Presenters`. |
| `CollisionSystemTests.cs` | 2 | Reglas de colisión desacopladas (`IEntryRule`, `ICollisionResolver`) y cruz compartida. |
| `RoundPresentersTests.cs` | 4 | Idempotencia en `TriviaPresenter`/`TaxPresenter` y validación de `RoundEndBehavior`. |
| `Stage2CoreTests.cs` | 11 | Grilla 20×20, movimiento, cooldowns, explosiones en cruz y bloqueo de movimiento. |
| `Stage3EnemyTests.cs` | 15 | Los 10 enemigos, prototipos polimórficos sin `switch`, hordas, drops y `Teleporter`. |
| `Stage4EconomyTests.cs` | 10 | Mejoras, costos exponenciales, saturación `int.MaxValue`, débito negativo e impuestos. |
| `Stage5LocalServicesAndFlowTests.cs` | 8 | Trivia/traducción local, flujo de `TutorialPresenter` con Pausa y popup de nuevo enemigo. |
| `Stage6ApiServicesTests.cs` | 12 | Gemini/MyMemory con fallback, sonda `CheckApiAvailabilityAsync`, bloqueo offline y cancelación. |
| `Stage7PersistenceTests.cs` | 3 | Guardado, restauración consistente al inicio de ronda y borrado en fin de partida. |
| `WorldPopupAndAudioTests.cs` | 16 | Matemática de popups/críticos/shake, `ShuffleBagSelector`, ducking y volumen. |
| **Total** | **86** | *(82/82 verificados por CLI en `c6b98f2` + 4 tests nuevos en `f4ff447` y `e0a58f2`).* |

### 5.3. Guión sugerido para la demostración funcional
1. **Menú principal:** mostrar cambio de idioma (online con traducción dinámica y simulación offline con bloqueo de idiomas remotos) y sliders de audio.
2. **Inicio y Tutorial:** abrir partida nueva, recorrer el tutorial y controles (teclado + táctil).
3. **Combate:** derrotar una horda mostrando explosiones en cruz, popups de daño/crítico, *screen-shake* y recolección física de chocolates.
4. **Ciclo de ronda:** resolver una pregunta de Trivia generada en vivo por el Worker de Gemini (y mostrar respaldo local si se simula offline), comprar mejoras en Tienda y afrontar el primer cobro de Impuestos (Ronda 5).
5. **Persistencia:** recargar la pestaña del navegador y retomar la partida desde *Continuar* en el inicio de la ronda guardada.

---

## 6. Conclusiones

### 6.1. Logros alcanzados
- Se construyó un juego completo, jugable en navegador y dispositivos móviles, con identidad visual y sonora propia (*Wonka Edition*).
- Se logró una arquitectura **MVP + SOLID** verificable mecánicamente mediante 5 ensamblados `.asmdef` y 86 tests unitarios EditMode, manteniendo toda la lógica de dominio y presentación 100% desacoplada de Unity.
- Se integraron servicios reales de IA y traducción de forma segura (proxy Cloudflare Workers) y resiliente (fallbacks locales + sonda offline).

### 6.2. Limitaciones identificadas
- La traducción dinámica gratuita de MyMemory y la cuota gratuita de Gemini están sujetas a límites de tasa en picos de uso intensivo (mitigados con caché local y banco de 60 preguntas).
- Los gráficos utilizan sprites pixel-art 16×16 generados proceduralmente en código en lugar de un *spritesheet* artístico animado.
- La batería actual cubre pruebas unitarias en EditMode; no incluye pruebas *end-to-end* automatizadas en PlayMode/navegador.

### 6.3. Tareas pendientes para la entrega y posibles pasos siguientes
- **Inmediatas (entrega final):** verificar el verde `86/86` en Unity Test Runner, actualizar los diagramas finales en [`docs/integrador.drawio`](integrador.drawio), exportar el build WebGL definitivo y grabar el tráiler (≤ 1 min).
- **Evolución futura:** tabla de puntajes global (*leaderboard*), eventos especiales de fábrica por ronda, *spritesheets* animados con partículas y suite de pruebas automatizadas en PlayMode.
