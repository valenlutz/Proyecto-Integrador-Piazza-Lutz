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
        private const int SpriteResolution = 16;
        private const float DefaultOrthographicSize = 11.5f;
        private const float FeedbackDisplayDuration = 1.2f;
        private const float CritFeedbackDisplayDuration = 0.85f;
        private const float DetonationFlashDuration = 0.35f;
        private const float DamagePopEnterDuration = 0.4f;
        private const float DamagePopHoldDuration = 0.7f;
        private const float DamagePopExitDuration = 0.3f;
        private const float DamagePopTotalDuration = DamagePopEnterDuration + DamagePopHoldDuration + DamagePopExitDuration;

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
        private readonly List<DamagePopupEntry> _damagePopupPool = new List<DamagePopupEntry>();
        private readonly List<Texture2D> _generatedTextures = new List<Texture2D>();
        private readonly List<Sprite> _generatedSprites = new List<Sprite>();
        private readonly Dictionary<EnemyType, Sprite> _fallbackEnemySprites = new Dictionary<EnemyType, Sprite>();

        private Transform _boardRoot;
        private Transform _entitiesRoot;
        private Transform _overlaysRoot;
        private Camera _mainCamera;
        private Canvas _uiCanvas;
        private GameObject _hudPanelRoot;
        private RectTransform _damagePopupsRoot;
        private Font _uiFont;
        private InputView _inputView;

        private Text _roundText;
        private Text _timerText;
        private Text _balanceText;
        private Text _earningsText;
        private Text _pauseButtonLabel;
        private Text _feedbackText;
        private Text _critFeedbackText;
        private Text _debugHintText;

        public event Action OnPauseClicked;

        private Sprite _fallbackFloorLightSprite;
        private Sprite _fallbackFloorDarkSprite;
        private Sprite _fallbackBorderSprite;
        private Sprite _fallbackPlayerSprite;
        private Sprite _fallbackCoinBronzeSprite;
        private Sprite _fallbackCoinSilverSprite;
        private Sprite _fallbackCoinGoldSprite;
        private Sprite _fallbackGoldenTicketSprite;
        private Sprite _fallbackExplosionSprite;
        private Sprite _fallbackDetonationFlashSprite;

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
            UpdateDamagePopups();
        }

        private void OnDestroy()
        {
            foreach (Sprite sprite in _generatedSprites)
            {
                if (sprite != null)
                {
                    Destroy(sprite);
                }
            }

            foreach (Texture2D texture in _generatedTextures)
            {
                if (texture != null)
                {
                    Destroy(texture);
                }
            }

            _generatedSprites.Clear();
            _generatedTextures.Clear();
            _fallbackEnemySprites.Clear();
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
                CreateProceduralSprites();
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

            ClearDamagePopups();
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
                overlay.sprite = _fallbackDetonationFlashSprite;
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
            if (_damagePopupsRoot == null)
            {
                return;
            }

            DamagePopupEntry entry = GetOrCreateDamagePopup();
            entry.IsActive = true;
            entry.Elapsed = 0f;
            entry.GridPosition = position;
            entry.HorizontalJitter = UnityEngine.Random.Range(-0.18f, 0.18f);
            entry.Label.text = damage.ToString();
            entry.Root.SetActive(true);
            ApplyDamagePopupVisuals(entry);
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
                return explosionSprite != null ? explosionSprite : _fallbackExplosionSprite;
            }

            if (entity is Player)
            {
                return playerSprite != null ? playerSprite : _fallbackPlayerSprite;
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
                        return coinBronzeSprite != null ? coinBronzeSprite : _fallbackCoinBronzeSprite;
                    case CoinType.Silver:
                        return coinSilverSprite != null ? coinSilverSprite : _fallbackCoinSilverSprite;
                    case CoinType.Gold:
                        return coinGoldSprite != null ? coinGoldSprite : _fallbackCoinGoldSprite;
                    case CoinType.GoldenTicket:
                        return goldenTicketSprite != null ? goldenTicketSprite : _fallbackGoldenTicketSprite;
                    default:
                        return coinBronzeSprite != null ? coinBronzeSprite : _fallbackCoinBronzeSprite;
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

            if (_fallbackEnemySprites.TryGetValue(enemyType, out Sprite fallback))
            {
                return fallback;
            }

            return _fallbackEnemySprites.TryGetValue(EnemyType.Basic, out Sprite basicFallback) ? basicFallback : null;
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
                        sr.sprite = _fallbackBorderSprite;
                        sr.sortingOrder = -5;
                    }
                    else
                    {
                        sr.sprite = (x + y) % 2 == 0 ? _fallbackFloorDarkSprite : _fallbackFloorLightSprite;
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
            _damagePopupsRoot = popupsGo.GetComponent<RectTransform>();
            _damagePopupsRoot.SetParent(hudRect, false);
            _damagePopupsRoot.anchorMin = Vector2.zero;
            _damagePopupsRoot.anchorMax = Vector2.one;
            _damagePopupsRoot.offsetMin = Vector2.zero;
            _damagePopupsRoot.offsetMax = Vector2.zero;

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

        private void CreateProceduralSprites()
        {
            _fallbackFloorLightSprite = CreateTileSprite(
                new Color(0.45f, 0.26f, 0.14f, 1f),
                new Color(0.51f, 0.30f, 0.17f, 1f),
                new Color(0.36f, 0.20f, 0.10f, 1f));

            _fallbackFloorDarkSprite = CreateTileSprite(
                new Color(0.34f, 0.18f, 0.10f, 1f),
                new Color(0.39f, 0.22f, 0.12f, 1f),
                new Color(0.26f, 0.13f, 0.07f, 1f));

            _fallbackBorderSprite = CreateBorderSprite();
            _fallbackPlayerSprite = CreatePlayerSprite();
            _fallbackCoinBronzeSprite = CreateCoinSprite(new Color(0.76f, 0.44f, 0.22f, 1f), new Color(0.92f, 0.65f, 0.40f, 1f), new Color(0.42f, 0.21f, 0.08f, 1f));
            _fallbackCoinSilverSprite = CreateCoinSprite(new Color(0.75f, 0.80f, 0.86f, 1f), new Color(0.95f, 0.98f, 1f, 1f), new Color(0.40f, 0.45f, 0.52f, 1f));
            _fallbackCoinGoldSprite = CreateCoinSprite(new Color(0.95f, 0.74f, 0.08f, 1f), new Color(1f, 0.93f, 0.45f, 1f), new Color(0.60f, 0.42f, 0.02f, 1f));
            _fallbackGoldenTicketSprite = CreateGoldenTicketSprite();
            _fallbackExplosionSprite = CreateExplosionSprite();
            _fallbackDetonationFlashSprite = CreateDetonationFlashSprite();

            CreateFallbackEnemySprites();
        }

        private void CreateFallbackEnemySprites()
        {
            _fallbackEnemySprites[EnemyType.Basic] = CreateCandyCreatureSprite(
                new Color(0.14f, 0.68f, 0.62f, 1f),
                new Color(0.85f, 0.22f, 0.34f, 1f),
                new Color(1f, 0.95f, 0.55f, 1f));

            _fallbackEnemySprites[EnemyType.Evasive] = CreateCandyCreatureSprite(
                new Color(0.26f, 0.86f, 0.62f, 1f),
                new Color(0.95f, 0.98f, 0.95f, 1f),
                new Color(0.10f, 0.35f, 0.25f, 1f));

            _fallbackEnemySprites[EnemyType.Greedy] = CreateCandyCreatureSprite(
                new Color(0.32f, 0.24f, 0.78f, 1f),
                new Color(0.98f, 0.76f, 0.16f, 1f),
                new Color(1f, 0.92f, 0.30f, 1f));

            _fallbackEnemySprites[EnemyType.Tank] = CreateTankEnemySprite();
            _fallbackEnemySprites[EnemyType.Ghost] = CreateGhostEnemySprite();

            _fallbackEnemySprites[EnemyType.Fast] = CreateCandyCreatureSprite(
                new Color(0.96f, 0.88f, 0.18f, 1f),
                new Color(0.94f, 0.24f, 0.62f, 1f),
                new Color(0.18f, 0.08f, 0.14f, 1f));

            _fallbackEnemySprites[EnemyType.Mimic] = CreateCandyCreatureSprite(
                new Color(0.42f, 0.16f, 0.48f, 1f),
                new Color(0.84f, 0.88f, 0.95f, 1f),
                new Color(0.95f, 0.32f, 0.82f, 1f));

            _fallbackEnemySprites[EnemyType.Immolator] = CreateImmolatorEnemySprite();
            _fallbackEnemySprites[EnemyType.ToothDecay] = CreateToothDecayEnemySprite();
            _fallbackEnemySprites[EnemyType.Teleporter] = CreateTeleporterEnemySprite();
        }

        private Sprite CreateTileSprite(Color baseColor, Color highlightColor, Color bevelColor)
        {
            Texture2D tex = CreateBlankTexture();
            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    bool isOuter = x == 0 || y == 0 || x == SpriteResolution - 1 || y == SpriteResolution - 1;
                    bool isInnerHighlight = (x == 2 && y >= 2 && y <= 13) || (y == 13 && x >= 2 && x <= 13);
                    Color c = isOuter ? bevelColor : (isInnerHighlight ? highlightColor : baseColor);
                    tex.SetPixel(x, y, c);
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreateBorderSprite()
        {
            Texture2D tex = CreateBlankTexture();
            Color baseCocoa = new Color(0.18f, 0.08f, 0.06f, 1f);
            Color darkRim = new Color(0.10f, 0.04f, 0.03f, 1f);
            Color goldRivet = new Color(0.86f, 0.67f, 0.20f, 1f);

            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    bool edge = x == 0 || y == 0 || x == SpriteResolution - 1 || y == SpriteResolution - 1;
                    bool rivet = (x == 3 || x == 12) && (y == 3 || y == 12);
                    Color c = rivet ? goldRivet : (edge ? darkRim : baseCocoa);
                    tex.SetPixel(x, y, c);
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreatePlayerSprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color outline = new Color(0.12f, 0.05f, 0.16f, 1f);
            Color purpleCoat = new Color(0.46f, 0.16f, 0.62f, 1f);
            Color darkPurple = new Color(0.32f, 0.10f, 0.45f, 1f);
            Color goldAccent = new Color(0.98f, 0.80f, 0.22f, 1f);
            Color skin = new Color(0.97f, 0.82f, 0.69f, 1f);
            Color eye = new Color(0.10f, 0.08f, 0.12f, 1f);

            FillRect(tex, 4, 2, 11, 7, purpleCoat);
            FillRect(tex, 4, 2, 11, 2, darkPurple);
            FillRect(tex, 7, 3, 8, 6, goldAccent);

            FillRect(tex, 5, 7, 10, 10, skin);
            tex.SetPixel(6, 9, eye);
            tex.SetPixel(9, 9, eye);

            FillRect(tex, 3, 11, 12, 11, outline);
            FillRect(tex, 5, 12, 10, 12, goldAccent);
            FillRect(tex, 5, 13, 10, 14, purpleCoat);

            FillRect(tex, 4, 1, 11, 1, outline);
            FillRect(tex, 5, 15, 10, 15, outline);
            tex.SetPixel(3, 3, outline);
            tex.SetPixel(3, 4, outline);
            tex.SetPixel(3, 5, outline);
            tex.SetPixel(12, 3, outline);
            tex.SetPixel(12, 4, outline);
            tex.SetPixel(12, 5, outline);

            return FinalizeSprite(tex);
        }

        private Sprite CreateCoinSprite(Color bodyColor, Color shineColor, Color rimColor)
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            float center = 7.5f;

            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= 5.6f)
                    {
                        if (dist >= 4.4f)
                        {
                            tex.SetPixel(x, y, rimColor);
                        }
                        else if (dx < -0.5f && dy > 0.5f && dist < 3.5f)
                        {
                            tex.SetPixel(x, y, shineColor);
                        }
                        else
                        {
                            tex.SetPixel(x, y, bodyColor);
                        }
                    }
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreateGoldenTicketSprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color gold = new Color(1f, 0.84f, 0.14f, 1f);
            Color brightGold = new Color(1f, 0.96f, 0.62f, 1f);
            Color border = new Color(0.65f, 0.42f, 0.04f, 1f);

            FillRect(tex, 2, 4, 13, 11, gold);
            FillRect(tex, 2, 4, 13, 4, border);
            FillRect(tex, 2, 11, 13, 11, border);
            FillRect(tex, 2, 4, 2, 11, border);
            FillRect(tex, 13, 4, 13, 11, border);

            tex.SetPixel(2, 4, Color.clear);
            tex.SetPixel(13, 4, Color.clear);
            tex.SetPixel(2, 11, Color.clear);
            tex.SetPixel(13, 11, Color.clear);

            FillRect(tex, 4, 9, 11, 9, brightGold);
            tex.SetPixel(5, 8, border);
            tex.SetPixel(5, 7, border);
            tex.SetPixel(6, 6, border);
            tex.SetPixel(7, 7, border);
            tex.SetPixel(8, 7, border);
            tex.SetPixel(9, 6, border);
            tex.SetPixel(10, 7, border);
            tex.SetPixel(10, 8, border);

            return FinalizeSprite(tex);
        }

        private Sprite CreateCandyCreatureSprite(Color bodyColor, Color trimColor, Color eyeColor)
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color outline = new Color(0.10f, 0.07f, 0.12f, 1f);

            FillRect(tex, 4, 2, 11, 12, bodyColor);
            FillRect(tex, 4, 2, 11, 4, trimColor);
            FillRect(tex, 4, 1, 11, 1, outline);
            FillRect(tex, 5, 13, 10, 13, outline);
            tex.SetPixel(6, 9, eyeColor);
            tex.SetPixel(9, 9, eyeColor);

            return FinalizeSprite(tex);
        }

        private Sprite CreateTankEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color armor = new Color(0.36f, 0.34f, 0.42f, 1f);
            Color cocoaCore = new Color(0.24f, 0.14f, 0.12f, 1f);
            Color rim = new Color(0.14f, 0.12f, 0.18f, 1f);
            Color visor = new Color(1f, 0.42f, 0.18f, 1f);

            FillRect(tex, 2, 2, 13, 13, armor);
            FillRect(tex, 4, 4, 11, 11, cocoaCore);
            FillRect(tex, 2, 1, 13, 1, rim);
            FillRect(tex, 2, 14, 13, 14, rim);
            FillRect(tex, 1, 2, 1, 13, rim);
            FillRect(tex, 14, 2, 14, 13, rim);
            FillRect(tex, 5, 9, 10, 10, visor);

            return FinalizeSprite(tex);
        }

        private Sprite CreateGhostEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color wisp = new Color(0.88f, 0.84f, 0.98f, 0.95f);
            Color shade = new Color(0.66f, 0.60f, 0.88f, 0.95f);
            Color eye = new Color(0.24f, 0.10f, 0.40f, 1f);

            FillRect(tex, 4, 4, 11, 12, wisp);
            FillRect(tex, 5, 13, 10, 13, wisp);
            FillRect(tex, 4, 2, 5, 3, shade);
            FillRect(tex, 7, 2, 8, 3, shade);
            FillRect(tex, 10, 2, 11, 3, shade);
            tex.SetPixel(6, 9, eye);
            tex.SetPixel(9, 9, eye);

            return FinalizeSprite(tex);
        }

        private Sprite CreateImmolatorEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color fieryRed = new Color(0.92f, 0.20f, 0.12f, 1f);
            Color hotOrange = new Color(1f, 0.56f, 0.10f, 1f);
            Color spark = new Color(1f, 0.95f, 0.45f, 1f);
            Color dark = new Color(0.22f, 0.05f, 0.04f, 1f);

            float center = 7.5f;
            for (int y = 1; y < 13; y++)
            {
                for (int x = 2; x < 14; x++)
                {
                    float dist = Mathf.Sqrt((x - center) * (x - center) + (y - 6.5f) * (y - 6.5f));
                    if (dist <= 5.2f)
                    {
                        tex.SetPixel(x, y, dist <= 3.0f ? hotOrange : fieryRed);
                    }
                }
            }

            tex.SetPixel(6, 7, dark);
            tex.SetPixel(9, 7, dark);
            tex.SetPixel(7, 12, dark);
            tex.SetPixel(8, 13, dark);
            tex.SetPixel(9, 14, spark);
            tex.SetPixel(10, 14, spark);
            tex.SetPixel(9, 15, hotOrange);

            return FinalizeSprite(tex);
        }

        private Sprite CreateToothDecayEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color enamel = new Color(0.94f, 0.92f, 0.84f, 1f);
            Color decay = new Color(0.56f, 0.84f, 0.20f, 1f);
            Color cavity = new Color(0.22f, 0.16f, 0.12f, 1f);

            FillRect(tex, 4, 6, 11, 13, enamel);
            FillRect(tex, 4, 2, 6, 5, enamel);
            FillRect(tex, 9, 2, 11, 5, enamel);
            FillRect(tex, 6, 9, 9, 11, decay);
            tex.SetPixel(5, 11, cavity);
            tex.SetPixel(10, 11, cavity);
            FillRect(tex, 6, 7, 9, 7, cavity);

            return FinalizeSprite(tex);
        }

        private Sprite CreateTeleporterEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color outerMagenta = new Color(0.76f, 0.18f, 0.88f, 1f);
            Color innerCyan = new Color(0.32f, 0.92f, 0.96f, 1f);
            Color coreWhite = new Color(0.98f, 0.92f, 1f, 1f);

            float center = 7.5f;
            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    float dist = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    if (dist <= 5.8f)
                    {
                        if (dist <= 2.1f)
                        {
                            tex.SetPixel(x, y, coreWhite);
                        }
                        else if (dist <= 3.8f)
                        {
                            tex.SetPixel(x, y, innerCyan);
                        }
                        else
                        {
                            tex.SetPixel(x, y, outerMagenta);
                        }
                    }
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreateExplosionSprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color outerCaramel = new Color(0.92f, 0.42f, 0.10f, 0.92f);
            Color midGold = new Color(1f, 0.74f, 0.12f, 0.96f);
            Color hotCore = new Color(1f, 0.96f, 0.74f, 1f);

            float center = 7.5f;
            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    bool onCrossArm = dx <= 2.2f || dy <= 2.2f;

                    if (dist <= 3.0f)
                    {
                        tex.SetPixel(x, y, hotCore);
                    }
                    else if (dist <= 5.4f || (onCrossArm && dist <= 7.4f))
                    {
                        tex.SetPixel(x, y, midGold);
                    }
                    else if (dist <= 7.2f)
                    {
                        tex.SetPixel(x, y, outerCaramel);
                    }
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreateDetonationFlashSprite()
        {
            Texture2D tex = CreateBlankTexture(new Color(1f, 0.36f, 0.10f, 0.85f));
            Color rim = new Color(1f, 0.82f, 0.25f, 1f);
            for (int i = 0; i < SpriteResolution; i++)
            {
                tex.SetPixel(i, 0, rim);
                tex.SetPixel(i, SpriteResolution - 1, rim);
                tex.SetPixel(0, i, rim);
                tex.SetPixel(SpriteResolution - 1, i, rim);
            }

            return FinalizeSprite(tex);
        }

        private Texture2D CreateBlankTexture()
        {
            return CreateBlankTexture(Color.black);
        }

        private Texture2D CreateBlankTexture(Color fillColor)
        {
            var tex = new Texture2D(SpriteResolution, SpriteResolution, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[SpriteResolution * SpriteResolution];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = fillColor;
            }

            tex.SetPixels(pixels);
            _generatedTextures.Add(tex);
            return tex;
        }

        private Sprite FinalizeSprite(Texture2D tex)
        {
            tex.Apply();
            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, SpriteResolution, SpriteResolution),
                new Vector2(0.5f, 0.5f),
                SpriteResolution);
            _generatedSprites.Add(sprite);
            return sprite;
        }

        private DamagePopupEntry GetOrCreateDamagePopup()
        {
            for (int i = 0; i < _damagePopupPool.Count; i++)
            {
                if (!_damagePopupPool[i].IsActive)
                {
                    return _damagePopupPool[i];
                }
            }

            var go = new GameObject($"DamagePopup_{_damagePopupPool.Count}", typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(_damagePopupsRoot, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(180f, 64f);

            var label = go.AddComponent<Text>();
            label.font = _uiFont;
            label.fontSize = 18;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.color = new Color(0.95f, 0.12f, 0.12f, 1f);

            var outlineA = go.AddComponent<Outline>();
            outlineA.effectColor = Color.white;
            outlineA.effectDistance = new Vector2(0.5f, -0.5f);

            var outlineB = go.AddComponent<Outline>();
            outlineB.effectColor = Color.white;
            outlineB.effectDistance = new Vector2(-0.5f, 0.5f);

            var entry = new DamagePopupEntry
            {
                Root = go,
                Rect = rect,
                Label = label,
                OutlineA = outlineA,
                OutlineB = outlineB
            };

            go.SetActive(false);
            _damagePopupPool.Add(entry);
            return entry;
        }

        private void UpdateDamagePopups()
        {
            if (_damagePopupPool.Count == 0)
            {
                return;
            }

            float dt = Time.deltaTime;
            for (int i = 0; i < _damagePopupPool.Count; i++)
            {
                DamagePopupEntry entry = _damagePopupPool[i];
                if (!entry.IsActive)
                {
                    continue;
                }

                entry.Elapsed += dt;
                if (entry.Elapsed >= DamagePopTotalDuration)
                {
                    entry.IsActive = false;
                    entry.Root.SetActive(false);
                    continue;
                }

                ApplyDamagePopupVisuals(entry);
            }
        }

        private void ApplyDamagePopupVisuals(DamagePopupEntry entry)
        {
            float elapsed = entry.Elapsed;
            float alpha;
            float scale;
            float riseOffset;

            if (elapsed < DamagePopEnterDuration)
            {
                float t = Mathf.Clamp01(elapsed / DamagePopEnterDuration);
                float easeOut = 1f - (1f - t) * (1f - t);
                alpha = easeOut;
                scale = t < 0.65f
                    ? Mathf.Lerp(0.55f, 1.15f, t / 0.65f)
                    : Mathf.Lerp(1.15f, 1.0f, (t - 0.65f) / 0.35f);
                riseOffset = 0.25f * easeOut;
            }
            else if (elapsed < DamagePopEnterDuration + DamagePopHoldDuration)
            {
                alpha = 1f;
                scale = 1.0f;
                riseOffset = 0.25f;
            }
            else
            {
                float exitElapsed = elapsed - (DamagePopEnterDuration + DamagePopHoldDuration);
                float t = Mathf.Clamp01(exitElapsed / DamagePopExitDuration);
                alpha = 1f - t;
                scale = Mathf.Lerp(1.0f, 0.88f, t);
                riseOffset = 0.25f + 0.25f * t;
            }

            entry.Label.color = new Color(0.95f, 0.12f, 0.12f, alpha);
            var whiteOutline = new Color(1f, 1f, 1f, alpha);
            entry.OutlineA.effectColor = whiteOutline;
            entry.OutlineB.effectColor = whiteOutline;
            entry.Rect.localScale = new Vector3(scale, scale, 1f);

            Camera cam = _mainCamera != null ? _mainCamera : Camera.main;
            if (cam != null && _damagePopupsRoot != null)
            {
                Vector3 worldPos = new Vector3(
                    entry.GridPosition.x + entry.HorizontalJitter,
                    entry.GridPosition.y + 0.55f + riseOffset,
                    0f);
                Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _damagePopupsRoot,
                    screenPos,
                    null,
                    out Vector2 localPos))
                {
                    entry.Rect.anchoredPosition = localPos;
                }
            }
        }

        private void ClearDamagePopups()
        {
            for (int i = 0; i < _damagePopupPool.Count; i++)
            {
                _damagePopupPool[i].IsActive = false;
                if (_damagePopupPool[i].Root != null)
                {
                    _damagePopupPool[i].Root.SetActive(false);
                }
            }
        }

        private sealed class DamagePopupEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public Text Label;
            public Outline OutlineA;
            public Outline OutlineB;
            public GridPos GridPosition;
            public float HorizontalJitter;
            public float Elapsed;
            public bool IsActive;
        }

        private static void FillRect(Texture2D tex, int xMin, int yMin, int xMax, int yMax, Color color)
        {
            for (int y = yMin; y <= yMax; y++)
            {
                for (int x = xMin; x <= xMax; x++)
                {
                    tex.SetPixel(x, y, color);
                }
            }
        }
    }
}
