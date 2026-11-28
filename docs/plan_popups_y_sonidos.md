# Plan Maestro de Implementación — Popups de Mundo, Juice y Sistema de Audio (`Wonka Edition`)

> **Propósito:** Especificación técnica unificada (reemplaza a `plan_mensajes_popup.md` e integra todo el sistema de música y SFX) lista para ejecución directa por un **Orchestrator Neon con `/swarm`** sobre *Incremental Explosions (Wonka Edition)*.
>
> **Convenciones obligatorias del repositorio:**
> - **Idioma de código:** 100% de los namespaces, clases, structs, enums, interfaces, métodos, propiedades, variables y tests en **inglés** (ver `docs/IMPLEMENTATION_PLAN.md`).
> - **Textos visibles:** localizados mediante `Assets/Resources/Data/i18n_fallback.json` (ES/EN + traducción dinámica vía `ITranslationService`).
> - **Pureza del Core:** `IncrementalExplosions.Core.asmdef` tiene `"noEngineReferences": true` y se valida en `CorePurityTests.CoreAssembly_HasZeroUnityEngineOrEditorReferences`. **Ningún archivo bajo `Model/`, `Presenters/` o `Services/` puede importar `UnityEngine`.**
> - **WebGL-safe y sin dependencia de assets comerciales con copyright:**
>   - UI de popups y sliders 100% procedural con `UnityEngine.UI` (`Text`, `Outline`, `Shadow`, `Slider`).
>   - **Prohibido usar `AudioClip.Create` / `AudioClip.SetData` en runtime** (soporte parcial/inestable en Unity WebGL). Todos los SFX y pistas de música son archivos reales (`.wav`/`.ogg`/`.mp3`) importados como `AudioClip`.
>   - Desbloqueo automático de Web Audio API en el primer gesto del usuario (click/tecla/touch) para respetar políticas de autoplay de navegadores.
> - **Alcance explícitamente excluido:** hit-stop (`Time.timeScale`), partículas/chispas en mundo y música protegida por copyright de la película de 2005 (Danny Elfman / Warner Bros.).

---

## 1. Decisiones de Diseño Acordadas (Sinergia Popups + Audio)

### 1.1 Popups de Crítico y Daño en Posición de Mundo
1. **Popup crítico unificado de 2 líneas sobre cada enemigo golpeado:**
   - Reemplaza al número rojo normal cuando el golpe es crítico:
     - Línea superior: clave `"hud.crit"` → **`¡CRÍTICO!`** (ES) / **`CRIT!`** (EN) *(sin `x2`, porque el número ya muestra el daño duplicado)*.
     - Línea inferior: **daño gigante** (ej. `40`).
   - Los golpes **normales** quedan **rectos (`0°`) y sobrios** (número rojo con contorno claro) para maximizar el contraste cuando entra un crítico.
   - Se **eliminan** ambos banners fijos heredados del HUD superior (`_critFeedbackText`, `_feedbackText`, sus timers y `UpdateFadingBanner`).
2. **Regla estricta de disparo de crítico (1 popup por enemigo efectivamente dañado):**
   - Explosión crítica que golpea **0 enemigos** → **0 popups de crítico**, **0 micro screen-shake**, **0 sonido de impacto crítico** (solo el tinte amarillo de la cruz y el sonido base de explosión).
   - Explosión crítica que golpea **2 enemigos** → **2 popups de crítico** cerca de cada enemigo.
   - Explosión crítica que golpea **5 enemigos** → **5 popups de crítico**, uno en cada enemigo.
   - Explosión crítica sobre enemigo **invulnerable** (ej. `GhostEnemy` invisible, `dealt == 0`) → **0 popups**, **0 shake**, **0 sonido crítico**.

### 1.2 Popups de Monedas y Billetes en Posición de Mundo
3. **Posición, formato y jerarquía por valor (cubre monedas apiladas en una misma celda):**
   - Aparecen en el `GridPos` exacto donde el jugador recogió la moneda/billete (`coin.Position`).
   - Formato: **`+₩{value}`** (`WonkaUiFactory.CurrencySymbol`).
   - Resolución única de tier por valor (`CoinTierResolver.Resolve(int value)`), compartida entre popups y audio:
     - `Bronze` (`value < 15`): cálido bronce discreto.
     - `Silver` (`15 <= value < 50`): plateado brillante.
     - `Gold` (`50 <= value < 100`): dorado Wonka intenso con flash inicial.
     - `GoldenTicket` (`value >= 100`): dorado épico pulsante con overshoot fuerte y doble contorno grueso.

### 1.3 Ángulo, Trayectoria Balística, Anti-Solapamiento y Juice Visual
4. **Ángulo `±30°..±40°` con variación y convención Z de Unity:**
   - **Regla de signo Z en Unity UI:**
     - Inclinado visualmente hacia la **derecha** (`dirSign = +1`, sale arriba-derecha): `localRotation = Quaternion.Euler(0, 0, -tiltDeg)` (horario).
     - Inclinado visualmente hacia la **izquierda** (`dirSign = -1`, sale arriba-izquierda): `localRotation = Quaternion.Euler(0, 0, +tiltDeg)` (antihorario).
   - Críticos: magnitud base `[30°, 40°]` + variación `[-2°, +3°]` → `[28°, 43°]`.
   - Monedas: Bronce `[18°, 28°]`, Plata `[24°, 34°]`, Oro `[28°, 40°]`, Billete Dorado `[30°, 42°]`.
   - **Arco inclinado + anti-solapamiento:** despega siguiendo `dirSign`; dentro de una ventana de ráfaga (`0.08s`), los hits simultáneos alternan signo (`+1, -1, +1...`) con stagger vertical/lateral. Cerca de bordes (`x <= 1` → `+1`, `x >= boardWidth - 2` → `-1`) lanza hacia adentro y hace clamping dentro de `_worldPopupsRoot.rect`.
5. **Dopamina visual:**
   - **Crítico:** animación elástica agresiva (`0.35 → 1.55` con squash/stretch `(1.62, 1.48)`, rebote `1.55 → 0.96 → 1.12 → 1.05`), flash blanco puro → dorado eléctrico ↔ naranja fuego, micro-wobble rotacional inicial (`±6°`), doble contorno grueso Wonka oscuro + sombra, `SetAsLastSibling()`.
   - **Micro screen-shake de cámara:** dispara **solo** en golpes críticos reales (`ShowDamagePopup(..., isCritical: true)`), escalando suavemente en multi-hit (`intensity = Min(0.32, 0.14 + 0.045 * (N - 1))`, `duration = Min(0.20, 0.14 + 0.015 * (N - 1))`), siempre relativo a `_cameraBasePosition` (cero deriva) y restaurado en `Hide()` / `ConfigureCamera()`.

### 1.4 Música Sin Copyright y Diseño Anti-Fatiga (Rondas 1–50)
6. **Derechos de autor y estrategia musical:**
   - La música de *Charlie y la fábrica de chocolate* (2005, Danny Elfman) tiene copyright activo y está descartada.
   - **Pipeline híbrido:**
     - **Principal (IA sin copyright — Google Lyria 3.5 vía `gemini-api music`):** 5 pistas instrumentales originales inspiradas en el *mood* orquestal caprichoso/oscuro-juguetón (celesta, glockenspiel, cuerdas pizzicato, fagot, clavicémbalo, vals/marcha mecánica de fábrica — **sin mencionar la película ni a Elfman en los prompts**).
     - **Alternativa documentada (CC-BY 4.0 Kevin MacLeod / Incompetech):** lista curada de 5 pistas libres con atribución lista en `docs/AUDIO_CREDITS.md` (*Magic Escape Room*, *Grand Dark Waltz Allegro*, *The Cannery*, *Scheming Weasel (Faster)*, *Darkest Child*).
     - **Reemplazo libre:** cualquier pista o SFX puede sobreescribirse arrastrando `AudioClip` en el `ScriptableObject` `WonkaAudioLibrary` sin tocar código.
