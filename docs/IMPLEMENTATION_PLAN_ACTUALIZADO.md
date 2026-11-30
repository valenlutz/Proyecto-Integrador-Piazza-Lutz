# Plan de Implementación Actualizado — *Incremental Explosions* (Wonka Edition)

> **Propósito del documento:** Copia actualizada de [`docs/IMPLEMENTATION_PLAN.md`](IMPLEMENTATION_PLAN.md) que documenta el estado real e integral de la arquitectura y del código tras la separación en 5 ensamblados `.asmdef` (`Core`, `ViewContracts`, `Presenters`, `Infrastructure`, `Views`), las refactorizaciones de pureza/SOLID/polimorfismo (`IEntityVisitor` y jerarquía polimórfica de `Enemy`), el sistema de persistencia (Etapa 7), la verificación real de conexión para traducción con bloqueo offline de idiomas, el proxy de Gemini en Cloudflare Workers, el motor de popups en mundo + audio (CC-BY 4.0 + SFX), el tutorial interactivo y el popup de desbloqueo de enemigos.
>
> **Convención de idioma en código:** 100% de los namespaces, clases, enums, interfaces, métodos, propiedades, variables y tests en **inglés**. Los textos visibles al usuario usan claves de localización (ES/EN por defecto + traducción dinámica a 10 idiomas).

---

## 1. Decisiones de Diseño Acordadas y Estado Implementado

1. **Temática activa:** *Charlie and the Chocolate Factory* (Fábrica de Chocolate).
   - Grilla = salas de la fábrica; Explosiones en cruz = estallidos de caramelo/chocolate a presión; Monedas = chocolates (`Bronze`, `Silver`, `Gold`) + `GoldenTicket`; Impuestos = auditorías/mantenimiento de fábrica cada 5 rondas; `ToothDecay` vuelve quebradizas las monedas cercanas.
2. **Escena Unity y Composition Root:** Escena única (`SampleScene.unity`, configurada en WebGL Build Settings) con `GameBootstrapper` (`MonoBehaviour`) actuando como Composition Root con `Awake()` descompuesto en pasos cohesivos (`ResolveApiSettings`, `InitializeServices`, `InitializeViews`, `InitializePresenters`, `ApplyInitialScreenState`): instancia infraestructura, servicios, audio, modelo y presentadores, conectando las vistas sobre un único `Canvas` responsivo (`ScaleWithScreenSize`).
3. **MVP Estricto + SOLID + 5 Capas `.asmdef` con Pureza (`"noEngineReferences": true`):**
   - `IncrementalExplosions.Core.asmdef` (`"noEngineReferences": true`, `"references": []`): **`Model` y `Services` son 100% C# puro sin ninguna referencia a `UnityEngine` ni `UnityEditor`**. Todas las coordenadas usan `GridPos` (reemplazando a `Vector2Int`), las utilidades matemáticas usan `System.Math`, y la carga de recursos usa `ITextResourceLoader`.
   - `IncrementalExplosions.ViewContracts.asmdef` (`"noEngineReferences": true`, depende solo de `Core`): agrupa todas las interfaces de vistas (`IMenuView`, `IGameView`, `IPauseView`, `ITutorialView`, `ITriviaView`, `IStoreView`, `ITaxView`, `IGameOverView`) y DTOs (`StoreItemDto`, `TutorialEnemyEntryDto`), rompiendo el acoplamiento directo entre `Views` y `Presenters`.
   - `IncrementalExplosions.Presenters.asmdef` (`"noEngineReferences": true`, depende de `Core` y `ViewContracts`): agrupa todos los presentadores en C# puro (incluyendo `TutorialPresenter` y `EnemyCatalogText`), validado por reflexión junto a `Core` y `ViewContracts` en `CorePurityTests`.
   - `IncrementalExplosions.Infrastructure.asmdef` (depende de `Core`): agrupa los adaptadores de UnityEngine/runtime que implementan contratos de `Core`: `GameConfig` (`ScriptableObject`), `UnityHttpClient`, `PlayerPrefsTranslationCache`, `LocalStorage`, `PlayerPrefsAudioPreferencesStorage`, `PlayerPrefsTutorialPreferencesStorage`, `UnityTextResourceLoader` y `GridPosExtensions`.
   - `IncrementalExplosions.Views.asmdef` (depende de `Core`, `ViewContracts`, `Presenters`, `Infrastructure` y `UnityEngine.UI`): agrupa `GameBootstrapper`, las vistas `MonoBehaviour` (que solo dependen de `ViewContracts`), UI Wonka, controladores visuales (`WonkaProceduralSpriteCatalog`, `WorldPopupController`, `EntityVisualVisitor`) y audio (`UnityAudioService`, `WonkaAudioLibrary`).
   - `Presenters` suscriben idiomas mediante `LocalizationSubscription` (`IDisposable`), sin duplicar suscripciones ni provocar doble `RefreshView()` por frame.
4. **Grilla (`Board`) de 20×20 con vistas de solo lectura y polimorfismo en `Entity`:**
   - `Board` implementa `IReadOnlyBoard` y almacena `Cell[,]` (`IReadOnlyCell[,]`) de tamaño `20 × 20` (`BoardWidth = 20`, `BoardHeight = 20`). `IGameView.RenderBoard(IReadOnlyBoard, IReadOnlyPlayerState)` expone solo contratos de lectura a la Vista.
   - Cada `Cell` administra una `List<Entity>` ordenada automáticamente de forma ascendente por `Precedence` (`1 = Explosion`, `2 = Enemy / Player`, `3 = Coin`). Cuando una celda no tiene entidades activas, `Entities.Count == 0` (`IsEmpty == true`, **sin clase `Air`**).
   - **Cero chequeos explícitos de tipo (`is`) en `Board`, `ToothDecayEnemy` y `UnityGameView`:**
     - `Board.SpawnEntity` delega el apilado de monedas mediante `if (entity.TryMergeInto(cell)) return;` (`Coin` sobrescribe `TryMergeInto`).
     - `ToothDecayEnemy.MarkCellCoinsBrittle` llama polimórficamente a `entity.MarkBrittle()` (`Coin` sobrescribe `MarkBrittle`).
     - `Entity` define `public abstract TResult Accept<TResult>(IEntityVisitor<TResult> visitor)` implementado por `Player`, `Explosion`, `Coin`, `Enemy`, `GhostEnemy`, `ImmolatorEnemy` y `TeleporterEnemy`, y consumido por `UnityGameView.EntityVisualVisitor` junto a diccionarios de sprites.
