# Incremental Explosions — Proyecto Integrador IAP 2026 (Piazza - Lutz)

## 1. Temática Activa e Identidad Visual
- **Temática:** *Charlie and the Chocolate Factory* (Fábrica de Chocolate).
- **Convención de código:** 100% de las clases, métodos, propiedades y namespaces en **inglés**.
- **Ambientación:** Grilla 2D ambientada en las salas de la fábrica de Wonka; las explosiones en cruz son estallidos de caramelo/chocolate a presión, las monedas son *Golden Tickets* / monedas de chocolate de distinto valor visual, y los impuestos cada 5 rondas son las auditorías/costos de mantenimiento de la fábrica.

---

## 2. Arquitectura MVP y Diseño Orientado a Objetos (`integrador.drawio`)

El sistema implementa **Model–View–Presenter (MVP)** estricto para desacoplar `MonoBehaviour` (Unity) de la lógica de negocio:

### Vistas (`Views` — `MonoBehaviour`)
- `IMenuView` / `UnityMenuView`: Menú principal temático Wonka (*Nueva partida*, *Continuar*, estado de carga `SetLanguageLoading` con `menu.translating` y un **menú desplegable colapsable (*Dropdown*)** con los **10 idiomas** de `SupportedLanguages.All`: `ES`, `EN`, `DE`, `FR`, `IT`, `PT`, `RU`, `ZH`, `JA`, `KO`, botón disparador `LanguageDropdownButton` + overlay `LanguageDropdownOverlay` con cierre automático); pantalla inicial al iniciar la aplicación (`GameBootstrapper`) apoyada en fuente multi-escritura (`WonkaUiFactory`).
- `IGameView` / `UnityGameView`: Renderizado de la grilla, jugador, los 10 tipos de enemigos, explosiones (incluyendo tinte dorado/pulso en críticos), monedas, pop-ups flotantes de daño (*Damage Pop* rojo con borde blanco, `0.4s/0.7s/0.3s`), botón compacto de Pausa (`PauseButton` debajo del HUD izquierdo disparando `OnPauseClicked`) y HUD localizado en moneda `₩` (izquierda: ronda y tiempo; derecha: saldo general y ganancias de ronda, sin `DMG` en pantalla), con slots `[SerializeField]` opcionales para sprites en `Assets/Sprites/` (y fallback procedural temático).
- `IPauseView` / `UnityPauseView`: Modal centrado temático Wonka de Pausa durante combate con botones localizados para **Continuar** (`pause.resume`), **Reiniciar (Ronda 1)** (`pause.restart`) y **Menú Principal** (`pause.main_menu`).
- `GameBootstrapper`: *Composition Root* de la escena que arranca siempre en el Menú Principal, carga `GameConfig` (`Resources/Config/GameConfig.asset`) con overrides API opcionales en Inspector (`useInspectorApiOverrides`, `geminiProxyUrlOverride`, timeouts y `simulateOffline` en vivo), instancia `UnityHttpClient`, `PlayerPrefsTranslationCache`, `FallbackTranslationService`, `LocalJsonTriviaService` + `FallbackTriviaService` (conectados a `_translationService` para traducir preguntas/opciones locales a cualquiera de los 10 idiomas) y `UnityPauseView` + `PausePresenter`, y al iniciar partida aplica los campos de depuración del Inspector (`startRound`, `roundDuration`, `startingBalance` y niveles `radiusLevel`, `timeLevel`, `speedLevel`, `damageLevel`, `luckLevel`) actualizados en vivo mediante `OnValidate()`.
- `InputView`: Captura de teclado (`WASD`/Flechas), pausa/reanudación (`Esc`/`P` -> `InputPresenter.OnPauseInput()`), controles táctiles en pantalla (D-Pad / swipe, ocultables fuera de combate) y atajos de depuración para saltar de ronda en Play Mode (`1–0` rondas de desbloqueo, `+`/`-` o `F1`/`F2` paso de ronda).
- `GameLoopExecute`: Puente del `Update()` de Unity hacia `ExecutePresenter`.
- `ITriviaView` / `UnityTriviaView`: Modal temático entre rondas con decisión previa *Participar* / *Abstenerse* (mostrando ganancias en juego `G ₩` o regla de `G == 0` -> `+25 ₩` / `-30 ₩` deuda **sin mostrar la pregunta**), estado de carga, 4 opciones (`A–D`) y resultado con indicador de origen (`trivia.source_ai` vs `trivia.source_local`).
- `IStoreView` / `UnityStoreView`: Modal temático Wonka entre rondas localizado en `₩` con saldo (rojo si negativo), niveles y costos exponenciales (`1.5^nivel`) de las 5 mejoras (`UpgradeType`), próximo impuesto y rondas restantes.
- `ITaxView` / `UnityTaxView`: Modal de auditoría/cobro obligatorio cada 5 rondas localizado en `₩` con verificación de solvencia.
- `IGameOverView` / `UnityGameOverView`: Pantalla final localizada diferenciando **Victoria** (pagar impuesto de ronda 50) y **Bancarrota** (Game Over), con opciones para reiniciar (`StartNewGame`) o volver al Menú Principal.