7. **Anti-fatiga en partidas largas (15–30+ minutos):**
   - **1 pista calmada de Menú** (vals de celesta / caja de música) + **playlist rotativa de 4 pistas variadas de Gameplay** mediante `ShuffleBagSelector` (nunca repite la misma pista dos veces seguidas y recorre el ciclo completo antes de barajar de nuevo) con **crossfade suave de 2.5s** al terminar cada tema.
   - **Ducking suave al ~35% (0.35s)** al entrar en **Trivia, Tienda, Impuestos o Pausa** (da descanso auditivo sin reiniciar la pista ni cortar el ritmo, y deja brillar los SFX de UI/economía).
   - **Fade-out suave (0.6s)** en **Game Over / Victoria** para que destaque limpio el jingle final.
   - **Presupuesto WebGL:** pistas de ~90–120s con fade-in/out limpio de 1.5s, `LoadType = CompressedInMemory`, 22–32 kHz (~6–10 MB totales en heap).

### 1.5 Efectos de Sonido (SFX) y Sinergia Dopamínica
8. **Catálogo completo de SFX (generados offline vía `tools/generate_sfx.py` en `.wav` mono 22050 Hz, `DecompressOnLoad`):**
   - **Explosiones:** 4 variantes aleatorias anti-repetición (`sfx_explosion_01..04.wav`) + micro variación de pitch (`±5%`).
   - **Impacto Crítico (sinergia con popup + shake):** 3 variantes (`sfx_crit_impact_01..03.wav`, punch grave + campana cristalina Wonka). Dispara **solo** si el crítico daña ≥1 enemigo; ante multi-hit simultáneo (2–5 enemigos) escala brillo/pitch/volumen (o escalona hasta 3 micro-chimes de 35ms) evitando clipping.
   - **10 tipos de enemigos (muerte diferenciada, 2–3 variantes cada uno):** timbre único por `EnemyType` (`Basic`, `Evasive`, `Greedy`, `Tank`, `Ghost`, `Fast`, `Mimic`, `Immolator`, `ToothDecay`, `Teleporter`), con limitador de polifonía (máx. 3 voces simultáneas con micro-stagger de 25ms si mueren 5 enemigos a la vez).
   - **Habilidades enemigas con evento existente en modelo:** detonación de `Immolator` (`sfx_immolator_detonate_01..02.wav`) y moneda robada/destruida por `Greedy`/`ToothDecay` (`sfx_coin_destroyed_01..02.wav`).
   - **Monedas y Billete Dorado (sinergia con popups por tier):**
     - `Bronze` (3 variantes), `Silver` (3 variantes), `Gold` (`+₩50`, 3 variantes con acorde dorado + shimmer), `GoldenTicket` (`+₩100`, 2 variantes con arpegio mágico de celesta/arpa).
     - **Combo de pitch ascendente:** recoger varias monedas dentro de `0.90s` sube el pitch progresivamente (`+0.04` por moneda, tope `+0.28`).
   - **Progresión, Economía y UI:**
     - Compra de mejora en Tienda (`sfx_store_buy_01..02.wav`).
     - Pago exitoso de Impuesto (`sfx_tax_paid.wav`).
     - Trivia correcta (`sfx_trivia_correct.wav`) y Trivia incorrecta (`sfx_trivia_wrong.wav`).
     - Bancarrota / Game Over (`sfx_gameover_bankrupt.wav`) y **Victoria Ronda 50** (`sfx_gameover_victory.wav`).
     - Click sutil de botones UI (`sfx_ui_click_01..02.wav`).

### 1.6 Controles de Audio en UI y Persistencia
9. **Sliders independientes de Música y SFX:**
   - Dos sliders Wonka (`MÚSICA` y `EFECTOS`, `0%–100%`) tanto en **Menú Principal** (`UnityMenuView`) como en **Menú de Pausa** (`UnityPauseView`), siempre sincronizados entre sí.
   - Persistidos en `PlayerPrefs` (IndexedDB en WebGL) mediante `PlayerPrefsAudioPreferencesStorage` con claves separadas (`IE_WONKA_MUSIC_VOL_V1`, `IE_WONKA_SFX_VOL_V1`) — **independientes del save de partida** (reiniciar partida o quedar en bancarrota jamás borra los volúmenes elegidos).

---

## 2. Arquitectura y Contratos Congelados

```mermaid
flowchart LR
    subgraph CORE["IncrementalExplosions.Core (100% C# Puro — cero UnityEngine)"]
        EC["ExplosionCollision<br/>(dealt > 0)"] -->|"NotifyEnemyDamaged(pos, dmg, isCrit)"| GM["GameManager"]
        CC["CoinCollision"] -->|"OnCoinCollected / OnCoinDestroyed"| GM
        GM --> GP["GamePresenter"]
        TR["CoinTierResolver<br/>(Bronze/Silver/Gold/Ticket)"]
        ASM["AudioSelectionMath<br/>(ShuffleBag, CoinCombo, CritBurst)"]
        IAS["IAudioService + NullAudioService"]
        GP --> IAS
        SP["Store / Tax / Trivia / GameOver / Menu / Pause / RoundHub Presenters"] --> IAS
    end

    subgraph INFRA["IncrementalExplosions.Infrastructure"]
        APS["PlayerPrefsAudioPreferencesStorage"]
    end

    subgraph VIEWS["IncrementalExplosions.Views (UnityEngine + UI)"]
        UGV["UnityGameView<br/>(+ Camera Micro-Shake)"] --> WPC["WorldPopupController"]
        WPC --> WPM["WorldPopupMath"]
        WPM -.-> TR
        UAS["UnityAudioService<br/>(Dual BGM Crossfade + Ducking + SFX Pool + WebGL Unlock)"] --> WAL["WonkaAudioLibrary<br/>(Inspector + Resources fallback)"]
        UAS -.-> ASM
        UAS -.-> TR
        UAS -.-> APS
        UI["UnityMenuView + UnityPauseView<br/>(Sliders Música & SFX)"]
        GB["GameBootstrapper"] --> UAS
        GB --> UGV
    end

    GP -->|"ShowDamagePopup(pos, dmg, isCrit)<br/>ShowCoinCollectedEffect(pos, val)"| UGV
```

### 2.1 Contratos en `Model` y `Presenters` (`IncrementalExplosions.Core`)

> **Regla crítica para el Swarm:** Todos los workers deben compilar contra estas firmas exactas. No renombrar ni alterar parámetros.

1. **`Assets/Scripts/Model/Collisions/ICombatEventSink.cs`:**
   ```csharp
   void NotifyEnemyDamaged(GridPos position, int damage, bool isCritical);
   ```
2. **`Assets/Scripts/Model/Collisions/ExplosionCollision.cs`** (línea 29):
   ```csharp
   eventSink?.NotifyEnemyDamaged(currentCell.Coordinates, explosion.Damage, explosion.IsCritical);
   ```
3. **`Assets/Scripts/Model/GameManager.cs`:**
   ```csharp
   public event Action<GridPos, int, bool> OnEnemyDamaged;
   public void NotifyEnemyDamaged(GridPos position, int damage, bool isCritical)
   {
       if (damage > 0)
       {
           OnEnemyDamaged?.Invoke(position, damage, isCritical);
       }
   }
   ```
   *(Mantener intacto `OnExplosionTriggeredWithCrit`, `OnEnemyKilledEvent`, `OnImmolatorDetonated`, `OnCoinCollectedEvent`, `OnCoinDestroyedEvent`.)*