5. **Movimiento y Controles:**
   - `Player` hereda de `Entity` (`Precedence => 2`, `BlocksMovement => true`) e implementa `IReadOnlyPlayerState`, con setters privados e invariantes reforzados mediante métodos de dominio (`SetDirection`, `SetBalance`, `Credit`, `TryDebit`, `AddEarnings`, `SettleEarnings`, `SettleRoundEarningsToBalance`, `ApplyCombatStats`, `TickCooldowns`, `StartMoveCooldown`, `ResetExplosionCooldown`, `ResetForRound`).
   - Movimiento discreto celda a celda (`PlayerMoveCooldown = 0.12f`) vía `InputView` (teclado `WASD`/Flechas, `Esc`/`P` para pausa, D-pad táctil y *swipe*).
6. **Explosiones en Cruz (`IExplosionSystem` / `ExplosionSystem`):**
   - `Board.GetCrossCells(GridPos center, int radius)` unifica la geometría en cruz usada tanto por `ExplosionSystem` (del `Player`) como por `ImmolatorEnemy.Detonate`.
   - El daño a enemigos se aplica **una única vez por rayo** (`Explosion` registra en `HashSet<Enemy>`). Mientras haya rayos activos (`ActiveExplosions.Count > 0`), el movimiento del `Player` queda bloqueado. Las explosiones no dañan al `Player`.
   - Tanto `ExplosionCollision` como `ImmolatorEnemy` reutilizan `ExplosionCollision.DestroyBrittleCoinIfPresent(cell, eventSink)` para destruir monedas quebradizas.
7. **Colisiones Desacopladas (`IEntryRule`, `ICollisionResolver`, `ICombatEventSink`):**
   - Se eliminaron `CollisionManager` y `EnemyCollision`, reemplazados por interfaces segregadas e inyección de eventos por `ICombatEventSink`:
     - `IEntryRule` / `SolidBodyEntryRule`: evita superposición entre entidades con `BlocksMovement == true` (`Player`, `Enemy`).
     - `ICollisionResolver`: implementado con referencias fuertemente tipadas en `ExplosionCollision(Explosion)` y `CoinCollision(Coin)` (cero *downcasting* inseguro).
     - `Enemy.TakeDamage(...)` retorna `int` con el daño real aplicado; `ExplosionCollision` solo dispara `NotifyEnemyDamaged(pos, damage, isCritical)` cuando `dealt > 0`.
8. **10 Enemigos Polimórficos (1 nuevo cada 5 rondas: R1, R6, R11, R16, R21, R26, R31, R36, R41, R46):**
   - `Basic`, `Evasive`, `Greedy`, `Tank`, `Ghost`, `Fast`, `Mimic`, `Immolator`, `ToothDecay`, `Teleporter`.
   - **`Enemy` encapsula metadatos y creación por polimorfismo:** define `abstract EnemyType Type`, `abstract int BaseHealth`, `abstract int UnlockRound` y `abstract Enemy Create(int health, System.Random rng = null)`, implementados en las 10 subclases junto a su constante `DefaultHealth`. `EnemyFactory` y `RoundEnemiesData` operan sin ningún `switch` sobre `EnemyType` ni arrays estáticos duplicados, utilizando un catálogo de prototipos `Enemy` indexado en `Dictionary<EnemyType, Enemy>` con inyección opcional `enemyPrototypes` y fallback seguro a `BasicEnemy`.
9. **Economía, Flujo de Ronda Inmutable y Protección contra Overflow:**
   - Ronda base `20s` (`+3s` por nivel de `Time`). El comportamiento al expirar el reloj de ronda se configura en construcción mediante el enum inmutable **`RoundEndBehavior`** (`AutoAdvance`, `WaitAndSettle`, `WaitAndDeferSettlement`), eliminando los flags mutables `AutoAdvanceOnRoundEnd` y `DeferEarningsSettlement`. `RoundHubPresenter` valida en su constructor que `GameManager.RoundEndBehavior` coincida con la presencia/ausencia de `TriviaPresenter`.
   - Moneda del juego (`WonkaUiFactory.CurrencySymbol = "₩"`): `Bronze` (`5 ₩`), `Silver` (`15 ₩`), `Gold` (`50 ₩`), `GoldenTicket` (`100 ₩` con 1% fijo).
   - **Saturación de costos y bloqueo de débito negativo:** `StoreManager.GetCost` y `TaxManager.CalculateTaxForRound` calculan en `double` y saturan en `int.MaxValue` evitando overflows negativos con niveles extremos (ej. configurados desde el Inspector); `StoreManager.CanAfford` y `BuyUpgrade` exigen `cost > 0`; `Player.TryDebit(int amount)` retorna `false` para `amount < 0`; `PlayerStatsCalculator` protege `ExplosionRadius` y `ExplosionDamage` con aritmética `long` acotada a `[1, int.MaxValue]`.
   - Victoria al pagar el impuesto de la **Ronda 50** (`6,872 ₩`); Bancarrota (Game Over) si en cualquier cobro `Player.Balance < TaxManager.CurrentTax`.