### Presentadores (`Presenters` — C# puro)
- `MenuPresenter`: Coordina inicio/carga de partida y cambio asíncrono de idioma entre 10 idiomas vía `ITranslationService`, con guarda de concurrencia (`_isSwitchingLanguage`) y feedback `SetLanguageLoading(bool)`.
- `GamePresenter`, `ExecutePresenter`, `InputPresenter`: Sincronizan el ciclo de juego, colisiones, pop-ups de daño (`OnEnemyDamaged` -> `ShowDamagePopup`), críticos, localización (`UpdateTexts`), solicitud de pausa (HUD `OnPauseClicked` o teclado `Esc`/`P` -> `OnPauseInput`) y movimiento del `Player`.
- `PausePresenter`: Gestiona el menú de pausa (`TogglePause`, `Pause`, `Resume`, `Hide`), congela y reanuda vía `GameManager.SetPaused(bool)`, reinicia desde Ronda 1 o detiene limpio la ronda (`GameManager.StopRound()`) al volver al Menú Principal.
- `RoundHubPresenter`: Orquesta el flujo entre rondas (Etapa 5+: **Trivia (`DeferEarningsSettlement = true`) $\rightarrow$ Tienda $\rightarrow$ Impuestos cada 5 rondas $\rightarrow$ Victoria/Bancarrota o siguiente ronda**; Etapas 7+: **+ Guardado**).
- `GameOverPresenter`: Gestiona la pantalla localizada de **Victoria** / **Bancarrota**, reinicio de partida y retorno al menú principal.

### Modelo y Servicios (`Model` & `Services` — C# puro)
- **Grilla, Entidades y Ciclo (`GameManager`):**
  - `GameManager`: Controla el ciclo de rondas (`StartNewGame`, `StartRound`, `Tick`, `SettleRoundEarnings`, `IsPaused`, `SetPaused`, `StopRound`). Con `IsPaused == true` se congelan temporizador, explosiones, hordas, enemigos y `TryMovePlayer`; `StopRound()` desactiva la ronda y limpia el `Board` al regresar al Menú Principal.
  - `Board` (20×20) y `Cell`: `Board` administra una matriz `Cell[,]` (20×20). Cada `Cell` mantiene una `List<Entity>` ordenada automáticamente por `Precedence` (`1 = Explosion`, `2 = Enemy / Player`, `3 = Coin`); una celda vacía simplemente tiene `Entities.Count == 0` (`IsEmpty == true`, sin clase `Air`). Máximo 1 `Coin` por celda (si se genera otra en la misma celda, acumula su valor) y máximo 1 entidad sólida (`BlocksMovement == true`) por celda.
  - `Entity` (abstracta): `Position` (`Vector2Int`), propiedades polimórficas (`Precedence`, `BlocksMovement`, `CanConsumeCoins`, `IsDestructibleByExplosion`) y métodos `CanEnterCell(Cell)` / `CheckCollision(Cell, GameManager)`. Subclases: `Player`, `Enemy`, `Coin`, `Explosion`.
  - `Player`: Hereda de `Entity` (`Precedence => 2`, `BlocksMovement => true`), con `Direction: Vector2Int`, `Balance`, `RoundEarnings`, `MoveCooldownRemaining`, `ExplosionCooldownRemaining`, `ExplosionRadius`, `ExplosionDamage` y `ExplosionCooldown`. Movimiento discreto celda a celda (`0.12s` cooldown).
  - `CollisionManager` (abstracta): `CanEnter(Entity, Cell)` y `ManageCollision(Entity, Cell, GameManager)`. Subclases: `ExplosionCollision`, `EnemyCollision`, `CoinCollision`. Cada `Cell` ejecuta `ResolveCollisions(GameManager)` sobre un *snapshot* ordenado por `Precedence` (`1 -> 2 -> 3`). Chocar con un enemigo bloquea el paso mediante `EnemyCollision` sin matar al jugador.
