using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.Presenters;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// World-space 2D grid renderer and responsive Wonka-themed HUD implementing <see cref="IGameView"/>.
    /// Supports optional Inspector-assigned sprites with procedural fallback sprites for zero-asset execution.
    /// </summary>
    public class UnityGameView : MonoBehaviour, IGameView
    {
        private const float DefaultOrthographicSize = 11.5f;
        private const float FeedbackDisplayDuration = 1.2f;
        private const float CritFeedbackDisplayDuration = 0.85f;
        private const float DetonationFlashDuration = 0.35f;

        [Header("Entity Sprites (Optional - procedural fallback if empty)")]
        [SerializeField] private Sprite playerSprite = null;
        [SerializeField] private Sprite explosionSprite = null;
        [SerializeField] private Sprite coinBronzeSprite = null;
        [SerializeField] private Sprite coinSilverSprite = null;
        [SerializeField] private Sprite coinGoldSprite = null;
        [SerializeField] private Sprite goldenTicketSprite = null;
        [SerializeField] private Sprite basicEnemySprite = null;
        [SerializeField] private Sprite evasiveEnemySprite = null;
        [SerializeField] private Sprite greedyEnemySprite = null;
        [SerializeField] private Sprite tankEnemySprite = null;
        [SerializeField] private Sprite ghostEnemySprite = null;
        [SerializeField] private Sprite fastEnemySprite = null;
        [SerializeField] private Sprite mimicEnemySprite = null;
        [SerializeField] private Sprite immolatorEnemySprite = null;
        [SerializeField] private Sprite toothDecayEnemySprite = null;
        [SerializeField] private Sprite teleporterEnemySprite = null;

        private readonly List<SpriteRenderer> _entityRendererPool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _detonationOverlayPool = new List<SpriteRenderer>();

        private Transform _boardRoot;
        private Transform _entitiesRoot;
        private Transform _overlaysRoot;
        private Camera _mainCamera;
        private Canvas _uiCanvas;
        private GameObject _hudPanelRoot;
        private Font _uiFont;
        private InputView _inputView;
        private WonkaProceduralSpriteCatalog _proceduralSprites;
        private DamagePopupController _damagePopups;

        private Text _roundText;
        private Text _timerText;
        private Text _balanceText;
        private Text _earningsText;
        private Text _pauseButtonLabel;
        private Text _feedbackText;
        private Text _critFeedbackText;
        private Text _debugHintText;

        public event Action OnPauseClicked;

        private Func<string, string> _translate;
        private bool _isInitialized;
        private bool _isVisible = true;
        private int _boardWidth = GameBalanceConfig.BoardWidth;
        private int _boardHeight = GameBalanceConfig.BoardHeight;
        private int _lastRound = 1;
        private float _lastTimeRemaining = GameBalanceConfig.BaseRoundDuration;
        private int _lastBalance;
        private int _lastRoundEarnings;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private float _feedbackTimer;
        private float _critFeedbackTimer;
        private float _explosionFlashTimer;
        private float _detonationFlashTimer;
        private int _activeDetonationOverlayCount;

        /// <summary>
        /// Gets the root transform of the HUD Canvas so input controls and modal views can share it.
        /// </summary>
        public Transform UiCanvasTransform
        {
            get
            {
                EnsureInitialized(_boardWidth, _boardHeight);
                return _uiCanvas != null ? _uiCanvas.transform : null;
            }
        }

        /// <summary>
        /// Links the scene <see cref="InputView"/> so showing/hiding gameplay automatically toggles controls.
        /// </summary>
        public void SetInputView(InputView inputView)
        {
            _inputView = inputView;
            _inputView?.SetControlsVisible(_isVisible);
        }

        private void Awake()
        {
            EnsureInitialized(_boardWidth, _boardHeight);
        }

        private void Update()
        {
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
            {
                UpdateCameraProjection();
            }

            UpdateFadingBanner(_feedbackText, ref _feedbackTimer, FeedbackDisplayDuration);
            UpdateFadingBanner(_critFeedbackText, ref _critFeedbackTimer, CritFeedbackDisplayDuration);

            if (_explosionFlashTimer > 0f)
            {
                _explosionFlashTimer = Mathf.Max(0f, _explosionFlashTimer - Time.deltaTime);
            }

            UpdateDetonationOverlays();
            _damagePopups?.Tick(Time.deltaTime, _mainCamera);
        }

        private void OnDestroy()
        {
            _proceduralSprites?.Dispose();
            _proceduralSprites = null;
        }

        /// <summary>
        /// Ensures sprites, board floor/border, camera, EventSystem, and HUD Canvas are created.
        /// Idempotent and safe to call multiple times.
        /// </summary>
        public void EnsureInitialized(int width, int height)
        {
            if (_isInitialized && width == _boardWidth && height == _boardHeight)
            {
                return;
            }

            _boardWidth = width;
            _boardHeight = height;

            if (!_isInitialized)
            {
                _uiFont = WonkaUiFactory.LoadBuiltinFont();
                _proceduralSprites = new WonkaProceduralSpriteCatalog();
                EnsureEventSystem();
                CreateHudCanvas();
                _isInitialized = true;
            }

            RebuildStaticBoard(_boardWidth, _boardHeight);
            ConfigureCamera(_boardWidth, _boardHeight);
        }

        public void Show()
        {
            EnsureInitialized(_boardWidth, _boardHeight);
            _isVisible = true;

            if (_boardRoot != null)
            {
                _boardRoot.gameObject.SetActive(true);
            }

            if (_hudPanelRoot != null)
            {
                _hudPanelRoot.SetActive(true);
            }

            ResolveInputView()?.SetControlsVisible(true);
        }

        public void Hide()
        {
            EnsureInitialized(_boardWidth, _boardHeight);
            _isVisible = false;

            if (_boardRoot != null)
            {
                _boardRoot.gameObject.SetActive(false);
            }

            if (_hudPanelRoot != null)
            {
                _hudPanelRoot.SetActive(false);
            }

            _damagePopups?.Clear();
            ResolveInputView()?.SetControlsVisible(false);
        }

        public void RenderBoard(IReadOnlyBoard board, IReadOnlyPlayerState player)
        {
            if (board == null)
            {
                return;
            }

            EnsureInitialized(board.Width, board.Height);

            int poolIndex = 0;
            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    IReadOnlyCell cell = board.GetReadOnlyCell(x, y);
                    IReadOnlyList<Entity> entities = cell.Entities;

                    for (int i = 0; i < entities.Count; i++)
                    {
                        Entity entity = entities[i];
                        Sprite sprite = GetSpriteForEntity(entity);
                        if (sprite == null)
                        {
                            continue;
                        }

                        SpriteRenderer renderer = GetOrCreatePooledRenderer(_entityRendererPool, _entitiesRoot, "EntityRenderer", poolIndex++);
                        renderer.gameObject.SetActive(true);
                        renderer.sprite = sprite;
                        renderer.sortingOrder = GetSortingOrder(entity);
                        renderer.color = GetEntityColor(entity);
                        renderer.flipX = entity is IReadOnlyPlayerState p && p.Direction.x < 0;
                        renderer.transform.position = new Vector3(x, y, 0f);
                        renderer.transform.localScale = GetEntityScale(entity);
                    }
                }
            }

            for (int i = poolIndex; i < _entityRendererPool.Count; i++)
            {
                if (_entityRendererPool[i].gameObject.activeSelf)
                {
                    _entityRendererPool[i].gameObject.SetActive(false);
                }
            }
        }

        public void UpdateHud(int round, float timeRemaining, int balance, int roundEarnings, int totalDamageDealt)
        {
            EnsureInitialized(_boardWidth, _boardHeight);

            _lastRound = round;
            _lastTimeRemaining = timeRemaining;
            _lastBalance = balance;
            _lastRoundEarnings = roundEarnings;

            ApplyHudTexts();
        }

        public void UpdateTexts(Func<string, string> translate)
        {
            _translate = translate;
            if (!_isInitialized)
            {
                return;
            }

            ApplyHudTexts();

            if (_critFeedbackText != null)
            {
                _critFeedbackText.text = WonkaUiFactory.TranslateOrFallback(_translate, "hud.crit", "CRIT! x2");
            }

            if (_debugHintText != null)
            {
                _debugHintText.text = WonkaUiFactory.TranslateOrFallback(
                    _translate,
                    "hud.debug_hint",
                    "WASD / Flechas: Mover  |  F1/F2: Saltar Ronda");
            }

            if (_pauseButtonLabel != null)
            {
                _pauseButtonLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "pause.button", "PAUSA");
            }
        }

        public void ShowExplosionEffect(IReadOnlyList<GridPos> cells, bool isCritical)
        {
            EnsureInitialized(_boardWidth, _boardHeight);
            _explosionFlashTimer = GameBalanceConfig.ExplosionDuration;

            if (isCritical && _critFeedbackText != null)
            {
                _critFeedbackText.text = WonkaUiFactory.TranslateOrFallback(_translate, "hud.crit", "CRIT! x2");
                _critFeedbackText.color = new Color(1f, 0.94f, 0.22f, 1f);
                _critFeedbackText.gameObject.SetActive(true);
                _critFeedbackTimer = CritFeedbackDisplayDuration;
            }
        }

        public void ShowImmolatorDetonationEffect(IReadOnlyList<GridPos> cells)
        {
            EnsureInitialized(_boardWidth, _boardHeight);
            if (cells == null || cells.Count == 0)
            {
                return;
            }

            _detonationFlashTimer = DetonationFlashDuration;
            _activeDetonationOverlayCount = cells.Count;

            for (int i = 0; i < cells.Count; i++)
            {
                GridPos pos = cells[i];
                SpriteRenderer overlay = GetOrCreatePooledRenderer(_detonationOverlayPool, _overlaysRoot, "DetonationFlash", i);
                overlay.gameObject.SetActive(true);
                overlay.sprite = _proceduralSprites?.DetonationFlash;
                overlay.sortingOrder = 35;
                overlay.color = new Color(1f, 0.36f, 0.10f, 0.85f);
                overlay.transform.position = new Vector3(pos.x, pos.y, 0f);
                overlay.transform.localScale = Vector3.one * 1.05f;
            }

            for (int i = cells.Count; i < _detonationOverlayPool.Count; i++)
            {
                if (_detonationOverlayPool[i].gameObject.activeSelf)
                {
                    _detonationOverlayPool[i].gameObject.SetActive(false);
                }
            }
        }

        public void ShowCoinCollectedEffect(GridPos position, int value)
        {
            EnsureInitialized(_boardWidth, _boardHeight);

            if (_feedbackText == null)
            {
                return;
            }

            _feedbackText.text = $"+{value} {WonkaUiFactory.CurrencySymbol}!";
            _feedbackText.color = value >= (int)CoinType.GoldenTicket
                ? new Color(1f, 0.92f, 0.25f, 1f)
                : new Color(1f, 0.85f, 0.45f, 1f);
            _feedbackText.gameObject.SetActive(true);
            _feedbackTimer = FeedbackDisplayDuration;
        }

        public void ShowDamagePopup(GridPos position, int damage)
        {
            if (damage <= 0)
            {
                return;
            }

            EnsureInitialized(_boardWidth, _boardHeight);
            _damagePopups?.Show(position, damage, _mainCamera);
        }

        private void ApplyHudTexts()
        {
            if (_roundText != null)
            {
                _roundText.text = WonkaUiFactory.FormatOrFallback(_translate, "hud.round", "RONDA {0}", _lastRound);
            }

            if (_timerText != null)
            {
                float clampedTime = Mathf.Max(0f, _lastTimeRemaining);
                _timerText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "hud.time",
                    "TIEMPO {0}s",
                    clampedTime.ToString("0.0"));
                _timerText.color = clampedTime <= 5f
                    ? new Color(1f, 0.45f, 0.35f, 1f)
                    : new Color(1f, 0.94f, 0.78f, 1f);
            }

            if (_balanceText != null)
            {
                _balanceText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "hud.balance",
                    $"SALDO: {{0}} {WonkaUiFactory.CurrencySymbol}",
                    _lastBalance);
                _balanceText.color = _lastBalance < 0
                    ? WonkaUiFactory.DebtRedColor
                    : new Color(0.98f, 0.88f, 0.45f, 1f);
            }

            if (_earningsText != null)
            {
                _earningsText.text = WonkaUiFactory.FormatOrFallback(
                    _translate,
                    "hud.round_earnings",
                    $"RONDA: +{{0}} {WonkaUiFactory.CurrencySymbol}",
                    _lastRoundEarnings);
                _earningsText.color = new Color(0.62f, 0.96f, 0.65f, 1f);
            }
        }

        private InputView ResolveInputView()
        {
            if (_inputView == null)
            {
                _inputView = GetComponent<InputView>();
                if (_inputView == null)
                {
                    _inputView = FindObjectOfType<InputView>();
                }
            }

            return _inputView;
        }

        private static void UpdateFadingBanner(Text banner, ref float timer, float duration)
        {
            if (timer <= 0f || banner == null)
            {
                return;
            }

            timer -= Time.deltaTime;
            float alpha = Mathf.Clamp01(timer / duration);
            Color color = banner.color;
            color.a = alpha;
            banner.color = color;

            if (timer <= 0f)
            {
                banner.gameObject.SetActive(false);
            }
        }

        private void UpdateDetonationOverlays()
        {
            if (_detonationFlashTimer <= 0f)
            {
                return;
            }

            _detonationFlashTimer = Mathf.Max(0f, _detonationFlashTimer - Time.deltaTime);
            float ratio = _detonationFlashTimer / DetonationFlashDuration;

            for (int i = 0; i < _activeDetonationOverlayCount && i < _detonationOverlayPool.Count; i++)
            {
                SpriteRenderer overlay = _detonationOverlayPool[i];
                if (_detonationFlashTimer <= 0f)
                {
                    overlay.gameObject.SetActive(false);
                }
                else
                {
                    overlay.color = new Color(1f, 0.36f, 0.10f, 0.85f * ratio);
                }
            }

            if (_detonationFlashTimer <= 0f)
            {
                _activeDetonationOverlayCount = 0;
            }
        }

        private static int GetSortingOrder(Entity entity)
        {
            // Model Precedence: 1 = Explosion (top), 2 = Player/Enemy (middle), 3 = Coin (bottom)
            // SortingOrder: Floor = 0, Coin = 10, Player/Enemy = 20, Explosion = 30
            return (4 - Mathf.Clamp(entity.Precedence, 1, 3)) * 10;
        }

        private static Color GetEntityColor(Entity entity)
        {
            if (entity is Explosion explosion && explosion.IsCritical)
            {
                return new Color(1f, 0.94f, 0.25f, 1f);
            }

            if (entity is GhostEnemy ghost && ghost.IsInvisible)
            {
                return new Color(1f, 1f, 1f, 0.25f);
            }

            if (entity is ImmolatorEnemy immolator && immolator.DetonationTimeRemaining <= 1.5f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);
                return Color.Lerp(Color.white, new Color(1f, 0.25f, 0.12f, 1f), pulse);
            }

            if (entity is Coin coin && coin.IsBrittle)
            {
                return new Color(0.65f, 0.62f, 0.58f, 1f);
            }

            return Color.white;
        }

        private Vector3 GetEntityScale(Entity entity)
        {
            if (entity is Explosion explosion)
            {
                if (explosion.IsCritical)
                {
                    return new Vector3(1.22f, 1.22f, 1f);
                }

                if (_explosionFlashTimer > 0f)
                {
                    float pulse = 1f + 0.14f * (_explosionFlashTimer / GameBalanceConfig.ExplosionDuration);
                    return new Vector3(pulse, pulse, 1f);
                }
            }

            if (entity is ImmolatorEnemy immolator && immolator.DetonationTimeRemaining <= 1.5f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);
                float scale = 1f + 0.16f * pulse;
                return new Vector3(scale, scale, 1f);
            }

            return Vector3.one;
        }

        private Sprite GetSpriteForEntity(Entity entity)
        {
            if (entity is Explosion)
            {
                return explosionSprite != null ? explosionSprite : _proceduralSprites?.Explosion;
            }

            if (entity is Player)
            {
                return playerSprite != null ? playerSprite : _proceduralSprites?.Player;
            }

            if (entity is Enemy enemy)
            {
                return GetEnemySprite(enemy.Type);
            }

            if (entity is Coin coin)
            {
                switch (coin.Type)
                {
                    case CoinType.Bronze:
                        return coinBronzeSprite != null ? coinBronzeSprite : _proceduralSprites?.CoinBronze;
                    case CoinType.Silver:
                        return coinSilverSprite != null ? coinSilverSprite : _proceduralSprites?.CoinSilver;
                    case CoinType.Gold:
                        return coinGoldSprite != null ? coinGoldSprite : _proceduralSprites?.CoinGold;
                    case CoinType.GoldenTicket:
                        return goldenTicketSprite != null ? goldenTicketSprite : _proceduralSprites?.GoldenTicket;
                    default:
                        return coinBronzeSprite != null ? coinBronzeSprite : _proceduralSprites?.CoinBronze;
                }
            }

            return null;
        }

        private Sprite GetEnemySprite(EnemyType enemyType)
        {
            Sprite custom = GetCustomEnemySprite(enemyType);
            if (custom != null)
            {
                return custom;
            }

            return _proceduralSprites?.GetEnemySprite(enemyType);
        }

        private Sprite GetCustomEnemySprite(EnemyType enemyType)
        {
            switch (enemyType)
            {
                case EnemyType.Basic: return basicEnemySprite;
                case EnemyType.Evasive: return evasiveEnemySprite;
                case EnemyType.Greedy: return greedyEnemySprite;
                case EnemyType.Tank: return tankEnemySprite;
                case EnemyType.Ghost: return ghostEnemySprite;
                case EnemyType.Fast: return fastEnemySprite;
                case EnemyType.Mimic: return mimicEnemySprite;
                case EnemyType.Immolator: return immolatorEnemySprite;
                case EnemyType.ToothDecay: return toothDecayEnemySprite;
                case EnemyType.Teleporter: return teleporterEnemySprite;
                default: return null;
            }
        }

        private static SpriteRenderer GetOrCreatePooledRenderer(
            List<SpriteRenderer> pool,
            Transform parent,
            string prefix,
            int index)
        {
            while (pool.Count <= index)
            {
                var go = new GameObject($"{prefix}_{pool.Count}");
                go.transform.SetParent(parent, false);
                var sr = go.AddComponent<SpriteRenderer>();
                go.SetActive(false);
                pool.Add(sr);
            }

            return pool[index];
        }

        private void RebuildStaticBoard(int width, int height)
        {
            if (_boardRoot != null)
            {
                Destroy(_boardRoot.gameObject);
            }

            var boardGo = new GameObject("BoardRoot");
            boardGo.transform.SetParent(transform, false);
            _boardRoot = boardGo.transform;

            var floorRoot = new GameObject("FloorAndBorder").transform;
            floorRoot.SetParent(_boardRoot, false);

            var entitiesGo = new GameObject("EntitiesRoot");
            entitiesGo.transform.SetParent(_boardRoot, false);
            _entitiesRoot = entitiesGo.transform;
            _entityRendererPool.Clear();

            var overlaysGo = new GameObject("OverlaysRoot");
            overlaysGo.transform.SetParent(_boardRoot, false);
            _overlaysRoot = overlaysGo.transform;
            _detonationOverlayPool.Clear();
            _activeDetonationOverlayCount = 0;

            for (int x = -1; x <= width; x++)
            {
                for (int y = -1; y <= height; y++)
                {
                    bool isBorder = x < 0 || x >= width || y < 0 || y >= height;
                    var tileGo = new GameObject(isBorder ? $"Border_{x}_{y}" : $"Tile_{x}_{y}");
                    tileGo.transform.SetParent(floorRoot, false);
                    tileGo.transform.position = new Vector3(x, y, 0f);

                    var sr = tileGo.AddComponent<SpriteRenderer>();
                    if (isBorder)
                    {
                        sr.sprite = _proceduralSprites?.Border;
                        sr.sortingOrder = -5;
                    }
                    else
                    {
                        sr.sprite = (x + y) % 2 == 0 ? _proceduralSprites?.FloorDark : _proceduralSprites?.FloorLight;
                        sr.sortingOrder = 0;
                    }
                }
            }

            boardGo.SetActive(_isVisible);
        }

        private void ConfigureCamera(int width, int height)
        {
            _mainCamera = Camera.main;
            if (_mainCamera == null)
            {
                _mainCamera = FindObjectOfType<Camera>();
            }

            if (_mainCamera == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                _mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            _mainCamera.orthographic = true;
            _mainCamera.clearFlags = CameraClearFlags.SolidColor;
            _mainCamera.backgroundColor = new Color(0.14f, 0.07f, 0.06f, 1f);
            _mainCamera.transform.position = new Vector3((width - 1) * 0.5f, (height - 1) * 0.5f, -10f);
            _mainCamera.transform.rotation = Quaternion.identity;

            UpdateCameraProjection();
        }

        private void UpdateCameraProjection()
        {
            if (_mainCamera == null)
            {
                return;
            }

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;

            float aspect = _mainCamera.aspect;
            if (aspect <= 0.01f && Screen.height > 0)
            {
                aspect = (float)Screen.width / Screen.height;
            }

            float minSizeForWidth = (_boardWidth * 0.5f + 1.5f) / Mathf.Max(0.25f, aspect);
            _mainCamera.orthographicSize = Mathf.Max(DefaultOrthographicSize, minSizeForWidth);
        }

        private void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null)
            {
                return;
            }

            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<StandaloneInputModule>();
        }

        private void CreateHudCanvas()
        {
            if (_uiCanvas != null)
            {
                return;
            }

            var canvasGo = new GameObject("WonkaHudCanvas", typeof(RectTransform));
            canvasGo.GetComponent<RectTransform>().SetParent(transform, false);

            _uiCanvas = canvasGo.AddComponent<Canvas>();
            _uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _uiCanvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Gameplay HUD container (toggled independently of modal panels inside _uiCanvas)
            _hudPanelRoot = new GameObject("GameplayHudRoot", typeof(RectTransform));
            var hudRect = _hudPanelRoot.GetComponent<RectTransform>();
            hudRect.SetParent(canvasGo.transform, false);
            hudRect.anchorMin = Vector2.zero;
            hudRect.anchorMax = Vector2.one;
            hudRect.offsetMin = Vector2.zero;
            hudRect.offsetMax = Vector2.zero;

            var popupsGo = new GameObject("DamagePopupsRoot", typeof(RectTransform));
            var popupsRoot = popupsGo.GetComponent<RectTransform>();
            popupsRoot.SetParent(hudRect, false);
            popupsRoot.anchorMin = Vector2.zero;
            popupsRoot.anchorMax = Vector2.one;
            popupsRoot.offsetMin = Vector2.zero;
            popupsRoot.offsetMax = Vector2.zero;
            _damagePopups = new DamagePopupController(popupsRoot, _uiFont);

            // Left HUD panel: Round & Timer
            GameObject leftPanelGo = WonkaUiFactory.CreatePanel(
                "LeftHudPanel",
                hudRect,
                new Color(0.21f, 0.08f, 0.28f, 0.92f),
                new Vector2(0.015f, 0.84f),
                new Vector2(0.215f, 0.98f),
                Vector2.zero,
                Vector2.zero);

            GameObject leftTrimGo = WonkaUiFactory.CreatePanel(
                "LeftGoldTrim",
                leftPanelGo.transform,
                new Color(0.93f, 0.75f, 0.22f, 1f),
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                Vector2.zero,
                new Vector2(0f, 4f));
            leftTrimGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);

            _roundText = WonkaUiFactory.CreateText(
                "RoundText",
                leftPanelGo.transform,
                _uiFont,
                "RONDA 1",
                30,
                TextAnchor.MiddleLeft,
                new Color(1f, 0.86f, 0.35f, 1f),
                new Vector2(0.08f, 0.50f),
                new Vector2(0.94f, 0.94f));

            _timerText = WonkaUiFactory.CreateText(
                "TimerText",
                leftPanelGo.transform,
                _uiFont,
                "TIEMPO 20.0s",
                28,
                TextAnchor.MiddleLeft,
                new Color(1f, 0.94f, 0.78f, 1f),
                new Vector2(0.08f, 0.08f),
                new Vector2(0.94f, 0.50f));

            Button pauseButton = WonkaUiFactory.CreateButton(
                "PauseButton",
                hudRect,
                _uiFont,
                "PAUSA",
                22,
                WonkaUiFactory.WonkaHeaderColor,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.015f, 0.76f),
                new Vector2(0.145f, 0.825f),
                out _pauseButtonLabel);
            pauseButton.onClick.AddListener(() => OnPauseClicked?.Invoke());

            // Right HUD panel: Balance (top) + RoundEarnings (bottom) in ₩
            GameObject rightPanelGo = WonkaUiFactory.CreatePanel(
                "RightHudPanel",
                hudRect,
                new Color(0.21f, 0.08f, 0.28f, 0.92f),
                new Vector2(0.785f, 0.84f),
                new Vector2(0.985f, 0.98f),
                Vector2.zero,
                Vector2.zero);

            GameObject rightTrimGo = WonkaUiFactory.CreatePanel(
                "RightGoldTrim",
                rightPanelGo.transform,
                new Color(0.93f, 0.75f, 0.22f, 1f),
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                Vector2.zero,
                new Vector2(0f, 4f));
            rightTrimGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);

            _balanceText = WonkaUiFactory.CreateText(
                "BalanceText",
                rightPanelGo.transform,
                _uiFont,
                $"SALDO: 0 {WonkaUiFactory.CurrencySymbol}",
                28,
                TextAnchor.MiddleRight,
                new Color(0.98f, 0.88f, 0.45f, 1f),
                new Vector2(0.06f, 0.50f),
                new Vector2(0.92f, 0.94f));

            _earningsText = WonkaUiFactory.CreateText(
                "RoundEarningsText",
                rightPanelGo.transform,
                _uiFont,
                $"RONDA: +0 {WonkaUiFactory.CurrencySymbol}",
                26,
                TextAnchor.MiddleRight,
                new Color(0.62f, 0.96f, 0.65f, 1f),
                new Vector2(0.06f, 0.08f),
                new Vector2(0.92f, 0.50f));

            _critFeedbackText = WonkaUiFactory.CreateText(
                "CritFeedbackText",
                _hudPanelRoot.transform,
                _uiFont,
                "¡CRÍTICO! x2",
                44,
                TextAnchor.MiddleCenter,
                new Color(1f, 0.94f, 0.22f, 1f),
                new Vector2(0.35f, 0.84f),
                new Vector2(0.65f, 0.91f));
            _critFeedbackText.gameObject.SetActive(false);

            _feedbackText = WonkaUiFactory.CreateText(
                "CoinFeedbackText",
                _hudPanelRoot.transform,
                _uiFont,
                string.Empty,
                40,
                TextAnchor.MiddleCenter,
                new Color(1f, 0.90f, 0.30f, 1f),
                new Vector2(0.35f, 0.76f),
                new Vector2(0.65f, 0.84f));
            _feedbackText.gameObject.SetActive(false);

            _debugHintText = WonkaUiFactory.CreateText(
                "DebugHintText",
                _hudPanelRoot.transform,
                _uiFont,
                "WASD / Flechas: Mover  |  F1/F2: Saltar Ronda",
                19,
                TextAnchor.LowerLeft,
                new Color(1f, 0.90f, 0.68f, 0.70f),
                new Vector2(0.02f, 0.01f),
                new Vector2(0.60f, 0.05f),
                bestFit: false);

            _hudPanelRoot.SetActive(_isVisible);
        }
    }
}