10. **Servicios Externos con Fallback y Proxy Serverless:**
    - `ITriviaService` expone `bool HandlesTranslation` (eliminando el chequeo de tipo concreto `_fallback is LocalJsonTriviaService` en `FallbackTriviaService`).
    - Proxy Cloudflare Workers desplegado en `https://wonka-trivia-proxy.iap-wonka.workers.dev` (`proxy-example/wrangler.toml`, secret `GEMINI_API_KEY`, configurado en `GameConfig.asset` con `useInspectorApiOverrides = false` en `SampleScene.unity`): usa modelo **`gemini-3.1-flash-lite`** con `thinkingConfig: { thinkingLevel: "minimal" }` y `maxOutputTokens: 256` para baja latencia, **20 `SUBTOPICS` aleatorios**, semilla de variación, regla anti-cliché (`temperature: 1.1`) y mezcla Fisher-Yates de las 4 opciones en servidor (`cloudflare-worker.js` y `vercel-api-trivia.js`).
    - `LocalJsonTriviaService` (`60` preguntas 1–50 ES/EN) + `SupportedLanguages` (`10` idiomas, con `IsLocalLanguage` para `es`/`en`) + `ApiTranslationService` (MyMemory `<= 420` chars con fallback individual e integridad de placeholders) + `FallbackTranslationService`.
    - **Verificación real de conexión y bloqueo offline en selector de idioma:** antes de abrir el desplegable en `UnityMenuView`, `OnLanguageDropdownRequested` dispara `MenuPresenter.RequestLanguageDropdownAsync()`, que ejecuta `ITranslationService.CheckApiAvailabilityAsync(ct)` (`ApiTranslationService` realiza una sonda HTTP `GET` con timeout acotado `<= 2s` validando `responseStatus == 200`, y retorna `false` con 0 peticiones si `_isOfflineProvider()` es `true`; `FallbackTranslationService` delega al primario; `LocalTranslationService` retorna `false`). Si no hay conexión, `UnityMenuView.OpenLanguageDropdown(...)` habilita únicamente `es` y `en`, deshabilita/atenúa los 8 idiomas remotos y muestra el aviso `menu.offline_languages_only` (`menu.checking_connection` durante la sonda), con cancelación segura en `Hide()`, `Show()`, `SwitchLanguageAsync()` y `Dispose()`.
11. **Persistencia (`ISaveStorage` / `LocalStorage` en `Infrastructure`):**
    - Guardado automático al inicio de cada ronda (`CurrentRound`, `Balance`, `NextTaxAmount`, 5 niveles de mejoras, `LanguageCode`) bajo `"IE_WONKA_SAVE_V1"` e idioma en `"IE_WONKA_LANG_V1"`, con borrado automático en Victoria, Bancarrota o Nueva Partida.
12. **Popups en Mundo, Juice Visual, Fix de Outline UI y Sistema de Audio:**
    - **Popups de mundo (`WorldPopupController` + `WorldPopupMath`):** reemplazan los banners fijos del HUD superior; renderizan daño normal (rojo con contorno) y críticos unificados de 2 líneas (`"¡CRÍTICO!"` + daño) con trayectoria angular `±28°..±43°`, anti-solapamiento en ráfagas y micro screen-shake en `UnityGameView`; popups de monedas `+₩{value}` escalados por `CoinTierResolver`.
    - **Motor de audio (`IAudioService` / `UnityAudioService` / `WonkaAudioLibrary`):** 5 pistas CC-BY 4.0 (1 Menú + playlist rotativa de 4 pistas de Gameplay vía `ShuffleBagSelector`, crossfade 2.5s, ducking 35% en Trivia/Tienda/Impuestos/Pausa, fade-out en Game Over) y SFX `.wav` generados offline con `tools/generate_sfx.py` (WebGL-safe sin `AudioClip.Create` en runtime).
    - **Sliders y preferencias independientes:** sliders `MÚSICA` y `EFECTOS` sincronizados entre `UnityMenuView` y `UnityPauseView`, persistidos aparte del save en `PlayerPrefsAudioPreferencesStorage` (`IE_WONKA_MUSIC_VOL_V1`, `IE_WONKA_SFX_VOL_V1`).
    - **Corrección visual en UI Wonka:** `WonkaUiFactory.CreateText` omite el `Outline` oscuro cuando `color.grayscale < 0.35f` y reduce `effectDistance` a `(1f, -1f)` en textos claros, evitando el efecto de letras duplicadas en botones dorados con texto oscuro.
13. **Tutorial Interactivo, Popup de Desbloqueo de Enemigos y Fade de `Teleporter`:**
    - **Tutorial (`TutorialPresenter` / `ITutorialView` / `UnityTutorialView` / `EnemyCatalogText`):** muestra controles visuales y catálogo scrolleable de los 10 enemigos localizado dinámicamente; se abre automáticamente la primera vez (persistido aparte vía `ITutorialPreferencesStorage` / `PlayerPrefsTutorialPreferencesStorage`) y es re-accesible desde el menú de Pausa (`IPauseView.OnTutorialClicked` / botón de libro en `UnityPauseView`).
    - **Popup de desbloqueo por ronda:** `RoundEnemiesData` expone `OrderedPrototypes` y `GetNewlyUnlockedTypes(int round)`; al iniciar una ronda que incorpora un enemigo nuevo, `GamePresenter` invoca `IGameView.ShowNewEnemyPopup(...)` renderizando un banner semitransparente de 2 segundos en `UnityGameView`.
    - **Transición visual de `TeleporterEnemy`:** expone `TeleportAppearRemaining` con decaimiento en `Tick` y `VisitTeleporterEnemy` en `IEntityVisitor` para animar fade-in/parpadeo sin acoplar la vista al modelo.

---

## 2. Estructura Actual de Carpetas y Namespaces