4. **`Assets/Scripts/Presenters/IGameView.cs`:**
   ```csharp
   void ShowDamagePopup(GridPos position, int damage, bool isCritical);
   ```
   *(`ShowCoinCollectedEffect(GridPos position, int value)` ya coincide).*
5. **`Assets/Scripts/Presenters/IMenuView.cs` y `IPauseView.cs`** (agregar exactamente):
   ```csharp
   void SetAudioVolumes(float musicVolume, float sfxVolume);
   event Action<float> OnMusicVolumeChanged;
   event Action<float> OnSfxVolumeChanged;
   ```
6. **`Assets/Scripts/Services/Audio/CoinTierResolver.cs`** (namespace `IncrementalExplosions.Services`):
   ```csharp
   public enum CoinValueTier { Bronze, Silver, Gold, GoldenTicket }

   public static class CoinTierResolver
   {
       public static CoinValueTier Resolve(int value)
       {
           if (value >= (int)CoinType.GoldenTicket) return CoinValueTier.GoldenTicket;
           if (value >= (int)CoinType.Gold) return CoinValueTier.Gold;
           if (value >= (int)CoinType.Silver) return CoinValueTier.Silver;
           return CoinValueTier.Bronze;
       }
   }
   ```
7. **`Assets/Scripts/Services/Audio/MusicContext.cs`** (namespace `IncrementalExplosions.Services`):
   ```csharp
   public enum MusicContext { None, Menu, Gameplay, GameOver }
   ```
8. **`Assets/Scripts/Services/Audio/IAudioService.cs`** (namespace `IncrementalExplosions.Services`):
   ```csharp
   public interface IAudioService
   {
       float MusicVolume { get; }
       float SfxVolume { get; }

       void SetMusicVolume(float volume);
       void SetSfxVolume(float volume);
       void SetMusicContext(MusicContext context);
       void SetMusicDucked(bool ducked);
       void UnlockAudio();

       void PlayExplosion(bool isCritical);
       void PlayCriticalHitImpact(int simultaneousHitCount);
       void PlayEnemyKilled(EnemyType enemyType);
       void PlayImmolatorDetonation();
       void PlayCoinCollected(int value);
       void PlayCoinDestroyed();
       void PlayStorePurchase();
       void PlayTaxPaid();
       void PlayTriviaResult(bool isCorrect);
       void PlayGameOver(bool isVictory);
       void PlayUiClick();
   }
   ```
   - Acompañado por `Assets/Scripts/Services/Audio/IAudioPreferencesStorage.cs`:
     ```csharp
     public interface IAudioPreferencesStorage
     {
         float LoadMusicVolume(float defaultVolume = 0.65f);
         float LoadSfxVolume(float defaultVolume = 0.85f);
         void SaveMusicVolume(float volume);
         void SaveSfxVolume(float volume);
     }
     ```
   - Y `Assets/Scripts/Services/Audio/NullAudioService.cs` (singleton no-op con `MusicVolume`/`SfxVolume` en memoria, usado como fallback cuando `audioService == null` en tests).
