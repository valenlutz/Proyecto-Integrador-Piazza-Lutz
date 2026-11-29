using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.ViewContracts;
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
        private RectTransform _worldPopupsRoot;
        private WorldPopupController _worldPopupController;
        private Font _uiFont;
        private InputView _inputView;
        private WonkaProceduralSpriteCatalog _proceduralSprites;
        private EntityVisualVisitor _visualVisitor;

        private Text _roundText;
        private Text _timerText;
        private Text _balanceText;
        private Text _earningsText;
        private Text _pauseButtonLabel;
        private Text _debugHintText;

        private GameObject _newEnemyBannerRoot;
        private CanvasGroup _newEnemyBannerCanvasGroup;
        private Image _newEnemyBannerIcon;
        private Text _newEnemyBannerTitle;
        private Text _newEnemyBannerName;
        private Text _newEnemyBannerDesc;
        private float _newEnemyBannerTimer;
        private float _newEnemyBannerDuration;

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
        private float _explosionFlashTimer;
        private float _detonationFlashTimer;
        private int _activeDetonationOverlayCount;
        private Vector3 _cameraBasePosition;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeIntensity;
        private int _critShakeHitsInWindow;
        private float _critShakeWindowTimer;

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

        public Sprite BookIconSprite
        {
            get
            {
                EnsureInitialized(_boardWidth, _boardHeight);
                return _proceduralSprites?.BookIcon;
            }
        }

        public Sprite GetEnemySprite(EnemyType enemyType)
        {
            EnsureInitialized(_boardWidth, _boardHeight);
            return _visualVisitor?.GetEnemySprite(enemyType);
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

            if (_explosionFlashTimer > 0f)
            {
                _explosionFlashTimer = Mathf.Max(0f, _explosionFlashTimer - Time.deltaTime);
            }

            UpdateDetonationOverlays();
            UpdateCameraShake(Time.deltaTime);
            UpdateNewEnemyBanner(Time.deltaTime);
            _worldPopupController?.Tick(Time.deltaTime, ResolveCamera());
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
                _visualVisitor = new EntityVisualVisitor(this);
                EnsureEventSystem();
                CreateHudCanvas();
                _isInitialized = true;
            }

            _worldPopupController?.SetBoardWidth(_boardWidth);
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

            _worldPopupController?.Clear();
            HideNewEnemyBanner();
            ResetCameraShake();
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
                        EntityVisual visual = entity.Accept(_visualVisitor);
                        if (visual.Sprite == null)
                        {
                            continue;
                        }

                        SpriteRenderer renderer = GetOrCreatePooledRenderer(_entityRendererPool, _entitiesRoot, "EntityRenderer", poolIndex++);
                        renderer.gameObject.SetActive(true);
                        renderer.sprite = visual.Sprite;
                        renderer.sortingOrder = GetSortingOrder(entity);
                        renderer.color = visual.Color;
                        renderer.flipX = visual.FlipX;
                        renderer.transform.position = new Vector3(x, y, 0f);
                        renderer.transform.localScale = visual.Scale;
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

            _worldPopupController?.SetCritLabel(
                WonkaUiFactory.TranslateOrFallback(_translate, "hud.crit", "¡CRÍTICO!"));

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
            if (value <= 0)
            {
                return;
            }

            EnsureInitialized(_boardWidth, _boardHeight);
            _worldPopupController?.SpawnCoinPopup(position, value, ResolveCamera());
        }

        public void ShowDamagePopup(GridPos position, int damage, bool isCritical)
        {
            if (damage <= 0)
            {
                return;
            }

            EnsureInitialized(_boardWidth, _boardHeight);
            _worldPopupController?.SpawnDamagePopup(position, damage, isCritical, ResolveCamera());

            if (isCritical)
            {
                TriggerCritCameraShake();
            }
        }

        public void ShowNewEnemyPopup(EnemyType enemyType, string enemyName, string description, float durationSeconds)
        {
            EnsureInitialized(_boardWidth, _boardHeight);
            EnsureNewEnemyBannerCreated();
            if (_newEnemyBannerRoot == null)
            {
                return;
            }

            Sprite sprite = _visualVisitor?.GetEnemySprite(enemyType);
            if (_newEnemyBannerIcon != null)
            {
                _newEnemyBannerIcon.sprite = sprite;
                _newEnemyBannerIcon.enabled = sprite != null;
            }

            if (_newEnemyBannerTitle != null)
            {
                _newEnemyBannerTitle.text = WonkaUiFactory.TranslateOrFallback(
                    _translate,
                    "game.new_enemy_title",
                    "¡NUEVO ENEMIGO!");
            }

            if (_newEnemyBannerName != null)
            {
                _newEnemyBannerName.text = enemyName ?? string.Empty;
            }

            if (_newEnemyBannerDesc != null)
            {
                _newEnemyBannerDesc.text = description ?? string.Empty;
            }

            _newEnemyBannerDuration = Mathf.Max(0.5f, durationSeconds);
            _newEnemyBannerTimer = _newEnemyBannerDuration;
            _newEnemyBannerCanvasGroup.alpha = 1f;
            _newEnemyBannerRoot.SetActive(true);
        }

        private void EnsureNewEnemyBannerCreated()
        {
            if (_newEnemyBannerRoot != null || _uiCanvas == null)
            {
                return;
            }

            var borderGo = new GameObject("NewEnemyBanner", typeof(RectTransform));
            var borderRect = borderGo.GetComponent<RectTransform>();
            borderRect.SetParent(_uiCanvas.transform, false);
            borderRect.anchorMin = new Vector2(0.20f, 0.56f);
            borderRect.anchorMax = new Vector2(0.80f, 0.84f);
            borderRect.offsetMin = Vector2.zero;
            borderRect.offsetMax = Vector2.zero;

            _newEnemyBannerCanvasGroup = borderGo.AddComponent<CanvasGroup>();
            _newEnemyBannerCanvasGroup.blocksRaycasts = false;
            _newEnemyBannerCanvasGroup.interactable = false;

            var cardGo = new GameObject("NewEnemyBannerCard", typeof(RectTransform));
            var cardRect = cardGo.GetComponent<RectTransform>();
            cardRect.SetParent(borderRect, false);
            cardRect.anchorMin = Vector2.zero;
            cardRect.anchorMax = Vector2.one;
            cardRect.offsetMin = Vector2.zero;
            cardRect.offsetMax = Vector2.zero;

            var cardImg = cardGo.AddComponent<Image>();
            cardImg.color = new Color(0.16f, 0.05f, 0.14f, 0.52f);
            cardImg.raycastTarget = false;

            const float borderThickness = 4f;
            CreateBannerBorderStrip("BorderTop", borderRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -borderThickness), Vector2.zero);
            CreateBannerBorderStrip("BorderBottom", borderRect, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, borderThickness));
            CreateBannerBorderStrip("BorderLeft", borderRect, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, borderThickness), new Vector2(borderThickness, -borderThickness));
            CreateBannerBorderStrip("BorderRight", borderRect, new Vector2(1f, 0f), Vector2.one, new Vector2(-borderThickness, borderThickness), new Vector2(0f, -borderThickness));

            var iconGo = new GameObject("EnemyIcon", typeof(RectTransform));
            var iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.SetParent(cardRect, false);
            iconRect.anchorMin = new Vector2(0.04f, 0.14f);
            iconRect.anchorMax = new Vector2(0.24f, 0.86f);
            iconRect.offsetMin = Vector2.zero;
            iconRect.offsetMax = Vector2.zero;
            _newEnemyBannerIcon = iconGo.AddComponent<Image>();
            _newEnemyBannerIcon.preserveAspect = true;
            _newEnemyBannerIcon.raycastTarget = false;

            _newEnemyBannerTitle = WonkaUiFactory.CreateText(
                "NewEnemyTitle",
                cardRect,
                _uiFont,
                "¡NUEVO ENEMIGO!",
                26,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.27f, 0.64f),
                new Vector2(0.96f, 0.92f));
            _newEnemyBannerTitle.raycastTarget = false;

            _newEnemyBannerName = WonkaUiFactory.CreateText(
                "NewEnemyName",
                cardRect,
                _uiFont,
                string.Empty,
                32,
                TextAnchor.MiddleLeft,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.27f, 0.36f),
                new Vector2(0.96f, 0.66f));
            _newEnemyBannerName.raycastTarget = false;

            _newEnemyBannerDesc = WonkaUiFactory.CreateText(
                "NewEnemyDesc",
                cardRect,
                _uiFont,
                string.Empty,
                20,
                TextAnchor.UpperLeft,
                WonkaUiFactory.MutedCreamColor,
                new Vector2(0.27f, 0.06f),
                new Vector2(0.96f, 0.36f));
            _newEnemyBannerDesc.raycastTarget = false;

            _newEnemyBannerRoot = borderGo;
            _newEnemyBannerRoot.SetActive(false);
        }

        private static void CreateBannerBorderStrip(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            var stripGo = new GameObject(name, typeof(RectTransform));
            var stripRect = stripGo.GetComponent<RectTransform>();
            stripRect.SetParent(parent, false);
            stripRect.anchorMin = anchorMin;
            stripRect.anchorMax = anchorMax;
            stripRect.offsetMin = offsetMin;
            stripRect.offsetMax = offsetMax;

            var img = stripGo.AddComponent<Image>();
            img.color = WonkaUiFactory.GoldAccentColor;
            img.raycastTarget = false;
        }

        private void UpdateNewEnemyBanner(float dt)
        {
            if (_newEnemyBannerRoot == null || !_newEnemyBannerRoot.activeSelf)
            {
                return;
            }

            _newEnemyBannerTimer -= dt;
            if (_newEnemyBannerTimer <= 0f)
            {
                HideNewEnemyBanner();
                return;
            }

            const float fadeWindow = 0.35f;
            if (_newEnemyBannerCanvasGroup != null)
            {
                _newEnemyBannerCanvasGroup.alpha = _newEnemyBannerTimer < fadeWindow
                    ? Mathf.Clamp01(_newEnemyBannerTimer / fadeWindow)
                    : 1f;
            }
        }

        private void HideNewEnemyBanner()
        {
            _newEnemyBannerTimer = 0f;
            if (_newEnemyBannerRoot != null)
            {
                _newEnemyBannerRoot.SetActive(false);
            }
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

        private Camera ResolveCamera()
        {
            return _mainCamera != null ? _mainCamera : Camera.main;
        }

        private void TriggerCritCameraShake()
        {
            if (_critShakeWindowTimer > 0f)
            {
                _critShakeHitsInWindow++;
            }
            else
            {
                _critShakeHitsInWindow = 1;
            }

            _critShakeWindowTimer = WorldPopupMath.BurstWindowSeconds;
            _shakeIntensity = WorldPopupMath.ComputeCritShakeIntensity(_critShakeHitsInWindow);
            _shakeDuration = WorldPopupMath.ComputeCritShakeDuration(_critShakeHitsInWindow);
            _shakeTimer = _shakeDuration;
        }

        private void UpdateCameraShake(float dt)
        {
            if (_critShakeWindowTimer > 0f)
            {
                _critShakeWindowTimer = Mathf.Max(0f, _critShakeWindowTimer - dt);
                if (_critShakeWindowTimer <= 0f)
                {
                    _critShakeHitsInWindow = 0;
                }
            }

            if (_shakeTimer <= 0f)
            {
                return;
            }

            _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
            if (_mainCamera == null)
            {
                return;
            }

            if (_shakeTimer <= 0f || _shakeDuration <= 0f)
            {
                _mainCamera.transform.position = _cameraBasePosition;
                _shakeDuration = 0f;
                _shakeIntensity = 0f;
                return;
            }

            float damping = _shakeTimer / _shakeDuration;
            Vector2 offset = UnityEngine.Random.insideUnitCircle * (_shakeIntensity * damping);
            _mainCamera.transform.position = _cameraBasePosition + new Vector3(offset.x, offset.y, 0f);
        }

        private void ResetCameraShake()
        {
            _shakeTimer = 0f;
            _shakeDuration = 0f;
            _shakeIntensity = 0f;
            _critShakeHitsInWindow = 0;
            _critShakeWindowTimer = 0f;

            if (_mainCamera != null)
            {
                _mainCamera.transform.position = _cameraBasePosition;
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

        private readonly struct EntityVisual
        {
            public Sprite Sprite { get; }
            public Color Color { get; }
            public Vector3 Scale { get; }
            public bool FlipX { get; }

            public EntityVisual(Sprite sprite, Color color, Vector3 scale, bool flipX = false)
            {
                Sprite = sprite;
                Color = color;
                Scale = scale;
                FlipX = flipX;
            }
        }

        private sealed class EntityVisualVisitor : IEntityVisitor<EntityVisual>
        {
            private readonly UnityGameView _owner;
            private readonly Dictionary<CoinType, Sprite> _customCoinSprites;
            private readonly Dictionary<EnemyType, Sprite> _customEnemySprites;

            public EntityVisualVisitor(UnityGameView owner)
            {
                _owner = owner;
                _customCoinSprites = new Dictionary<CoinType, Sprite>
                {
                    { CoinType.Bronze, owner.coinBronzeSprite },
                    { CoinType.Silver, owner.coinSilverSprite },
                    { CoinType.Gold, owner.coinGoldSprite },
                    { CoinType.GoldenTicket, owner.goldenTicketSprite }
                };
                _customEnemySprites = new Dictionary<EnemyType, Sprite>
                {
                    { EnemyType.Basic, owner.basicEnemySprite },
                    { EnemyType.Evasive, owner.evasiveEnemySprite },
                    { EnemyType.Greedy, owner.greedyEnemySprite },
                    { EnemyType.Tank, owner.tankEnemySprite },
                    { EnemyType.Ghost, owner.ghostEnemySprite },
                    { EnemyType.Fast, owner.fastEnemySprite },
                    { EnemyType.Mimic, owner.mimicEnemySprite },
                    { EnemyType.Immolator, owner.immolatorEnemySprite },
                    { EnemyType.ToothDecay, owner.toothDecayEnemySprite },
                    { EnemyType.Teleporter, owner.teleporterEnemySprite }
                };
            }

            public Sprite GetEnemySprite(EnemyType enemyType)
            {
                if (_customEnemySprites.TryGetValue(enemyType, out Sprite custom) && custom != null)
                {
                    return custom;
                }

                return _owner._proceduralSprites?.GetEnemySprite(enemyType);
            }

            public EntityVisual VisitPlayer(Player player)
            {
                Sprite sprite = _owner.playerSprite != null ? _owner.playerSprite : _owner._proceduralSprites?.Player;
                return new EntityVisual(sprite, Color.white, Vector3.one, flipX: player.Direction.x < 0);
            }

            public EntityVisual VisitExplosion(Explosion explosion)
            {
                Sprite sprite = _owner.explosionSprite != null ? _owner.explosionSprite : _owner._proceduralSprites?.Explosion;
                Color color = explosion.IsCritical ? new Color(1f, 0.94f, 0.25f, 1f) : Color.white;

                Vector3 scale = Vector3.one;
                if (explosion.IsCritical)
                {
                    scale = new Vector3(1.22f, 1.22f, 1f);
                }
                else if (_owner._explosionFlashTimer > 0f)
                {
                    float pulse = 1f + 0.14f * (_owner._explosionFlashTimer / GameBalanceConfig.ExplosionDuration);
                    scale = new Vector3(pulse, pulse, 1f);
                }

                return new EntityVisual(sprite, color, scale);
            }

            public EntityVisual VisitCoin(Coin coin)
            {
                Sprite sprite = _customCoinSprites.TryGetValue(coin.Type, out Sprite custom) && custom != null
                    ? custom
                    : _owner._proceduralSprites?.GetCoinSprite(coin.Type);
                Color color = coin.IsBrittle ? new Color(0.65f, 0.62f, 0.58f, 1f) : Color.white;
                return new EntityVisual(sprite, color, Vector3.one);
            }

            public EntityVisual VisitEnemy(Enemy enemy)
            {
                return new EntityVisual(GetEnemySprite(enemy.Type), Color.white, Vector3.one);
            }

            public EntityVisual VisitGhostEnemy(GhostEnemy ghost)
            {
                Color color = ghost.IsInvisible ? new Color(1f, 1f, 1f, 0.25f) : Color.white;
                return new EntityVisual(GetEnemySprite(ghost.Type), color, Vector3.one);
            }

            public EntityVisual VisitImmolatorEnemy(ImmolatorEnemy immolator)
            {
                Color color = Color.white;
                Vector3 scale = Vector3.one;
                if (immolator.DetonationTimeRemaining <= 1.5f)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);
                    color = Color.Lerp(Color.white, new Color(1f, 0.25f, 0.12f, 1f), pulse);
                    float pulseScale = 1f + 0.16f * pulse;
                    scale = new Vector3(pulseScale, pulseScale, 1f);
                }

                return new EntityVisual(GetEnemySprite(immolator.Type), color, scale);
            }

            public EntityVisual VisitTeleporterEnemy(TeleporterEnemy teleporter)
            {
                Color color = Color.white;
                Vector3 scale = Vector3.one;
                if (teleporter.TeleportAppearRemaining > 0f)
                {
                    float progress = 1f - Mathf.Clamp01(teleporter.TeleportAppearRemaining / TeleporterEnemy.TeleportAppearDuration);
                    float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * 36f);
                    float alpha = Mathf.Clamp01(Mathf.Lerp(0.18f, 1f, progress) * Mathf.Lerp(0.55f, 1f, blink));
                    float scaleValue = Mathf.Lerp(1.22f, 1f, progress);
                    color = new Color(0.82f + 0.18f * progress, 0.72f + 0.28f * progress, 1f, alpha);
                    scale = new Vector3(scaleValue, scaleValue, 1f);
                }

                return new EntityVisual(GetEnemySprite(teleporter.Type), color, scale);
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
            _cameraBasePosition = new Vector3((width - 1) * 0.5f, (height - 1) * 0.5f, -10f);
            _mainCamera.transform.position = _cameraBasePosition;
            _mainCamera.transform.rotation = Quaternion.identity;
            ResetCameraShake();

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

            var popupsGo = new GameObject("WorldPopupsRoot", typeof(RectTransform));
            _worldPopupsRoot = popupsGo.GetComponent<RectTransform>();
            _worldPopupsRoot.SetParent(hudRect, false);
            _worldPopupsRoot.anchorMin = Vector2.zero;
            _worldPopupsRoot.anchorMax = Vector2.one;
            _worldPopupsRoot.offsetMin = Vector2.zero;
            _worldPopupsRoot.offsetMax = Vector2.zero;

            _worldPopupController = new WorldPopupController(_worldPopupsRoot, _uiFont, _boardWidth);
            _worldPopupController.SetCritLabel(
                WonkaUiFactory.TranslateOrFallback(_translate, "hud.crit", "¡CRÍTICO!"));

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