```text
proxy-example/
├── cloudflare-worker.js                        # Worker Gemini Flash-Lite + 20 subtemas + Fisher-Yates
├── vercel-api-trivia.js                        # Función Vercel equivalente
├── wrangler.toml                               # Config Cloudflare Worker (wonka-trivia-proxy)
└── README.md

tools/
└── generate_sfx.py                             # Generador offline de SFX .wav (22050 Hz)

docs/
├── IMPLEMENTATION_PLAN.md                      # Plan base original (Etapas 2–8)
├── IMPLEMENTATION_PLAN_ACTUALIZADO.md          # Este documento (estado actualizado)
├── plan_popups_y_sonidos.md                    # Plan maestro de popups en mundo y audio
├── AUDIO_CREDITS.md                            # Créditos CC-BY 4.0 (Kevin MacLeod / Incompetech)
├── codigo_colisiones.md
├── integrador.drawio
└── README.md

ProyectoIntegrador/Assets/
├── Resources/
│   ├── Audio/
│   │   ├── Music/                              # 5 pistas BGM (.mp3 CC-BY 4.0)
│   │   └── SFX/                                # SFX .wav (explosiones, crits, 10 enemigos, monedas, UI)
│   ├── Config/
│   │   └── GameConfig.asset                    # URL proxy Cloudflare Workers, timeouts, SimulateOffline
│   └── Data/
│       ├── trivia_bank.json                    # 60 preguntas locales (ES/EN, dificultad 1..50)
│       └── i18n_fallback.json                  # Catálogo ES/EN completo (incluye pause.*, hud.crit, audio, menu.checking_connection, menu.offline_languages_only)
├── Scenes/
│   └── SampleScene.unity                       # Escena principal WebGL con GameBootstrapper y WonkaAudioLibrary
└── Scripts/
    ├── IncrementalExplosions.Core.asmdef       # noEngineReferences: true (Model + Services)
    ├── Model/
    │   ├── RoundEndBehavior.cs                 # Política inmutable de fin de ronda
    │   ├── GameManager.cs                      # Orquestador con DI (WaveSpawner, ExplosionSystem)
    │   ├── Config/
    │   │   ├── GameBalanceConfig.cs
    │   │   ├── IGameConfig.cs
    │   │   └── GameSettings.cs                 # Config C# puro sin UnityEngine
    │   ├── Grid/
    │   │   ├── GridPos.cs                      # Coordenada 2D en C# puro
    │   │   ├── IReadOnlyBoard.cs
    │   │   ├── IReadOnlyCell.cs
    │   │   ├── IReadOnlyPlayerState.cs
    │   │   ├── IEntityVisitor.cs               # Double dispatch sobre jerarquía Entity
    │   │   ├── Board.cs                        # SpawnEntity polimórfico + GetCrossCells único
    │   │   ├── Cell.cs
    │   │   ├── Entity.cs                       # TryMergeInto, MarkBrittle, abstract Accept<TResult>
    │   │   ├── Coin.cs
    │   │   ├── CoinType.cs
    │   │   ├── Explosion.cs
    │   │   ├── IExplosionSystem.cs
    │   │   ├── ExplosionSystem.cs
    │   │   └── Player.cs                       # Invariantes + TryDebit bloqueando negativos
    │   ├── Collisions/
    │   │   ├── ICombatEventSink.cs
    │   │   ├── IEntryRule.cs
    │   │   ├── SolidBodyEntryRule.cs
    │   │   ├── ICollisionResolver.cs
    │   │   ├── ExplosionCollision.cs           # Tipado fuerte + DestroyBrittleCoinIfPresent
    │   │   └── CoinCollision.cs
    │   ├── Enemies/
    │   │   ├── Enemy.cs                        # abstract Type, BaseHealth, UnlockRound, Create; TakeDamage retorna int
    │   │   ├── EnemyType.cs
    │   │   ├── IEnemyFactory.cs
    │   │   ├── EnemyFactory.cs                 # Catálogo de prototipos Dictionary<EnemyType, Enemy> sin switch
    │   │   ├── IWaveSpawner.cs
    │   │   ├── WaveSpawner.cs
    │   │   ├── RoundEnemiesData.cs             # Ordenación por UnlockRound desde prototipos sin switch
    │   │   └── Types/ (BasicEnemy, EvasiveEnemy, GreedyEnemy, TankEnemy, GhostEnemy,
    │   │               FastEnemy, MimicEnemy, ImmolatorEnemy, ToothDecayEnemy, TeleporterEnemy)
    │   ├── Economy/
    │   │   ├── UpgradeType.cs
    │   │   ├── PlayerStatsCalculator.cs        # Calcula PlayerCombatStats con protección overflow
    │   │   ├── StoreManager.cs                 # Costo saturado a int.MaxValue + evento OnUpgradePurchased
    │   │   ├── TaxManager.cs                   # Impuesto saturado a int.MaxValue + RestoreTax
    │   │   └── TriviaRewardCalculator.cs
    │   └── Persistence/
    │       ├── SaveData.cs
    │       └── ISaveStorage.cs
    ├── Services/
    │   ├── ITextResourceLoader.cs
    │   ├── ITutorialPreferencesStorage.cs      # Persistencia de preferencia de tutorial
    │   ├── JsonFallbackUtility.cs
    │   ├── Audio/
    │   │   ├── IAudioService.cs
    │   │   ├── NullAudioService.cs
    │   │   ├── MusicContext.cs
    │   │   ├── CoinTierResolver.cs
    │   │   ├── AudioSelectionMath.cs
    │   │   └── IAudioPreferencesStorage.cs
    │   ├── Http/
    │   │   ├── HttpResponse.cs
    │   │   ├── IHttpClient.cs
    │   │   └── ITranslationCache.cs
    │   ├── Trivia/
    │   │   ├── TriviaQuestion.cs
    │   │   ├── ITriviaService.cs               # Expone HandlesTranslation
    │   │   ├── LocalJsonTriviaService.cs
    │   │   ├── GeminiTriviaService.cs
    │   │   └── FallbackTriviaService.cs
    │   └── Translation/
    │       ├── ITranslationService.cs          # Expone CheckApiAvailabilityAsync(CancellationToken)
    │       ├── SupportedLanguages.cs           # 10 idiomas + IsLocalLanguage (es/en)
    │       ├── LocalTranslationService.cs
    │       ├── ApiTranslationService.cs        # Sonda HTTP <= 2s de disponibilidad + batch MyMemory
    │       └── FallbackTranslationService.cs   # Delega CheckApiAvailabilityAsync en _primary
    ├── ViewContracts/
    │   ├── IncrementalExplosions.ViewContracts.asmdef   # noEngineReferences: true; depende solo de Core
    │   ├── IMenuView.cs
    │   ├── IGameView.cs                        # Incluye ShowNewEnemyPopup
    │   ├── IPauseView.cs                       # Incluye OnTutorialClicked
    │   ├── ITutorialView.cs
    │   ├── TutorialEnemyEntryDto.cs
    │   ├── ITriviaView.cs
    │   ├── IStoreView.cs / StoreItemDto.cs
    │   ├── ITaxView.cs
    │   └── IGameOverView.cs
    ├── Presenters/
    │   ├── IncrementalExplosions.Presenters.asmdef      # noEngineReferences: true; depende de Core + ViewContracts
    │   ├── LocalizationSubscription.cs         # Suscripción i18n compartida IDisposable
    │   ├── EnemyCatalogText.cs                 # Textos localizados de los 10 enemigos para tutorial y popups
    │   ├── MenuPresenter.cs                    # OnLanguageDropdownRequested, sonda async con cancelación y bloqueo offline
    │   ├── GamePresenter.cs                    # Dispara ShowNewEnemyPopup al iniciar ronda con enemigo nuevo
    │   ├── PausePresenter.cs                   # Conecta acceso a TutorialPresenter
    │   ├── TutorialPresenter.cs                # Flujo de tutorial con persistencia e i18n dinámico
    │   ├── TriviaPresenter.cs                  # Máquina de estados TriviaPhase + idempotencia
    │   ├── StorePresenter.cs
    │   ├── TaxPresenter.cs
    │   ├── GameOverPresenter.cs
    │   ├── RoundHubPresenter.cs                # Coordinador delgado entre rondas (RoundHubPhase)
    │   ├── ExecutePresenter.cs
    │   └── InputPresenter.cs
    ├── Infrastructure/
    │   ├── IncrementalExplosions.Infrastructure.asmdef   # Depende de Core; referencia UnityEngine
    │   ├── GridPosExtensions.cs
    │   ├── Config/GameConfig.cs                # ScriptableObject fuera de Core
    │   ├── Http/UnityHttpClient.cs
    │   ├── Http/PlayerPrefsTranslationCache.cs
    │   ├── Persistence/LocalStorage.cs
    │   ├── Persistence/PlayerPrefsTutorialPreferencesStorage.cs
    │   ├── Audio/PlayerPrefsAudioPreferencesStorage.cs
    │   └── Resources/UnityTextResourceLoader.cs
    └── Views/
        ├── IncrementalExplosions.Views.asmdef  # Depende de Core, ViewContracts, Presenters, Infrastructure y UnityEngine.UI
        ├── WonkaUiFactory.cs                   # Outline condicional (grayscale >= 0.35f)
        ├── WonkaProceduralSpriteCatalog.cs     # Sprites pixel-art 16x16 extraídos de UnityGameView
        ├── WorldPopupController.cs             # Popups en mundo (críticos, daño y monedas)
        ├── WorldPopupMath.cs                   # Trayectoria angular, ráfagas y fórmulas de shake
        ├── UnityAudioService.cs                # Crossfade dual BGM, ducking, pool SFX y unlock WebGL
        ├── WonkaAudioLibrary.cs                # ScriptableObject de clips con fallback Resources/Audio
        ├── GameBootstrapper.cs
        ├── GameLoopExecute.cs
        ├── InputView.cs
        ├── UnityMenuView.cs                    # Selector con atenuación/bloqueo offline y banner de estado/advertencia
        ├── UnityGameView.cs                    # RenderBoard vía EntityVisualVisitor, banner nuevo enemigo 2s, fade Teleporter y cámara shake
        ├── UnityPauseView.cs                   # Incluye botón de libro para abrir Tutorial
        ├── UnityTutorialView.cs                # Controles visuales y catálogo scrolleable de enemigos
        ├── UnityTriviaView.cs
        ├── UnityStoreView.cs
        ├── UnityTaxView.cs
        └── UnityGameOverView.cs
Tests/EditMode/
├── IncrementalExplosions.Tests.asmdef
├── CorePurityTests.cs                          # Verifica cero referencias a UnityEngine/Editor en Core
├── CollisionSystemTests.cs                     # Colisiones desacopladas de GameManager + cruz compartida
├── RoundPresentersTests.cs                     # Idempotencia Trivia/Tax + validación RoundEndBehavior
├── Stage2CoreTests.cs
├── Stage3EnemyTests.cs                         # Incluye prototipos polimórficos, custom injection y fallback
├── Stage4EconomyTests.cs                       # Incluye saturación de costos y bloqueo de débito negativo
├── Stage5LocalServicesAndFlowTests.cs
├── Stage6ApiServicesTests.cs                   # Incluye sonda CheckApiAvailabilityAsync, bloqueo offline y cancelación Hide()
├── Stage7PersistenceTests.cs
└── WorldPopupAndAudioTests.cs                  # Cobertura de WorldPopupMath, AudioSelectionMath y presenters audio
```