- **Economía, Trivia y Críticos (`StoreManager`, `TaxManager`, `TriviaRewardCalculator`, `Luck`):**
  - `StoreManager` y `UpgradeType`: Gestiona el nivel y costo exponencial (`1.5^nivel`) de las 5 mejoras (`Radius`, `Time`, `Speed`, `Damage`, `Luck`), sincronizadas hacia `GameManager` vía `ApplyUpgradesFromStore`.
  - `TaxManager`: Calcula el impuesto cada 5 rondas (`100 * 1.6^(bloque-1)`, R5 `100 ₩` hasta R50 `6872 ₩`), verifica solvencia (`CanAffordTax`) y dispara **Bancarrota** si falla o **Victoria** al pagar en Ronda 50.
  - `TriviaRewardCalculator` y liquidación diferida: Con `DeferEarningsSettlement = true`, las ganancias de ronda (`RoundEarnings`) se liquidan al completar la Trivia mediante `GameManager.SettleRoundEarnings`: si `G > 0` (acierto `2G`, fallo `G/2`, abstenerse `G`); si `G == 0` (acierto `+25 ₩`, fallo `-30 ₩` deuda permitiendo `Balance` negativo, abstenerse `0 ₩`).
  - Golpes críticos y daño: `Explosion.IsCritical` se sortea una vez por cruz según `Luck` (`5%` base + `4%`/nivel, tope `60%`) aplicando `2×` daño; `ExplosionCollision` registra `GameManager.TotalDamageDealtThisRound` y dispara `OnEnemyDamaged` para los pop-ups flotantes.