9. **`Assets/Scripts/Services/Audio/AudioSelectionMath.cs`** (100% C# puro, testeable en EditMode):
   - `ShuffleBagSelector`: recibe `int count` y `System.Random`; `NextIndex()` entrega permutaciones completas sin repetir el último elemento al reiniciar el ciclo (`count >= 2`).
   - `CoinComboTracker`: `float AdvanceComboPitch(float currentTimeSeconds, float windowSeconds = 0.90f, float step = 0.04f, float maxBonus = 0.28f)` → retorna multiplicador de pitch `[1.0f, 1.28f]`.
   - `CritAudioBurstCalculator`:
     - `float ComputeCritPitch(int simultaneousHitCount)` → `1.0f + Min(0.24f, 0.055f * Max(0, simultaneousHitCount - 1))`.
     - `float ComputeCritVolumeScale(int simultaneousHitCount)` → `Min(1.20f, 0.95f + 0.06f * Max(0, simultaneousHitCount - 1))`.
     - `int ComputeStaggeredChimeCount(int simultaneousHitCount)` → `Clamp(simultaneousHitCount, 1, 3)` (máx. 3 micro-chimes escalonados cada `0.035s` para sensación explosiva multi-hit sin saturar el bus).
10. **Presenters — inyección opcional `IAudioService audioService = null` (cero rotura en constructores existentes):**
    - `GamePresenter`:
      - Suscribir adicionalmente `_gameManager.OnEnemyKilledEvent` y `_gameManager.OnCoinDestroyedEvent` (y desuscribir en `Dispose`).
      - **Sincronía estricta de explosión + críticos en un mismo disparo:** `GameManager.TriggerCrossExplosion()` ejecuta primero todas las colisiones de la cruz (`OnEnemyDamaged` se dispara 0..N veces durante `explosionSystem.TriggerCrossExplosion`) y **luego** dispara `OnExplosionTriggeredWithCrit(affectedCells, isCritical)`.
        - Por lo tanto, en `GamePresenter`:
          - Llevar un contador `_pendingCritHitsInBlast` que se incrementa en `HandleEnemyDamaged(..., isCritical: true)` (llamando inmediatamente `_view.ShowDamagePopup(position, damage, isCritical)`).
          - En `HandleExplosionTriggered(cells, isCritical)`:
            1. Llamar `_view.ShowExplosionEffect(cells, isCritical)`.
            2. Llamar `_audio.PlayExplosion(isCritical)`.
            3. Si `_pendingCritHitsInBlast > 0`: llamar `_audio.PlayCriticalHitImpact(_pendingCritHitsInBlast)` y resetear `_pendingCritHitsInBlast = 0`.
          - **Resultado exacto y determinista:**
            - Explosión crítica sin enemigos → `_pendingCritHitsInBlast == 0` → `PlayCriticalHitImpact` **no se llama nunca**.
            - Explosión crítica golpeando 2 enemigos → 2 llamadas a `ShowDamagePopup(..., true)` + 1 llamada a `PlayCriticalHitImpact(2)` sincronizada al instante exacto del impacto!
            - Explosión crítica golpeando 5 enemigos → 5 llamadas a `ShowDamagePopup(..., true)` + 1 llamada a `PlayCriticalHitImpact(5)` con escalado multi-hit anti-clipping!
          - *Edge case cubierto:* si alguien invoca `NotifyEnemyDamaged(..., isCritical: true)` directamente fuera de `TriggerCrossExplosion` (por ej. un test unitario aislado de `ExplosionCollision`), `GamePresenter` también puede disparar `PlayCriticalHitImpact` si `OnEnemyDamaged` ocurre fuera de explosión o documentar el orden exacto `TriggerCrossExplosion` → `OnEnemyDamaged*` → `OnExplosionTriggeredWithCrit`. *(Implementación más robusta: en `HandleEnemyDamaged`, si `isCritical`, llamar `_audio.PlayCriticalHitImpact(++_critHitsInCurrentFrame)` solo si el servicio maneja la ventana de ráfaga `0.06s`, O usar el contador de `TriggerCrossExplosion` con reset en `HandleExplosionTriggered` + fallback. Elegir el contador en `GamePresenter` reseteado en `HandleExplosionTriggered` es 100% determinista en tests EditMode sin depender de `Time.time`! Ver detalle en Brief de `core-contracts`.)*
      - `HandleEnemyKilled(Enemy enemy, bool dropCoins)` → `_audio.PlayEnemyKilled(enemy.Type)`.
      - `HandleImmolatorDetonated` → `_audio.PlayImmolatorDetonation()`.
      - `HandleCoinCollected(Coin coin)` → `_view.ShowCoinCollectedEffect(coin.Position, coin.Value)` + `_audio.PlayCoinCollected(coin.Value)`.
      - `HandleCoinDestroyed(Coin coin)` → `_audio.PlayCoinDestroyed()`.
    - `StorePresenter`: al comprar exitosamente → `_audio.PlayStorePurchase()`; al pedir siguiente ronda → `_audio.PlayUiClick()`.
    - `TaxPresenter`: en `HandleConfirmTaxClicked`, si `paid == true` → `_audio.PlayTaxPaid()`. *(Si `paid == false`, `GameOverPresenter` dispara el jingle de bancarrota sin superponerse).*
    - `TriviaPresenter`: en `HandleAnswerSelected` → `_audio.PlayTriviaResult(isCorrect)`; en Participate/Abstain/Continue → `_audio.PlayUiClick()`.
    - `GameOverPresenter`: en `ShowOutcome(isVictory, ...)` → `_audio.SetMusicContext(MusicContext.GameOver)` + `_audio.PlayGameOver(isVictory)`; en Restart/MainMenu → `_audio.PlayUiClick()`.
    - `MenuPresenter`: en `Show()` → `_view.SetAudioVolumes(_audio.MusicVolume, _audio.SfxVolume)`, `_audio.SetMusicDucked(false)`, `_audio.SetMusicContext(MusicContext.Menu)`; suscribir `OnMusicVolumeChanged` / `OnSfxVolumeChanged` → `_audio.SetMusicVolume/SetSfxVolume`; en NewGame/Continue/Language → `_audio.UnlockAudio()` + `_audio.PlayUiClick()`.
    - `PausePresenter`: en `Pause()` → `_view.SetAudioVolumes(_audio.MusicVolume, _audio.SfxVolume)`, `_audio.SetMusicDucked(true)`, `_audio.PlayUiClick()`; en `Resume()` → `_audio.SetMusicDucked(false)`, `_audio.PlayUiClick()`; en `Restart`/`MainMenu` → `_audio.SetMusicDucked(false)`, `_audio.PlayUiClick()`; suscribir `OnMusicVolumeChanged` / `OnSfxVolumeChanged`.
    - `RoundHubPresenter`: en `HandleRoundStarted` → `_audio.SetMusicDucked(false)` + `_audio.SetMusicContext(MusicContext.Gameplay)`; en `HandleRoundEnded` → `_audio.SetMusicDucked(true)`.

11. **Localización (`Assets/Resources/Data/i18n_fallback.json`):**
    - Actualizar `"hud.crit"` → `"es": "¡CRÍTICO!"`, `"en": "CRIT!"`.
    - Agregar:
      - `"audio.music_volume"` → `"es": "MÚSICA"`, `"en": "MUSIC"`
      - `"audio.sfx_volume"` → `"es": "EFECTOS"`, `"en": "SFX"`

### 2.2 Popups y Juice Visual (`IncrementalExplosions.Views`)

1. **`Assets/Scripts/Views/WorldPopupMath.cs`** (`public static class` + `public` tipos):
   - Reutiliza `CoinValueTier` y `CoinTierResolver.Resolve(int value)` desde `IncrementalExplosions.Services` (cero duplicación).
   - `public enum WorldPopupKind { NormalDamage, CriticalDamage, CoinPickup }`
   - `public readonly struct PopupLaunchSpec` (`DirectionSign`, `TiltMagnitudeDeg`, `UnityZRotationDeg = -DirectionSign * TiltMagnitudeDeg`, `InitialOffsetX`, `InitialOffsetY`, `HorizontalArc`, `PeakLift`, `GravityDrop`, `Duration`).
   - `ResolveLaunchSign(int gridX, int boardWidth, int burstIndex, int previousSign, float unitRandom)`:
     - `gridX <= 1` → `+1`; `gridX >= boardWidth - 2` → `-1`; `burstIndex > 0 && previousSign != 0` → `-previousSign`; sino `unitRandom < 0.5f ? -1 : 1`.
   - `ComputeCriticalLaunch(...)`: ángulo `[28°, 43°]` (base `[30°, 40°]` ± jitter), `InitialOffsetX = dirSign * (0.20f + 0.08f * (burstIndex % 3))`, `InitialOffsetY = 0.55f + 0.22f * (burstIndex / 2)`, `HorizontalArc = 0.85f + jitterRandom * 0.25f`, `PeakLift = 1.25f`, `GravityDrop = 0.45f`, `Duration = 1.25f`.
   - `ComputeCoinLaunch(...)`: escala ángulo/arco/duración según `CoinValueTier`:
     - `Bronze`: `[18°, 28°]`, `HorizontalArc = 0.45f`, `PeakLift = 0.85f`, `Duration = 0.90s`.
     - `Silver`: `[24°, 34°]`, `HorizontalArc = 0.58f`, `PeakLift = 0.98f`, `Duration = 1.00s`.
     - `Gold`: `[28°, 40°]`, `HorizontalArc = 0.72f`, `PeakLift = 1.12f`, `Duration = 1.15s`.
     - `GoldenTicket`: `[30°, 42°]`, `HorizontalArc = 0.88f`, `PeakLift = 1.30f`, `Duration = 1.35s`.
   - `EvaluateArcOffset(PopupLaunchSpec spec, float t)`, `EvaluateCritScale(float elapsed, float duration)`, `ComputeCritShakeIntensity(int simultaneousCritCount)`, `ComputeCritShakeDuration(int simultaneousCritCount)`, `ClampToRect(Vector2 localPos, Rect containerRect, float paddingX, float paddingY)`.
2. **`Assets/Scripts/Views/WorldPopupController.cs`** (`internal sealed class`):
   - Pool unificado de `PopupEntry` (GameObject con `HeaderLabel` + `MainLabel`, doble `Outline` + `Shadow`, cero GC tras calentamiento).
   - `HeaderLabel` activo solo en `CriticalDamage` (`"¡CRÍTICO!"` / `"CRIT!"`, `fontSize = 22`, `(0, +24)`).
   - `MainLabel`:
     - `NormalDamage`: `fontSize = 20`, rojo `(0.96, 0.14, 0.14)`, contorno blanco fino, recto `0°`.
     - `CriticalDamage`: `fontSize = 42`, flash blanco → dorado `(1.0, 0.94, 0.22)` ↔ naranja fuego `(1.0, 0.50, 0.08)`, doble contorno oscuro Wonka `(0.12, 0.02, 0.09)` a `±2.5px`, micro-wobble inicial `±6°`, `SetAsLastSibling()`.
     - `CoinPickup`: texto `$"+{WonkaUiFactory.CurrencySymbol}{value}"`, paleta/tamaño/contorno por `CoinValueTier` (`22 / 26 / 32 / 38`), `SetAsLastSibling()` en `Gold`/`GoldenTicket`.
   - Ventanas de ráfaga independientes (`0.08s`) para críticos y monedas con alternancia de signo + clamping a `_worldPopupsRoot.rect` (`paddingX = 110f`, `paddingY = 56f`).
3. **`Assets/Scripts/Views/UnityGameView.cs`:**
   - Elimina `_feedbackText`, `_critFeedbackText`, `_feedbackTimer`, `_critFeedbackTimer`, `UpdateFadingBanner`, y el pool anterior de `DamagePopupEntry`.
   - Instancia `_worldPopupController` en `CreateHudCanvas()`, lo actualiza en `Update()`, limpia en `Hide()`.
   - `ShowExplosionEffect(cells, isCritical)`: mantiene solo `_explosionFlashTimer = GameBalanceConfig.ExplosionDuration;`.
   - `ShowDamagePopup(pos, damage, isCritical)`: spawnea popup y dispara `TriggerCritCameraShake()` **solo si `isCritical == true`**.
   - `ShowCoinCollectedEffect(pos, value)`: spawnea popup en `pos` con `value`.
   - Micro screen-shake amortiguado alrededor de `_cameraBasePosition`, restaurado limpiamente al expirar, en `Hide()` y en `ConfigureCamera()`.

### 2.3 Sistema de Audio Runtime y UI Sliders (`Infrastructure` + `Views`)

1. **`Assets/Scripts/Infrastructure/Audio/PlayerPrefsAudioPreferencesStorage.cs`:**
   - Implementa `IAudioPreferencesStorage` sobre `PlayerPrefs` (`IE_WONKA_MUSIC_VOL_V1`, `IE_WONKA_SFX_VOL_V1`), con fallback seguro en memoria cuando corre en Mono headless (idéntico al patrón probado de `LocalStorage.cs`). Clamping estricto `[0f, 1f]`.
2. **`Assets/Scripts/Views/WonkaAudioLibrary.cs`** (`ScriptableObject`, `CreateAssetMenu`):
   - Campos `[SerializeField] AudioClip[]` opcionales para sobrescribir cualquier categoría desde el Inspector de Unity:
     - `menuMusic` (`AudioClip`), `gameplayMusicTracks` (`AudioClip[]`)
     - `explosionClips`, `critImpactClips`
     - Array/struct por `EnemyType` (`EnemyDeathAudioSet`: `EnemyType Type; AudioClip[] Clips;`) + `immolatorDetonationClips`
     - `coinBronzeClips`, `coinSilverClips`, `coinGoldClips`, `coinGoldenTicketClips`, `coinDestroyedClips`
     - `storePurchaseClips`, `taxPaidClip`, `triviaCorrectClip`, `triviaWrongClip`, `bankruptcyClip`, `victoryClip`, `uiClickClips`.
   - Si un campo está vacío o no se asignó el `ScriptableObject`, `UnityAudioService` carga automáticamente los clips por convención desde `Resources.LoadAll<AudioClip>("Audio/...")`, permitiendo **ejecución zero-config** y **drag-and-drop override** en Inspector.
3. **`Assets/Scripts/Views/UnityAudioService.cs`** (`MonoBehaviour, IAudioService`):
   - **Música (Dual `AudioSource` `_bgmA` / `_bgmB`):**
     - `loop = false` en pistas de gameplay para detectar el final (`time >= clip.length - CrossfadeDuration` o `!isPlaying`) y disparar automáticamente la siguiente pista del `ShuffleBagSelector` con **crossfade suave de `2.5s`**.
     - `Menu`: reproduce `bgm_menu_*` en loop suave (con crossfade de `1.8s` al volver desde gameplay).
     - `GameOver`: fade-out de `0.6s` hasta silencio.
     - Ducking: interpola `_duckFactor` entre `1.0f` y `0.35f` en `0.35s` (`Mathf.MoveTowards`) al entrar/salir de Trivia, Tienda, Impuestos o Pausa.
   - **SFX Pool (10 `AudioSource` 2D, `spatialBlend = 0f`, `playOnAwake = false`):**
     - Anti-repeat con `ShuffleBagSelector` por cada grupo con múltiples variantes.
     - **Polyphony limiter:**
       - `PlayEnemyKilled`: máx. 3 voces dentro de `0.06s`; si llegan 2–3 en el mismo frame, las escalona `+0.025s` con `PlayDelayed` para que suenen nítidas en vez de saturar.
       - `PlayCriticalHitImpact(int simultaneousHitCount)`: dispara capa principal con pitch/volumen de `CritAudioBurstCalculator` + hasta 2 micro-chimes extra escalonados `0.035s` si `simultaneousHitCount >= 2` (efecto cascada dopamínica en multi-hit 2–5 enemigos!).
       - `PlayCoinCollected(int value)`: resuelve `CoinValueTier`, elige variante sin repetir y aplica `CoinComboTracker.AdvanceComboPitch(Time.unscaledTime)` (sin alterar el timbre del `GoldenTicket` más allá de `±3%` para mantener su musicalidad).
   - **WebGL Autoplay Unlock:**
     - Si el navegador bloquea la reproducción antes del primer gesto, guarda `_pendingMusicContext` y en `Update()` detecta `Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.touchCount > 0` (además de `UnlockAudio()` invocado desde clicks de botón) para arrancar la música limpiamente sin warnings.
4. **Sliders Wonka en Menú Principal y Pausa:**
   - **`WonkaUiFactory.cs`**: agregar `CreateVolumeSlider(string objectName, Transform parent, Font font, string labelText, float initialValue, Vector2 anchorMin, Vector2 anchorMax, out Text labelOut, out Text valueTextOut, Action<float> onValueChanged)` usando `UnityEngine.UI.Slider` estándar con barra chocolate oscuro, relleno dorado Wonka (`GoldAccentColor`), perilla crema y porcentaje dinámico (`65%`).
   - **`UnityMenuView.cs`**: ajustar anchors verticales suavemente para incorporar una franja limpia con los 2 sliders (`MÚSICA` y `EFECTOS`) debajo del selector de idioma; implementar `SetAudioVolumes` usando `Slider.SetValueWithoutNotify` (cero loops de eventos) y localizar las etiquetas en `UpdateTexts`.
   - **`UnityPauseView.cs`**: incorporar ambos sliders (`MÚSICA` y `EFECTOS`) dentro del modal de Pausa con `SetValueWithoutNotify` y localización en `UpdateTexts`.
5. **`GameBootstrapper.cs`:**
   - Inicializa `PlayerPrefsAudioPreferencesStorage` + `UnityAudioService` (`GetOrAddComponent<UnityAudioService>()`), inyecta `IAudioService` en `MenuPresenter`, `PausePresenter`, `GamePresenter`, `GameOverPresenter` y `RoundHubPresenter` (que lo propaga a `StorePresenter`, `TaxPresenter` y `TriviaPresenter`).

---

## 3. Pipeline de Assets de Audio (Sin Copyright y WebGL-Safe)

### 3.1 Generador Offline de SFX (`tools/generate_sfx.py`)
Script Python 3 puro (solo librería estándar `wave`, `math`, `struct`, `random`, `os` — **cero dependencias externas**) que genera **48 archivos `.wav` mono 22050 Hz 16-bit PCM** en `ProyectoIntegrador/Assets/Resources/Audio/SFX/`:

| Categoría | Archivos generados | Diseño sonoro (síntesis offline) |
|---|---|---|
| Explosión normal | `sfx_explosion_01..04.wav` (4) | Sub-punch descendente (130→38 Hz) + ruido filtrado caramelizado + click transitorio breve |
| Impacto Crítico | `sfx_crit_impact_01..03.wav` (3) | Sub-golpe seco + acorde cristalino de campana Wonka (tríada brillante con armónicos FM) |
| Muerte `Basic` | `sfx_enemy_basic_01..02.wav` (2) | Pop caricaturesco de burbuja dulce |
| Muerte `Evasive` | `sfx_enemy_evasive_01..02.wav` (2) | Chirrido ascendente rápido + pop elástico |
| Muerte `Greedy` | `sfx_enemy_greedy_01..02.wav` (2) | Pop grave + tintineo suelto de moneditas |
| Muerte `Tank` | `sfx_enemy_tank_01..02.wav` (2) | Impacto metálico pesado + crujido de cacao |
| Muerte `Ghost` | `sfx_enemy_ghost_01..02.wav` (2) | Desvanecimiento etéreo con vibrato suave |
| Muerte `Fast` | `sfx_enemy_fast_01..02.wav` (2) | Silbido agudo descendente tipo proyectil |
| Muerte `Mimic` | `sfx_enemy_mimic_01..02.wav` (2) | Doble clack hueco de juguete de madera |
| Muerte `Immolator` | `sfx_enemy_immolator_01..02.wav` (2) | Chisporroteo de mecha apagándose + pop caliente |
| Muerte `ToothDecay` | `sfx_enemy_toothdecay_01..02.wav` (2) | Crujido quebradizo seco tipo caramelo duro |
| Muerte `Teleporter` | `sfx_enemy_teleporter_01..02.wav` (2) | Modulación FM descendente tipo portal |
| Detonación Immolator | `sfx_immolator_detonate_01..02.wav` (2) | Estallido ígneo más grave y ancho que la cruz normal |
| Moneda Bronce | `sfx_coin_bronze_01..03.wav` (3) | Clink corto y limpio (988 Hz → 1318 Hz) |
| Moneda Plata | `sfx_coin_silver_01..03.wav` (3) | Doble campana brillante (1175 Hz → 1568 Hz) |
| Moneda Oro (`+₩50`) | `sfx_coin_gold_01..03.wav` (3) | Arpegio rápido de 3 notas doradas + brillo armónico |
| Billete Dorado (`+₩100`) | `sfx_coin_ticket_01..02.wav` (2) | Glissando mágico de celesta/arpa de 6 notas ascendentes |
| Moneda destruida/robada | `sfx_coin_destroyed_01..02.wav` (2) | Crujido metálico apagado descendente |
| Compra en Tienda | `sfx_store_buy_01..02.wav` (2) | Timbre de caja registradora + acorde confirmatorio |
| Impuesto pagado | `sfx_tax_paid.wav` (1) | Sello mecánico firme + tríada mayor de alivio |
| Trivia correcta | `sfx_trivia_correct.wav` (1) | Fanfarria corta ascendente de glockenspiel (4 notas) |
| Trivia incorrecta | `sfx_trivia_wrong.wav` (1) | Buzzer juguetón de fagot descendente (2 notas) |
| Bancarrota (Game Over) | `sfx_gameover_bankrupt.wav` (1) | Trombón/tuba caricaturesca descendente (4 notas tristes) |
| Victoria (Ronda 50) | `sfx_gameover_victory.wav` (1) | Gran fanfarria dorada triunfal de 7 notas |
| UI Click | `sfx_ui_click_01..02.wav` (2) | Click cálido corto de madera/caramelo (25 ms) |

### 3.2 Pipeline de Música (`tools/generate_bgm.sh` + `docs/AUDIO_CREDITS.md`)
Script shell que invoca **`gemini-api music`** (`lyria-3.5`) para generar 5 pistas instrumentales originales en `ProyectoIntegrador/Assets/Resources/Audio/Music/` (sin mencionar la película ni compositores con copyright), con normalización opcional vía `ffmpeg` (fade-in/out de 1.5s, 24–32 kHz para presupuesto WebGL):

1. `bgm_menu_clockwork_lullaby` — *"Instrumental whimsical dark-magical waltz in 3/4 time at 96 BPM, featuring celesta, delicate music box, soft pizzicato strings, warm bassoon bassline, playful mysterious candy-workshop atmosphere, gentle looping dynamics, no vocals."*
2. `bgm_gameplay_01_cocoa_march` — *"Instrumental quirky theatrical factory march in 4/4 time at 118 BPM, staccato bassoon, bouncing pizzicato strings, glockenspiel melody, light clockwork woodblock percussion, eccentric whimsical energy, clean mix suitable as non-fatiguing background game music, no vocals."*
3. `bgm_gameplay_02_mischief_waltz` — *"Instrumental mischievous gothic-whimsical waltz in 3/4 time at 130 BPM, harpsichord arpeggios, playful clarinet and flute interplay, tubular bells accents, pizzicato cello, lively eccentric workshop charm, no vocals."*
4. `bgm_gameplay_03_sugar_clockwork` — *"Instrumental lighthearted mechanical scherzo in 4/4 time at 124 BPM, xylophone, celesta, ticking percussion, bouncing oboe and strings, bright eccentric invention-room vibe, steady pleasant groove without harsh highs, no vocals."*
5. `bgm_gameplay_04_golden_conveyor` — *"Instrumental upbeat theatrical carnival-workshop romp in 4/4 time at 134 BPM, playful muted brass stabs, sparkling glockenspiel, nimble strings, melodic bassoon, joyful mischievous finale feel, no vocals."*

- **Fallback CC-BY 4.0 documentado en `docs/AUDIO_CREDITS.md`:** si no hay `GEMINI_API_KEY` configurada al correr el swarm o el usuario prefiere composición humana CC-BY, se listan los 5 tracks de Kevin MacLeod (Incompetech) con sus nombres exactos y texto de atribución obligatorio, y la ruta exacta (`Assets/Resources/Audio/Music/`) donde soltarlos para que `UnityAudioService` los detecte automáticamente.

---

## 4. Plan de Ejecución para Orchestrator Neon + `/swarm`

> **Garantía de 0 conflictos:** Ningún archivo es editado por más de un worker en la misma oleada.

### Matriz de Oleadas y Propiedad Exclusiva de Archivos

| Oleada | Worker | Dependencias | Archivos bajo propiedad exclusiva |
|---|---|---|---|
| **Wave 1** *(paralelo)* | `core-contracts` | Ninguna | `ICombatEventSink.cs`, `ExplosionCollision.cs`, `GameManager.cs`, `Services/Audio/*` (5 nuevos), `IGameView.cs`, `IMenuView.cs`, `IPauseView.cs`, los 8 `Presenters/*.cs`, `i18n_fallback.json`, firmas mock en los 8 `Tests/EditMode/*Tests.cs` existentes |
| **Wave 1** *(paralelo)* | `popup-system` | Ninguna | **Nuevos:** `Views/WorldPopupMath.cs`, `Views/WorldPopupController.cs` |
| **Wave 1** *(paralelo)* | `audio-assets` | Ninguna | **Nuevos:** `tools/generate_sfx.py` (+ genera `Assets/Resources/Audio/SFX/*.wav`), `tools/generate_bgm.sh` (+ genera `Assets/Resources/Audio/Music/*` si hay auth de `gemini-api`), `docs/AUDIO_CREDITS.md` |
| **Wave 2** *(paralelo)* | `audio-runtime` | Wave 1 | **Nuevos:** `Infrastructure/Audio/PlayerPrefsAudioPreferencesStorage.cs`, `Views/WonkaAudioLibrary.cs`, `Views/UnityAudioService.cs` |
| **Wave 2** *(paralelo)* | `ui-views` | Wave 1 | `Views/WonkaUiFactory.cs`, `Views/UnityGameView.cs`, `Views/UnityMenuView.cs`, `Views/UnityPauseView.cs` |
| **Wave 2** *(paralelo)* | `core-popup-tests` | Wave 1 | `Tests/EditMode/IncrementalExplosions.Tests.asmdef` (+ `"IncrementalExplosions.Views"`), **Nuevo:** `Tests/EditMode/WorldPopupAndAudioTests.cs` |
| **Wave 3** *(secuencial)* | `bootstrapper-wiring` | Wave 2 | `Views/GameBootstrapper.cs` + agregar test headless de `PlayerPrefsAudioPreferencesStorage` en `WorldPopupAndAudioTests.cs` |
| **Wave 4** *(read-only)* | `verifier` | Wave 3 | Auditoría de contratos, pureza Core, tests EditMode, validación de `.wav`/presupuesto WebGL y checklist QA |

---

### Briefs listos para despachar a cada Worker

#### Wave 1 — Worker 1: `core-contracts`
- **Objetivo:** Implementar todos los contratos puros C# (críticos por enemigo + `IAudioService` + `CoinTierResolver` + `AudioSelectionMath` + wiring en los 8 presenters + i18n + actualización de firmas en los 8 tests existentes).
- **Archivos:**
  - Editar: `Model/Collisions/ICombatEventSink.cs`, `Model/Collisions/ExplosionCollision.cs`, `Model/GameManager.cs`
  - Crear: `Services/Audio/CoinTierResolver.cs`, `Services/Audio/MusicContext.cs`, `Services/Audio/IAudioPreferencesStorage.cs`, `Services/Audio/IAudioService.cs`, `Services/Audio/NullAudioService.cs`, `Services/Audio/AudioSelectionMath.cs`
  - Editar: `Presenters/IGameView.cs`, `IMenuView.cs`, `IPauseView.cs`, `GamePresenter.cs`, `MenuPresenter.cs`, `PausePresenter.cs`, `StorePresenter.cs`, `TaxPresenter.cs`, `TriviaPresenter.cs`, `GameOverPresenter.cs`, `RoundHubPresenter.cs`
  - Editar: `Resources/Data/i18n_fallback.json` (`"hud.crit"`, `"audio.music_volume"`, `"audio.sfx_volume"`)
  - Editar firmas mock en los 8 tests existentes (`CollisionSystemTests.cs`, `CorePurityTests.cs`, `Stage2CoreTests.cs`..`Stage7PersistenceTests.cs`).
- **Reglas clave:**
  - Cero `using UnityEngine` en `Model/`, `Presenters/` y `Services/`.
  - Todos los parámetros `IAudioService audioService = null` deben ser opcionales con fallback a `NullAudioService.Instance`.
  - En `GamePresenter`: contar `_pendingCritHitsInBlast` al recibir `OnEnemyDamaged(..., isCritical: true)`; en `HandleExplosionTriggered(cells, isCritical)`, invocar `_audio.PlayExplosion(isCritical)` y, si `_pendingCritHitsInBlast > 0`, invocar `_audio.PlayCriticalHitImpact(_pendingCritHitsInBlast)` y resetear el contador. (Si `OnEnemyDamaged` no golpeó a nadie, `PlayCriticalHitImpact` NO se invoca).
- **Done:** Todo el Core + Presenters + mocks existentes respetan las firmas exactas de §2.1.

#### Wave 1 — Worker 2: `popup-system`
- **Objetivo:** Crear `Views/WorldPopupMath.cs` y `Views/WorldPopupController.cs` según §2.2.
- **Reglas clave:**
  - Importar `IncrementalExplosions.Services` y usar `CoinValueTier` + `CoinTierResolver.Resolve(value)` (no duplicar enum/umbrales).
  - Respetar explícitamente la convención de signo Z en Unity (`UnityZRotationDeg = -DirectionSign * TiltMagnitudeDeg`).
  - Popup crítico de 2 líneas (`HeaderLabel` + `MainLabel`), daño normal recto `0°`, monedas `+₩{value}` en 4 tiers, alternancia en ráfaga `0.08s`, sesgo en bordes, clamping al rect del canvas, WebGL-safe.
  - NO tocar `UnityGameView.cs`.
- **Done:** Ambos archivos listos y sin dependencias fuera de `IncrementalExplosions.Core` + `UnityEngine.UI`.

#### Wave 1 — Worker 3: `audio-assets`
- **Objetivo:** Crear y ejecutar el generador offline de SFX, crear el script de generación BGM con Lyria 3.5 (y ejecutarlo si `gemini-api whoami` está autenticado), y documentar créditos/alternativa CC-BY.
- **Archivos:**
  - Crear `tools/generate_sfx.py` (Python 3 stdlib puro) y ejecutarlo para generar los 48 `.wav` mono 22050 Hz en `ProyectoIntegrador/Assets/Resources/Audio/SFX/`. Validar que cada `.wav` sea legible, sin NaN/clipping (`peak <= 0.92`) y tamaño total `< 2.5 MB`.
  - Crear `tools/generate_bgm.sh` con los 5 prompts curados de §3.2 usando `gemini-api music --out ...` (+ normalización opcional `ffmpeg` si está instalado). Verificar si `gemini-api` está instalado y autenticado; si sí, generar las 5 pistas en `ProyectoIntegrador/Assets/Resources/Audio/Music/`; si no, dejar el script ejecutable probado en `--dry-run` o sintaxis `bash -n` e informar claramente al coordinator.
  - Crear `docs/AUDIO_CREDITS.md` con atribución CC-BY 4.0 de Kevin MacLeod + guía de reemplazo drag-and-drop en `WonkaAudioLibrary` + recomendación de importación Unity WebGL (`CompressedInMemory` para BGM, `DecompressOnLoad` + `ForceToMono` para SFX).
- **Done:** Carpeta `Assets/Resources/Audio/SFX/` poblada con los 48 `.wav` verificados + `tools/generate_bgm.sh` + `docs/AUDIO_CREDITS.md`.

#### Wave 2 — Worker 4: `audio-runtime` *(tras Wave 1)*
- **Objetivo:** Implementar la persistencia de preferencias y el motor de audio WebGL-safe de Unity.
- **Archivos:**
  - Crear `ProyectoIntegrador/Assets/Scripts/Infrastructure/Audio/PlayerPrefsAudioPreferencesStorage.cs`
  - Crear `ProyectoIntegrador/Assets/Scripts/Views/WonkaAudioLibrary.cs`
  - Crear `ProyectoIntegrador/Assets/Scripts/Views/UnityAudioService.cs`
- **Reglas clave:**
  - Dual BGM `AudioSource` con crossfade de `2.5s`, `ShuffleBagSelector` sin repeticiones para gameplay, ducking suave a `0.35f` en modales/pausa, fade-out `0.6s` en GameOver.
  - Pool de 10 `AudioSource` para SFX, `CoinComboTracker`, `CritAudioBurstCalculator` (con micro-chimes escalonados `0.035s` hasta 3 en multi-hit), polyphony cap de `PlayEnemyKilled` (máx. 3 voces en `0.06s` escalonadas `0.025s`).
  - Auto-carga por prefijo desde `Resources.LoadAll<AudioClip>("Audio/SFX")` y `Resources.LoadAll<AudioClip>("Audio/Music")` cuando `WonkaAudioLibrary` no tiene override asignado; degradación silenciosa y segura si falta algún clip (nunca `NullReferenceException`).
  - WebGL autoplay unlock en `UnlockAudio()` y en el primer gesto en `Update()`.
- **Done:** Implementación completa de `IAudioService` y `IAudioPreferencesStorage`, cero `AudioClip.Create`.

#### Wave 2 — Worker 5: `ui-views` *(tras Wave 1)*
- **Objetivo:** Integrar `WorldPopupController` + micro screen-shake en `UnityGameView.cs`, eliminar banners fijos viejos, y agregar sliders de Música/SFX a `WonkaUiFactory`, `UnityMenuView` y `UnityPauseView`.
- **Archivos:**
  - Editar `ProyectoIntegrador/Assets/Scripts/Views/WonkaUiFactory.cs`
  - Editar `ProyectoIntegrador/Assets/Scripts/Views/UnityGameView.cs`
  - Editar `ProyectoIntegrador/Assets/Scripts/Views/UnityMenuView.cs`
  - Editar `ProyectoIntegrador/Assets/Scripts/Views/UnityPauseView.cs`
- **Reglas clave:**
  - En `UnityGameView`: eliminar completamente `_feedbackText`, `_critFeedbackText`, timers viejos, `UpdateFadingBanner`, y el pool viejo de `DamagePopupEntry`. Shake **solo** en `ShowDamagePopup(..., isCritical: true)`, nunca en `ShowExplosionEffect`. Restaurar `_cameraBasePosition` en `Hide()` y `ConfigureCamera()`.
  - En `UnityMenuView` y `UnityPauseView`: sliders Wonka limpios con `SetValueWithoutNotify`, etiquetas localizadas (`audio.music_volume`, `audio.sfx_volume`), sin solapar botones ni el overlay desplegable de idiomas (`BuildLanguageDropdownOverlay` debe seguir quedando último en jerarquía para renderizar encima!).
- **Done:** Las 3 vistas implementan `IGameView`, `IMenuView` y `IPauseView` actualizadas sin errores.

#### Wave 2 — Worker 6: `core-popup-tests` *(tras Wave 1)*
- **Objetivo:** Crear la suite EditMode exhaustiva para popups, críticos, monedas, localización y audio.
- **Archivos:**
  - Editar `ProyectoIntegrador/Assets/Tests/EditMode/IncrementalExplosions.Tests.asmdef` (agregar `"IncrementalExplosions.Views"` a `"references"`).
  - Crear `ProyectoIntegrador/Assets/Tests/EditMode/WorldPopupAndAudioTests.cs`.
- **Casos de prueba obligatorios (mínimo 15 tests):**
  1. Crítico sobre **0 enemigos** → `0` `ShowDamagePopup` y `0` `PlayCriticalHitImpact` (sí llama `PlayExplosion(true)`).
  2. Crítico sobre **2 enemigos** → `2` `ShowDamagePopup(..., isCritical: true)` en sus `GridPos` exactos + `1` `PlayCriticalHitImpact(2)`.
  3. Crítico sobre **5 enemigos** → `5` `ShowDamagePopup(..., isCritical: true)` en sus 5 `GridPos` + `1` `PlayCriticalHitImpact(5)`.
  4. Crítico sobre `GhostEnemy` invisible → `0` `ShowDamagePopup` y `0` `PlayCriticalHitImpact`.
  5. Explosión normal sobre 3 enemigos → `3` `ShowDamagePopup(..., isCritical: false)` + `PlayExplosion(false)` + `0` `PlayCriticalHitImpact`.
  6. Recolección de `Bronze` (5), `Silver` (15), `Gold` (50), `GoldenTicket` (100) y moneda apilada (`65`) → `ShowCoinCollectedEffect` con `GridPos` exacto + `PlayCoinCollected(value)` + `CoinTierResolver.Resolve`.
  7. Muerte de cada uno de los **10 `EnemyType`** → `PlayEnemyKilled(enemy.Type)` con el tipo exacto; detonación de `Immolator` → `PlayImmolatorDetonation`; moneda destruida/robada → `PlayCoinDestroyed`.
  8. Economía y modales: compra exitosa en `StorePresenter` → `PlayStorePurchase` (compra sin fondos → 0 llamadas); `TaxPresenter` pago exitoso → `PlayTaxPaid`; `TriviaPresenter` acierto → `PlayTriviaResult(true)`, fallo → `PlayTriviaResult(false)`.
  9. `GameOverPresenter` bancarrota → `SetMusicContext(MusicContext.GameOver)` + `PlayGameOver(false)`; victoria R50 → `PlayGameOver(true)`.
  10. `RoundHubPresenter` y `PausePresenter`: ducking `true` al entrar a Trivia/Store/Tax o Pausa, `false` al reanudar o iniciar ronda; sincronización de sliders de volumen entre `MenuPresenter` y `PausePresenter`.
  11. Localización: `"hud.crit"` → `"¡CRÍTICO!"` (ES) / `"CRIT!"` (EN), más `"audio.music_volume"` y `"audio.sfx_volume"`.
  12. `WorldPopupMath`: rango de ángulos `[28°, 43°]`, convención Z (`UnityZRotationDeg == -DirectionSign * TiltMagnitudeDeg`), alternancia de signo en ráfaga, sesgo de bordes (`x=0` → `+1`, `x=19` → `-1`), clamping a rectángulo y tope de screen-shake (`<= 0.32f`, `<= 0.20f`).
  13. `AudioSelectionMath`: `ShuffleBagSelector` sin repeticiones consecutivas (1000 iteraciones con `count >= 2`), `CoinComboTracker` escalada y reset tras `> 0.90s`, `CritAudioBurstCalculator` topes multi-hit.

#### Wave 3 — Worker 7: `bootstrapper-wiring` *(tras Wave 2)*
- **Objetivo:** Conectar el audio en `GameBootstrapper.cs` y agregar test unitario de `PlayerPrefsAudioPreferencesStorage`.
- **Archivos:**
  - Editar `ProyectoIntegrador/Assets/Scripts/Views/GameBootstrapper.cs`
  - Editar `ProyectoIntegrador/Assets/Tests/EditMode/WorldPopupAndAudioTests.cs` (agregar test de persistencia y clamping `[0, 1]` de `PlayerPrefsAudioPreferencesStorage` independiente de `LocalStorage.ClearSave()`).
- **Done:** Todo el grafo de dependencias queda cableado en el Composition Root con `Dispose` limpio.

#### Wave 4 — Worker 8: `verifier` *(solo lectura, tras Wave 3)*
- **Objetivo:** Verificación integral antes de cerrar el swarm.
- **Acciones:**
  1. Auditar con `grep` que no existen firmas rotas, ni residuos de `_critFeedbackText`/`_feedbackText`/`UpdateFadingBanner`, ni `using UnityEngine` en `Model/`, `Presenters/` o `Services/`, ni llamadas a `AudioClip.Create`/`SetData`.
  2. Verificar integridad y peso total de `Assets/Resources/Audio/SFX/*.wav` y estado de `Assets/Resources/Audio/Music/`.
  3. Ejecutar EditMode tests vía Unity CLI si existe en el entorno; si no, realizar revisión estática exhaustiva de compilación/tipos/asmdefs y entregar reporte de lo verificado vs lo pendiente en Unity Editor.
  4. Listar los archivos `.cs` y `.wav` nuevos cuyos `.meta` generará Unity Editor al abrir el proyecto (para que el usuario los commitee luego).

---

## 5. Criterios de Aceptación y Checklist de QA en Unity Editor / WebGL

### Automatizados (EditMode)
- [ ] `CorePurityTests` en verde (cero referencias a `UnityEngine` en `IncrementalExplosions.Core`).
- [ ] Toda la suite existente (`CollisionSystemTests`, `Stage2`–`Stage7`, `RoundPresentersTests`) en verde sin regresiones.
- [ ] Todos los casos de `WorldPopupAndAudioTests` en verde.

### QA Visual y Sonoro (PlayMode Desktop + Build WebGL)
- [ ] **WebGL Autoplay:** al abrir en navegador, la música de Menú arranca limpiamente al primer click/tecla sin errores en consola del navegador.
- [ ] **Crítico al aire (0 enemigos):** cruz amarilla + sonido base de explosión; **0 popups de crítico, 0 shake, 0 sonido de impacto crítico**.
- [ ] **Crítico a 1–5 enemigos:** exactamente 1–5 popups unificados `¡CRÍTICO!` + daño gigante inclinados `±30°–40°` alternando lados sin taparse + micro screen-shake escalado + impacto crítico cristalino sin clipping.
- [ ] **Daño normal:** número rojo recto (`0°`), sin shake ni sonido crítico.
- [ ] **Monedas (`+₩5`, `+₩15`, `+₩50`, `+₩100`):** popup en la celda exacta con tier visual y sonoro creciente; al agarrar varias rápido sube el pitch en combo; Billete Dorado suena como premio mayor.
- [ ] **10 enemigos + habilidades:** cada tipo de enemigo suena distinto al morir (con variedad aleatoria); `Immolator` tiene detonación propia; moneda comida/destruida tiene feedback sonoro.
- [ ] **Modales y progresión:** música hace ducking suave (~35%) en Trivia, Tienda, Impuestos y Pausa; suenan SFX propios al comprar mejora, pagar impuesto, acertar/errar trivia, caer en bancarrota y ganar en Ronda 50.
- [ ] **Sliders y persistencia:** mover `MÚSICA` y `EFECTOS` en Menú o Pausa aplica inmediatamente, se refleja en el otro menú y sobrevive al recargar el juego o reiniciar la partida.
- [ ] **Playlist anti-fatiga:** tras terminar una canción en gameplay, entra la siguiente distinta con crossfade suave de 2.5s sin cortes bruscos.