---

## 3. Resumen de Contratos Clave Actualizados

### 3.1. `Model.Config` y `Model.Grid`
- **`GridPos` (`struct` en C# puro):** reemplaza a `UnityEngine.Vector2Int` en todo `Core` (`x`, `y`, `zero`, `up`, `down`, `left`, `right`, `+`, `-`, `*`, `==`, `!=`). [`GridPosExtensions`](../ProyectoIntegrador/Assets/Scripts/Infrastructure/GridPosExtensions.cs) provee conversión explícita en `Infrastructure`/`Views`.
- **`IGameConfig` / `GameSettings`:** contratos de configuración en `Core`; `GameConfig` (`ScriptableObject`) reside en `Infrastructure/Config/` implementando `IGameConfig`.
- **`IReadOnlyCell` / `IReadOnlyBoard` / `IReadOnlyPlayerState`:** interfaces de solo lectura expuestas por `Cell`, `Board` y `Player` hacia `IGameView`.
- **`Board`:** `SpawnEntity(Entity, GridPos, ICombatEventSink)` delega el merge en `entity.TryMergeInto(cell)`; `GetCrossCells(GridPos, int)` concentra el cálculo cardinal en cruz.
- **`Entity`:**
  - `public abstract int Precedence { get; }`
  - `public virtual bool BlocksMovement => false;` / `CanConsumeCoins => false;` / `IsDestructibleByExplosion => false;`
  - `public virtual bool TryMergeInto(Cell cell) => false;`
  - `public virtual void MarkBrittle() { }`
  - `public abstract TResult Accept<TResult>(IEntityVisitor<TResult> visitor);`
- **`IEntityVisitor<out TResult>`:** `VisitPlayer`, `VisitExplosion`, `VisitCoin`, `VisitEnemy`, `VisitGhostEnemy`, `VisitImmolatorEnemy`, `VisitTeleporterEnemy`.
- **`Player`:** propiedades mutables protegidas con `private set`; invariantes encapsulados en `TryDebit(int)` (retorna `false` si `amount < 0`), `ApplyCombatStats(PlayerCombatStats)`, `SettleEarnings(int)`, `SettleRoundEarningsToBalance()`, `TickCooldowns(float)`, `ResetForRound(GridPos)`.
- **`IExplosionSystem` / `ExplosionSystem`:** gestiona ciclo de vida de `ActiveExplosions` y disparo de cruces críticas usando `Board.GetCrossCells` y `PlayerStatsCalculator.CalculateCritChance`.

### 3.2. `Model.Collisions`
- **`ICombatEventSink`:** `{ Board Board { get; } void RecordDamageDealt(int amount); void NotifyEnemyDamaged(GridPos position, int damage, bool isCritical); void OnCoinCollected(Coin coin); void OnCoinDestroyed(Coin coin); void OnEnemyKilled(Enemy enemy, bool dropCoins); }`.
- **`IEntryRule` / `SolidBodyEntryRule`:** regla de entrada preventiva para cuerpos con `BlocksMovement`.
- **`ICollisionResolver`:** implementado por **`ExplosionCollision(Explosion)`** (incluye helper estático `DestroyBrittleCoinIfPresent`) y **`CoinCollision(Coin)`**.

### 3.3. `Model.Enemies`
- **`Enemy`:** define contrato polimórfico `public abstract EnemyType Type { get; }`, `public abstract int BaseHealth { get; }`, `public abstract int UnlockRound { get; }` y `public abstract Enemy Create(int health, System.Random rng = null);`; `TakeDamage(...)` retorna `int` con el daño real aplicado (`0` si invulnerable/muerto). Cada una de las 10 subclases define `public const int DefaultHealth` e implementa su construcción y metadatos.
- **`EnemyFactory`:** expone `CreateDefaultPrototypes()`, `BuildPrototypeList(...)` y `BuildPrototypeMap(...)` con validación contra nulos, listas vacías o tipos duplicados; constructor admite `IEnumerable<Enemy> enemyPrototypes = null`; resuelve `GetBaseHealth` y `Create` vía `Dictionary<EnemyType, Enemy>` con fallback a `BasicEnemy` (0 `switch`).
- **`RoundEnemiesData`:** constructor admite `IEnumerable<Enemy> enemyPrototypes = null`; ordena prototipos por `UnlockRound` ascendente y resuelve `GetUnlockRound` y `GetUnlockedTypes` mediante catálogo polimórfico (sin array estático `OrderedTypes` ni `switch`).
- **`ToothDecayEnemy`:** en `MarkCellCoinsBrittle`, invoca `entity.MarkBrittle()` sin `is Coin`.
- **`IWaveSpawner` / `WaveSpawner`:** cola `pendingWaveSpawns` y temporizador de spawn por oleada desacoplados de `GameManager`.

### 3.4. `Model.Economy` y `GameManager`
- **`PlayerStatsCalculator`:** calcula `PlayerCombatStats` con protección `long` contra overflow en radio y daño.
- **`StoreManager`:** `GetCost` calcula en `double` y satura a `int.MaxValue` (mínimo `1`); `CanAfford`/`BuyUpgrade` validan `cost > 0` y `currentLevel < int.MaxValue`; dispara `OnUpgradePurchased`.
- **`TaxManager`:** `CalculateTaxForRound` satura a `int.MaxValue`; añade `RestoreTax(int round, int nextTaxAmount)` para Etapa 7.
- **`RoundEndBehavior`:** `AutoAdvance = 0`, `WaitAndSettle = 1`, `WaitAndDeferSettlement = 2`.
- **`GameManager`:** constructor principal con inyección de dependencias (`Board`, `Player`, `StoreManager`, `TaxManager`, `RoundEnemiesData`, `IEnemyFactory`, `IWaveSpawner`, `IExplosionSystem`, `Random`, `RoundEndBehavior`) más constructor por defecto para producción/tests. `RoundDuration` tiene `private set`; se eliminó `SetDebugRoundDuration`; `OnEnemyDamaged` emite `(GridPos, int, bool isCritical)`.

### 3.5. `Services` e `Infrastructure`
- **`ITextResourceLoader` / `UnityTextResourceLoader`:** abstrae `Resources.Load<TextAsset>` para que `LocalJsonTriviaService` y `LocalTranslationService` sigan en `Core` puro.
- **`ITriviaService`:** agrega `bool HandlesTranslation { get; }` para eliminar chequeos concretos en `FallbackTriviaService`.
- **`ITranslationService` / `SupportedLanguages` / `i18n_fallback.json`:**
  - `ITranslationService.CheckApiAvailabilityAsync(CancellationToken ct = default)` implementado por `ApiTranslationService` (`DefaultAvailabilityProbeTimeoutSeconds = 2f`, sonda HTTP `GET` sin red si `_isOfflineProvider()` es `true`), `FallbackTranslationService` (delega al primario capturando errores/timeouts) y `LocalTranslationService` (`false`).
  - `SupportedLanguages.IsLocalLanguage(string)` identifica `es` y `en` como idiomas locales disponibles offline.
  - `i18n_fallback.json` incorpora `menu.checking_connection` y `menu.offline_languages_only` en ES/EN.
- **`Services/Audio/` + `Infrastructure/Audio/`:** `IAudioService`, `NullAudioService`, `MusicContext`, `CoinTierResolver`, `AudioSelectionMath`, `IAudioPreferencesStorage`, `PlayerPrefsAudioPreferencesStorage`.

### 3.6. `Presenters` y `Views`
- **Presentadores de ronda separados por SRP:** `TriviaPresenter` (`TriviaPhase` + `OnTriviaAnswerEvaluated`), `StorePresenter`, `TaxPresenter` y coordinador `RoundHubPresenter` (`RoundHubPhase`), validando `RoundEndBehavior` en frontera.
- **`IMenuView` / `MenuPresenter`:** agrega `SetLanguageStatusMessage(string message, bool isWarning = false)`, `OpenLanguageDropdown(IReadOnlyCollection<string> enabledLanguages)` y evento `OnLanguageDropdownRequested`; `MenuPresenter.RequestLanguageDropdownAsync()` ejecuta el chequeo async, habilita los 10 idiomas online o solo `es`/`en` offline mostrando aviso, y cancela la sonda vía `CancellationTokenSource` en `Hide()`, `Show()`, `SwitchLanguageAsync()` y `Dispose()`.
- **`UnityMenuView`:** `ToggleDropdown()` solicita apertura vía `OnLanguageDropdownRequested`; `OpenLanguageDropdown(...)` deshabilita y atenúa (`DisabledRowColor`/`DisabledLabelColor`) los botones de idiomas remotos sin conexión, y `RefreshLanguageStatus()` renderiza mensajes informativos o de advertencia.
- **`LocalizationSubscription`:** unifica suscripción/desuscripción y aplicación inicial de `ITranslationService.OnLanguageChanged` en los 7 presentadores localizados.
- **`ExecutePresenter` / `InputPresenter`:** eliminan `RefreshView()` redundante (todo estado cambia por `OnStateChanged`).
- **`UnityGameView`:** renderiza entidades mediante `EntityVisualVisitor` + `WonkaProceduralSpriteCatalog` + `WorldPopupController` (con cámara micro-shake y sin textos duplicados ni chequeos `is` sobre entidades).
- **`WonkaUiFactory`:** evita agregar `Outline` oscuro sobre texto oscuro (`color.grayscale >= 0.35f`) y usa `effectDistance = (1f, -1f)`.

---

## 4. Organización Modular (Sin Solapamiento de Capas)

1. **`Core` (`IncrementalExplosions.Core.asmdef`):** `Model/**`, `Services/**` — `"noEngineReferences": true`, 0 dependencias; compilable y verificable de forma aislada en C# puro.
2. **`ViewContracts` (`IncrementalExplosions.ViewContracts.asmdef`):** interfaces `I*View` y DTOs (`StoreItemDto`, `TutorialEnemyEntryDto`) — `"noEngineReferences": true`, depende únicamente de `Core`.
3. **`Presenters` (`IncrementalExplosions.Presenters.asmdef`):** `Presenters/**` — `"noEngineReferences": true`, depende de `Core` y `ViewContracts` (nunca de `Views` ni `Infrastructure`).
4. **`Infrastructure` (`IncrementalExplosions.Infrastructure.asmdef`):** adaptadores concretos de `UnityEngine`, HTTP, `PlayerPrefs`, `Resources` y `ScriptableObject` `GameConfig` (depende de `Core`).
5. **`Views` (`IncrementalExplosions.Views.asmdef`):** Composition Root `GameBootstrapper`, vistas `MonoBehaviour` (que solo importan `ViewContracts`), UI Wonka, catálogo procedural, popups en mundo y motor de audio.
6. **`Tests/EditMode` (`IncrementalExplosions.Tests.asmdef`):** 10 suites independientes (**86 tests `[Test]`**) cubriendo pureza y fronteras de capas `.asmdef`, colisiones, economía/overflow, los 10 enemigos, servicios/fallback, presentadores/tutorial, persistencia y popups/audio.

---

## 5. Criterios de Aceptación y Estado de Verificación

- [x] **Pureza y fronteras `.asmdef`:** `Core`, `ViewContracts` y `Presenters` con `"noEngineReferences": true`, dependencias acíclicas verificadas por reflexión en `CorePurityTests` (`5` tests).
- [x] **Desacoplamiento SOLID y Polimorfismo:** `GameManager`, `RoundHubPresenter`, colisiones, `Board.SpawnEntity`, `ToothDecayEnemy`, `Enemy` / `EnemyFactory` / `RoundEnemiesData` (0 `switch` sobre `EnemyType`), `FallbackTriviaService` y `UnityGameView` (`IEntityVisitor` con `VisitTeleporterEnemy`) operan sin acoplamientos circulares ni chequeos explícitos `is <TipoConcreto>`.
- [x] **Economía y seguridad de frontera:** saturación a `int.MaxValue` en `StoreManager`/`TaxManager`, protección contra overflow en `PlayerStatsCalculator`, bloqueo de débito negativo en `Player.TryDebit` e idempotencia en `TriviaPresenter`/`TaxPresenter`.
- [x] **Proxy Gemini productivo, fallback offline y selector de idioma:** proxy desplegado en Cloudflare Workers con `gemini-3.1-flash-lite`, subtemas diversos y mezcla server-side + banco local `60` preguntas + sonda HTTP real (`<= 2s`) en `CheckApiAvailabilityAsync` que bloquea los 8 idiomas remotos y muestra aviso cuando no hay conexión.
- [x] **Popups en mundo, audio CC-BY 4.0, tutorial, desbloqueos y persistencia (Etapa 7):** `LocalStorage`, `WorldPopupController`, `UnityAudioService`, `WonkaAudioLibrary` en escena, `TutorialPresenter`/`UnityTutorialView`, popup de desbloqueo de enemigo de 2s, fade de `Teleporter` y fix visual de `Outline` integrados.
- [x] **Suite EditMode (10 suites / 86 tests):** `CorePurityTests` (5), `CollisionSystemTests` (2), `RoundPresentersTests` (4), `Stage2CoreTests` (11), `Stage3EnemyTests` (15), `Stage4EconomyTests` (10), `Stage5LocalServicesAndFlowTests` (8), `Stage6ApiServicesTests` (12), `Stage7PersistenceTests` (3), `WorldPopupAndAudioTests` (16). *(Última corrida CLI registrada: `82/82` en `c6b98f2` + `4` tests añadidos en `f4ff447` y `e0a58f2` = `86` tests totales).*

---

## 6. Registro Consolidado de Cambios Respecto al Plan Original

| Área | Estado en `IMPLEMENTATION_PLAN.md` (base) | Estado actual en `IMPLEMENTATION_PLAN_ACTUALIZADO.md` |
|---|---|---|
| **Asamblajes y `UnityEngine`** | `Core` permitía `Vector2Int`/`JsonUtility`; `GameConfig`, `UnityHttpClient`, `PlayerPrefsTranslationCache` y `LocalStorage` dentro de `Core`. | 5 capas `.asmdef`: `Core`, `ViewContracts` y `Presenters` con `"noEngineReferences": true` (validados por reflexión en `CorePurityTests`); `GridPos` + `IGameConfig`/`GameSettings` + `ITextResourceLoader`; adaptadores en `Infrastructure.asmdef`; vistas en `Views.asmdef` acopladas solo a `ViewContracts`. |
| **Orquestación de combate** | `GameManager` monolítico con `SetDebugRoundDuration`, flags mutables y colas/explosiones inline. | DI con `IWaveSpawner`, `IExplosionSystem` y `PlayerStatsCalculator`; `RoundEndBehavior` inmutable; `SetDebugRoundDuration` eliminado. |
| **Colisiones** | `CollisionManager` + `EnemyCollision` con downcasting y `OnEnemyDamaged(Vector2Int, int)`. | `IEntryRule`, `SolidBodyEntryRule`, `ICollisionResolver`, `ICombatEventSink`, `Enemy.TakeDamage` retorna `int` y `OnEnemyDamaged(GridPos, int, bool)`. |
| **Polimorfismo** | `Board.SpawnEntity` usaba `if (entity is Coin)`, `UnityGameView` usaba múltiples `is`/`switch`, `FallbackTriviaService` chequeaba tipo concreto; `EnemyFactory` y `RoundEnemiesData` usaban `switch (type)` y array `OrderedTypes`. | `Entity.TryMergeInto`, `MarkBrittle`, `IEntityVisitor<TResult>` (`Accept`), diccionarios de sprites, `ITriviaService.HandlesTranslation`; `Enemy` (`BaseHealth`, `UnlockRound`, `Create`) y `Dictionary<EnemyType, Enemy>` en `EnemyFactory`/`RoundEnemiesData` (0 `switch`). |
| **Economía** | Cast directo `(int)` en costos/impuestos (overflow a negativo en niveles altos) y `TryDebit` aceptaba `amount <= 0`. | Saturación a `int.MaxValue` en `StoreManager`/`TaxManager`, guarda `long` en `PlayerStatsCalculator` y `TryDebit` rechaza `amount < 0`. |
| **Presenters y Vistas** | `RoundHubPresenter` monolítico; doble `RefreshView()`; `UnityGameView` de >1500 líneas con banners fijos y texto duplicado por `Outline`. | `TriviaPresenter` (`TriviaPhase`), `StorePresenter`, `TaxPresenter`, `LocalizationSubscription`; `WonkaProceduralSpriteCatalog`, `WorldPopupController`, screen-shake, `UnityAudioService` y fix de `Outline` en `WonkaUiFactory`. |
| **Traducción offline y selector de idioma** | Sin chequeo previo de red: al estar offline permitía elegir cualquiera de los 10 idiomas y caía silenciosamente a inglés sin aviso. | `ITranslationService.CheckApiAvailabilityAsync` (sonda HTTP real `<= 2s`); `MenuPresenter.RequestLanguageDropdownAsync()` bloquea los 8 idiomas remotos dejando `es`/`en` y `UnityMenuView` muestra aviso de advertencia. |
| **Proxy Gemini** | Especificación genérica inicial sin subtemas ni ajuste de latencia/modelo. | Cloudflare Worker (`gemini-3.1-flash-lite`, `thinkingLevel: "minimal"`, 20 subtemas, anti-cliché y Fisher-Yates en servidor). |
| **Onboarding y feedback de enemigos** | Sin tutorial ni aviso visual al aparecer enemigos nuevos; `Teleporter` sin animación de aparición. | `TutorialPresenter` + `UnityTutorialView` (accesible en primer inicio y desde Pausa), popup de desbloqueo de enemigo de 2s en `UnityGameView` y `TeleportAppearRemaining` + `VisitTeleporterEnemy` para fade-in/parpadeo. |