- **Configuración y Servicios de Trivia/Traducción (`Model.Config` & `Services`):**
  - `GameConfig` (`ScriptableObject` en `Resources/Config/GameConfig.asset`): almacena URL del proxy Gemini (`""` por defecto), timeouts (`5s` trivia / `3s` traducción), tema de trivia, URL de MyMemory y `SimulateOffline` (**cero API keys en el cliente**).
  - `IHttpClient` / `UnityHttpClient` (`UnityWebRequest` asíncrono no bloqueante compatible con WebGL) y `HttpResponse`.
  - `ITriviaService`: `FallbackTriviaService` intenta `GeminiTriviaService` (`POST` JSON al endpoint proxy serverless de `proxy-example/`, timeout `5s`) y ante fallo/timeout/offline/JSON inválido recurre transparentemente a `LocalJsonTriviaService` (`Resources/Data/trivia_bank.json`, 60 preguntas ES/EN de dificultad `1–50`, sin repetir la última). Tanto `LocalJsonTriviaService` (para 8 idiomas distintos a `es`/`en` usando `ITranslationService.TranslateTextsAsync`, exponiendo `HasTranslator`) como `FallbackTriviaService` traducen pregunta y las 4 opciones al idioma seleccionado.
  - `ITranslationService`: `SupportedLanguages` soporta 10 idiomas (`es`, `en`, `de`, `fr`, `it`, `pt`, `ru`, `zh-CN`, `ja`, `ko`). Expone además `TranslateTextsAsync(IReadOnlyList<string>, string sourceLanguage, string targetLanguage, CancellationToken)` para lotes dinámicos. `FallbackTranslationService` intenta `ApiTranslationService` (MyMemory API con lotes `<= 420` chars, fallback por ítem si MyMemory colapsa `\n`, validación `{0}`/`{1}`/`{2}`, caché en memoria `_dynamicTextCache` + `ITranslationCache`/`PlayerPrefsTranslationCache`) y respalda ante cualquier fallo con `LocalTranslationService` (`Resources/Data/i18n_fallback.json`, `73` claves ES/EN con `pause.*`, idioma inicial `"es"`).
  - `proxy-example/`: ejemplos mínimos (`cloudflare-worker.js`, `vercel-api-trivia.js`, `README.md`) con CORS, mapa `LANGUAGE_NAMES` para los 10 idiomas, instrucción estricta de idioma para pregunta y 4 opciones, y esquema JSON estructurado usando `GEMINI_API_KEY` solo en servidor.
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
- [x] **Etapa 4 — Progresión y economía:** `StoreManager` (`UpgradeType`), `TaxManager`, críticos por `Luck` (`Explosion.IsCritical` + `TotalDamageDealtThisRound`), `RoundHubPresenter`, `GameOverPresenter`, `UnityStoreView`/`UnityTaxView`/`UnityGameOverView` y condiciones de victoria (ronda 50) y bancarrota.
- [x] **Etapa 5 — Versión local completa (Hito 17/11):** Flujo completo desde Menú Principal (`MenuPresenter`/`UnityMenuView`), Trivia local (`LocalJsonTriviaService` + `trivia_bank.json` 60 preguntas, `TriviaRewardCalculator` con `+25 ₩`/`-30 ₩` deuda), traducción ES/EN (`LocalTranslationService` + `i18n_fallback.json` 66 claves), moneda `₩`, `Damage Pop` y HUD derecho con `Balance` + `RoundEarnings`.
- [x] **Etapa 6 — Integración de APIs (Hito 20/11 - Preliminar):** `GameConfig` (`Resources/Config/GameConfig.asset`), `IHttpClient`/`UnityHttpClient`, `GeminiTriviaService`/`FallbackTriviaService` (proxy `proxy-example/` con `LANGUAGE_NAMES`), `ApiTranslationService`/`FallbackTranslationService` (10 idiomas via MyMemory + fallback por ítem si colapsa `\n` + caché en memoria y `PlayerPrefsTranslationCache`), menú desplegable colapsable de 10 idiomas, traducción dinámica de trivia local/IA a los 10 idiomas, menú de Pausa (`IPauseView`/`PausePresenter`/`UnityPauseView` + `Esc`/`P`), fuente multi-escritura en `WonkaUiFactory` y `Stage6ApiServicesTests.cs` (`10` tests).
- [x] **Etapa 7 — Persistencia (`LocalStorage`):** `SaveData`, `ISaveStorage`, `LocalStorage` (`PlayerPrefs` / IndexedDB en WebGL bajo `IE_WONKA_SAVE_V1` y preferencia de idioma `IE_WONKA_LANG_V1`), `GameManager.ExportSaveData`/`LoadGame`, `TaxManager.RestoreTax`, auto-guardado al inicio de cada ronda, limpieza en Victoria/Bancarrota, botón **Continuar** en Menú Principal y `Stage7PersistenceTests.cs`.
- [ ] **Etapa 8–9 — WebGL y Entrega Final (27/11):** `EditorBuildSettings.asset` (`SampleScene.unity`), `ProjectSettings.asset` (`webGLDecompressionFallback: 1`, `productName: Incremental Explosions`) y controles táctiles/responsivos listos; falta instalar el módulo **WebGL Build Support** en Unity Hub para exportar el build, más diapositivas y video tráiler.
