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
- `IGameView` / `UnityGameView`: Renderizado de la grilla, jugador, enemigos, explosiones, monedas y HUD (ronda, tiempo, saldo).
- `InputView`: Captura de teclado y controles táctiles en pantalla para WebGL móvil/desktop.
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
  - `Board`: Matriz de `Entity` sin referencias nulas gracias al patrón *Null Object* (`Air`).
  - `Entity` (abstracta): Posición (`Vector2Int`) y `CheckCollision(GameManager)`. Subclases: `Player`, `Enemy`, `Coin`, `Explosion`, `Air`.
  - `Player`: Fusiona estado y entidad en grilla (`Direction: Vector2Int`, `Balance`, `RoundEarnings`).
  - `CollisionManager` (abstracta): `ExplosionCollision`, `CoinCollision`, `EnemyCollision`. Chocar con un enemigo no mata al jugador (bloquea el paso).
- **Economía:**
  - `StoreManager`: Gestiona el nivel y costo exponencial de las 5 mejoras (`Radius`, `Time`, `Speed`, `Damage`, `Luck`).
  - `TaxManager`: Calcula el impuesto cada 5 rondas (base inicial 100 monedas, escalado progresivo) y verifica solvencia.
- **Servicios Externos con Fallback:**
  - `ITriviaService`: `GeminiTriviaService` (vía proxy ligero Cloudflare Worker / Vercel para no exponer la API Key en el cliente WebGL) + `LocalJsonTriviaService` (banco local JSON clasificado por dificultad 1–50 ante corte de red, timeout o error).
  - `ITranslationService`: `ApiTranslationService` (API pública sin clave como MyMemory) + `LocalTranslationService` (diccionario local de respaldo).
- **Persistencia (`LocalStorage`):**
  - **Punto de recuperación documentado:** Se guarda automáticamente **al inicio de cada ronda** (inmediatamente después de cerrar la tienda/impuestos de la ronda previa).
  - **Datos persistidos:** Ronda actual, dinero disponible (`Balance`), valor del próximo impuesto (`CurrentTax`) y nivel de cada una de las 5 mejoras. Al cargar, la ronda se reconstruye limpia desde su segundo inicial.

---

## 3. Progresión de Enemigos (10 Tipos — 1 nuevo cada 5 rondas)

Ningún enemigo puede superponerse con otro en la misma casilla de `Board`.

| Ronda | Clase (`Enemy`) | Temática Wonka | Vida | Velocidad | Comportamiento (`behaviour()`) |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | `Basic` | Choco-Mite | Baja | Lenta | Deambula aleatoriamente por casillas vacías adyacentes. |
| **6** | `Evasive` | Sour Dodger | Media | Media | Se aleja del `Player` al detectar su posición cercana. |
| **11** | `Greedy` | Golden Glutton | Media | Media | Busca la `Coin` más cercana en el `Board` y la consume al pisarla. |
| **16** | `Tank` | Fudge Golem | Muy Alta | Muy Lenta | Movimiento lento; suelta gran cantidad de monedas al morir. |
| **21** | `Ghost` | Cotton Phantom | Media | Media | Se vuelve invisible e inmune por intervalos regulares de segundos. |
| **26** | `Fast` | Espresso Bean | Baja | Muy Rápida | Movimiento errático básico pero a alta velocidad de casillas/seg. |
| **31** | `Mimic` | Mirror Taffy | Media |Igual al jugador| Copia la dirección (`Vector2Int`) de los inputs del jugador. |
| **36** | `Immolator` | Pop-Rock Bomb | Media | Media | Explota tras unos segundos y elimina enemigos cercanos **sin que generen monedas**. |
| **41** | `Slime` | Jelly Splitter | Media | Lenta | Al morir se divide en partes pequeñas, débiles y lentas en casillas vacías cercanas. |
| **46** | `Teleporter` | WonkaVision | Media | Media | Al recibir daño sin morir, se teletransporta a una casilla vacía aleatoria (`Air`). |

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
- [ ] **Etapa 2 — Núcleo del juego:** `Board`, `Player` (`Vector2Int`), temporizador de rondas y `Explosion` en cruz.
- [ ] **Etapa 3 — Enemigos y combate:** Los 10 subtipos de `Enemy`, hordas (`RoundEnemiesData`) y recolección de `Coin`.
- [ ] **Etapa 4 — Progresión y economía:** `StoreManager`, `TaxManager`, condiciones de victoria (ronda 50) y bancarrota.
- [ ] **Etapa 5 — Versión local completa (Hito 17/11):** Flujo completo de pantallas con `LocalJsonTriviaService` y `LocalTranslationService`.
- [ ] **Etapa 6 — Integración de APIs (Hito 20/11 - Preliminar):** `GeminiTriviaService` y `ApiTranslationService` con fallback transparente.
- [ ] **Etapa 7–9 — Persistencia, WebGL y Entrega Final (27/11):** Guardado en `LocalStorage`, controles táctiles/responsivos, build WebGL, diapositivas y video tráiler.
