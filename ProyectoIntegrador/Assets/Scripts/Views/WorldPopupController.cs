using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Pooled, WebGL-safe world-space popup controller rendering normal damage, 2-line critical hits,
    /// and tiered coin pickup callouts directly over board positions.
    /// </summary>
    internal sealed class WorldPopupController
    {
        private const int InitialPoolSize = 8;
        private const float ClampPaddingX = 110f;
        private const float ClampPaddingY = 56f;
        private const float DefaultNormalDuration = 0.95f;
        private const float CritHeaderOffsetY = 26f;

        private static readonly Color NormalDamageColor = new Color(0.96f, 0.14f, 0.14f, 1f);
        private static readonly Color NormalOutlineColor = new Color(1f, 1f, 1f, 0.95f);

        private static readonly Color CritGoldColor = new Color(1f, 0.94f, 0.22f, 1f);
        private static readonly Color CritFireOrangeColor = new Color(1f, 0.50f, 0.08f, 1f);
        private static readonly Color CritHeaderCreamColor = new Color(1f, 0.97f, 0.62f, 1f);
        private static readonly Color CritDarkOutlineColor = new Color(0.12f, 0.02f, 0.09f, 1f);

        private static readonly Color BronzeCoinColor = new Color(0.92f, 0.64f, 0.34f, 1f);
        private static readonly Color BronzeOutlineColor = new Color(0.18f, 0.08f, 0.04f, 1f);
        private static readonly Color SilverCoinColor = new Color(0.90f, 0.95f, 1f, 1f);
        private static readonly Color SilverOutlineColor = new Color(0.10f, 0.14f, 0.22f, 1f);
        private static readonly Color GoldCoinColor = new Color(1f, 0.86f, 0.20f, 1f);
        private static readonly Color GoldOutlineColor = new Color(0.16f, 0.04f, 0.12f, 1f);
        private static readonly Color TicketShimmerLightColor = new Color(1f, 0.98f, 0.72f, 1f);
        private static readonly Color TicketShimmerGoldColor = new Color(1f, 0.82f, 0.14f, 1f);
        private static readonly Color TicketOutlineColor = new Color(0.14f, 0.02f, 0.10f, 1f);

        private static readonly Color SoftShadowColor = new Color(0.05f, 0.01f, 0.05f, 0.80f);

        private readonly List<PopupEntry> _pool = new List<PopupEntry>(InitialPoolSize);
        private readonly RectTransform _popupsRoot;
        private readonly Canvas _rootCanvas;
        private readonly Font _font;

        private int _boardWidth;
        private string _critLabel = "\u00a1CR\u00cdTICO!";
        private float _clock;

        private float _lastCritSpawnTime = -10f;
        private int _critBurstIndex;
        private int _lastCritSign;

        private float _lastCoinSpawnTime = -10f;
        private int _coinBurstIndex;
        private int _lastCoinSign;

        public WorldPopupController(RectTransform popupsRoot, Font font, int boardWidth)
        {
            _popupsRoot = popupsRoot;
            _rootCanvas = popupsRoot != null ? popupsRoot.GetComponentInParent<Canvas>() : null;
            _font = font;
            _boardWidth = Mathf.Max(1, boardWidth);

            if (_popupsRoot != null)
            {
                for (int i = 0; i < InitialPoolSize; i++)
                {
                    CreatePooledEntry();
                }
            }
        }

        public void SetBoardWidth(int boardWidth)
        {
            _boardWidth = Mathf.Max(1, boardWidth);
        }

        public void SetCritLabel(string localizedCritLabel)
        {
            if (string.IsNullOrWhiteSpace(localizedCritLabel))
            {
                return;
            }

            _critLabel = localizedCritLabel;
            for (int i = 0; i < _pool.Count; i++)
            {
                PopupEntry entry = _pool[i];
                if (entry.IsActive && entry.Kind == WorldPopupKind.CriticalDamage)
                {
                    entry.HeaderLabel.text = _critLabel;
                }
            }
        }

        public void SpawnDamagePopup(GridPos position, int damage, bool isCritical, Camera camera)
        {
            if (damage <= 0 || _popupsRoot == null)
            {
                return;
            }

            PopupEntry entry = AcquireEntry();
            entry.IsActive = true;
            entry.Elapsed = 0f;
            entry.GridPosition = position;

            if (isCritical)
            {
                if (_clock - _lastCritSpawnTime <= WorldPopupMath.BurstWindowSeconds)
                {
                    _critBurstIndex++;
                }
                else
                {
                    _critBurstIndex = 0;
                    _lastCritSign = 0;
                }

                PopupLaunchSpec spec = WorldPopupMath.ComputeCriticalLaunch(
                    position,
                    _boardWidth,
                    _critBurstIndex,
                    _lastCritSign,
                    Random.value,
                    Random.value,
                    Random.value);

                _lastCritSign = spec.DirectionSign;
                _lastCritSpawnTime = _clock;

                entry.Kind = WorldPopupKind.CriticalDamage;
                entry.Spec = spec;

                entry.HeaderLabel.gameObject.SetActive(true);
                entry.HeaderLabel.text = _critLabel;
                entry.HeaderLabel.fontSize = 22;
                ConfigureEffectDistances(entry.HeaderOutlineA, entry.HeaderOutlineB, entry.HeaderShadow, 2.2f, 3.5f);

                entry.MainLabel.text = damage.ToString();
                entry.MainLabel.fontSize = 42;
                ConfigureEffectDistances(entry.MainOutlineA, entry.MainOutlineB, entry.MainShadow, 2.5f, 4f);

                entry.Rect.SetAsLastSibling();
            }
            else
            {
                float jitterX = (Random.value * 2f - 1f) * 0.16f;
                entry.Kind = WorldPopupKind.NormalDamage;
                entry.Spec = new PopupLaunchSpec(
                    directionSign: 0,
                    tiltMagnitudeDeg: 0f,
                    initialOffsetX: jitterX,
                    initialOffsetY: 0.55f,
                    horizontalArc: 0f,
                    peakLift: 0.55f,
                    gravityDrop: 0.05f,
                    duration: DefaultNormalDuration);

                entry.HeaderLabel.gameObject.SetActive(false);

                entry.MainLabel.text = damage.ToString();
                entry.MainLabel.fontSize = 20;
                ConfigureEffectDistances(entry.MainOutlineA, entry.MainOutlineB, entry.MainShadow, 0.8f, 1.5f);
            }

            entry.Root.SetActive(true);
            ApplyVisuals(entry, camera);
        }

        public void SpawnCoinPopup(GridPos position, int value, Camera camera)
        {
            if (value <= 0 || _popupsRoot == null)
            {
                return;
            }

            CoinValueTier tier = CoinTierResolver.Resolve(value);

            if (_clock - _lastCoinSpawnTime <= WorldPopupMath.BurstWindowSeconds)
            {
                _coinBurstIndex++;
            }
            else
            {
                _coinBurstIndex = 0;
                _lastCoinSign = 0;
            }

            PopupLaunchSpec spec = WorldPopupMath.ComputeCoinLaunch(
                position,
                _boardWidth,
                tier,
                _coinBurstIndex,
                _lastCoinSign,
                Random.value,
                Random.value);

            _lastCoinSign = spec.DirectionSign;
            _lastCoinSpawnTime = _clock;

            PopupEntry entry = AcquireEntry();
            entry.IsActive = true;
            entry.Elapsed = 0f;
            entry.GridPosition = position;
            entry.Kind = WorldPopupKind.CoinPickup;
            entry.CoinTier = tier;
            entry.Spec = spec;

            entry.HeaderLabel.gameObject.SetActive(false);
            entry.MainLabel.text = $"+{WonkaUiFactory.CurrencySymbol}{value}";

            switch (tier)
            {
                case CoinValueTier.GoldenTicket:
                    entry.MainLabel.fontSize = 38;
                    ConfigureEffectDistances(entry.MainOutlineA, entry.MainOutlineB, entry.MainShadow, 2.5f, 4f);
                    entry.Rect.SetAsLastSibling();
                    break;

                case CoinValueTier.Gold:
                    entry.MainLabel.fontSize = 32;
                    ConfigureEffectDistances(entry.MainOutlineA, entry.MainOutlineB, entry.MainShadow, 2.1f, 3.2f);
                    entry.Rect.SetAsLastSibling();
                    break;

                case CoinValueTier.Silver:
                    entry.MainLabel.fontSize = 26;
                    ConfigureEffectDistances(entry.MainOutlineA, entry.MainOutlineB, entry.MainShadow, 1.7f, 2.5f);
                    break;

                default:
                    entry.MainLabel.fontSize = 22;
                    ConfigureEffectDistances(entry.MainOutlineA, entry.MainOutlineB, entry.MainShadow, 1.4f, 2f);
                    break;
            }

            entry.Root.SetActive(true);
            ApplyVisuals(entry, camera);
        }

        public void Tick(float dt, Camera camera)
        {
            if (dt > 0f)
            {
                _clock += dt;
            }

            if (_pool.Count == 0)
            {
                return;
            }

            float step = dt > 0f ? dt : 0f;
            for (int i = 0; i < _pool.Count; i++)
            {
                PopupEntry entry = _pool[i];
                if (!entry.IsActive)
                {
                    continue;
                }

                entry.Elapsed += step;
                if (entry.Elapsed >= entry.Spec.Duration)
                {
                    entry.IsActive = false;
                    entry.Root.SetActive(false);
                    continue;
                }

                ApplyVisuals(entry, camera);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                PopupEntry entry = _pool[i];
                entry.IsActive = false;
                if (entry.Root != null)
                {
                    entry.Root.SetActive(false);
                }
            }

            _clock = 0f;
            _lastCritSpawnTime = -10f;
            _critBurstIndex = 0;
            _lastCritSign = 0;
            _lastCoinSpawnTime = -10f;
            _coinBurstIndex = 0;
            _lastCoinSign = 0;
        }

        private PopupEntry AcquireEntry()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].IsActive)
                {
                    return _pool[i];
                }
            }

            return CreatePooledEntry();
        }

        private PopupEntry CreatePooledEntry()
        {
            var rootGo = new GameObject($"WorldPopup_{_pool.Count}", typeof(RectTransform));
            var rootRect = rootGo.GetComponent<RectTransform>();
            rootRect.SetParent(_popupsRoot, false);
            rootRect.anchorMin = new Vector2(0.5f, 0.5f);
            rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(260f, 110f);

            Text headerLabel = CreatePopupText(
                "HeaderLabel",
                rootRect,
                new Vector2(0f, CritHeaderOffsetY),
                new Vector2(240f, 40f),
                22,
                out Outline headerOutlineA,
                out Outline headerOutlineB,
                out Shadow headerShadow);
            headerLabel.gameObject.SetActive(false);

            Text mainLabel = CreatePopupText(
                "MainLabel",
                rootRect,
                Vector2.zero,
                new Vector2(260f, 70f),
                20,
                out Outline mainOutlineA,
                out Outline mainOutlineB,
                out Shadow mainShadow);

            var entry = new PopupEntry
            {
                Root = rootGo,
                Rect = rootRect,
                HeaderLabel = headerLabel,
                HeaderOutlineA = headerOutlineA,
                HeaderOutlineB = headerOutlineB,
                HeaderShadow = headerShadow,
                MainLabel = mainLabel,
                MainOutlineA = mainOutlineA,
                MainOutlineB = mainOutlineB,
                MainShadow = mainShadow
            };

            rootGo.SetActive(false);
            _pool.Add(entry);
            return entry;
        }

        private Text CreatePopupText(
            string name,
            RectTransform parent,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            int fontSize,
            out Outline outlineA,
            out Outline outlineB,
            out Shadow shadow)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;

            var label = go.AddComponent<Text>();
            label.font = _font;
            label.fontSize = fontSize;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;

            outlineA = go.AddComponent<Outline>();
            outlineA.useGraphicAlpha = false;

            outlineB = go.AddComponent<Outline>();
            outlineB.useGraphicAlpha = false;

            shadow = go.AddComponent<Shadow>();
            shadow.useGraphicAlpha = false;

            return label;
        }

        private void ApplyVisuals(PopupEntry entry, Camera camera)
        {
            float duration = entry.Spec.Duration > 0f ? entry.Spec.Duration : 1f;
            float t = Mathf.Clamp01(entry.Elapsed / duration);

            switch (entry.Kind)
            {
                case WorldPopupKind.CriticalDamage:
                    ApplyCriticalVisuals(entry, t, duration);
                    break;

                case WorldPopupKind.CoinPickup:
                    ApplyCoinVisuals(entry, t);
                    break;

                default:
                    ApplyNormalDamageVisuals(entry, t);
                    break;
            }

            UpdateAnchoredPosition(entry, t, camera);
        }

        private static void ApplyNormalDamageVisuals(PopupEntry entry, float t)
        {
            float alpha;
            if (t < 0.12f)
            {
                alpha = t / 0.12f;
            }
            else if (t < 0.72f)
            {
                alpha = 1f;
            }
            else
            {
                alpha = 1f - (t - 0.72f) / 0.28f;
            }

            float scale;
            if (t < 0.15f)
            {
                scale = Mathf.Lerp(0.65f, 1.08f, t / 0.15f);
            }
            else if (t < 0.28f)
            {
                scale = Mathf.Lerp(1.08f, 1f, (t - 0.15f) / 0.13f);
            }
            else if (t < 0.75f)
            {
                scale = 1f;
            }
            else
            {
                scale = Mathf.Lerp(1f, 0.90f, (t - 0.75f) / 0.25f);
            }

            entry.Rect.localRotation = Quaternion.identity;
            entry.Rect.localScale = new Vector3(scale, scale, 1f);

            entry.MainLabel.color = WithAlpha(NormalDamageColor, alpha);
            ApplyOutlineColors(
                entry.MainOutlineA,
                entry.MainOutlineB,
                entry.MainShadow,
                WithAlpha(NormalOutlineColor, alpha * 0.95f),
                WithAlpha(SoftShadowColor, alpha * 0.40f));
        }

        private static void ApplyCriticalVisuals(PopupEntry entry, float t, float duration)
        {
            float alpha;
            if (t < 0.04f)
            {
                alpha = t / 0.04f;
            }
            else if (t < 0.75f)
            {
                alpha = 1f;
            }
            else
            {
                alpha = 1f - (t - 0.75f) / 0.25f;
            }

            entry.Rect.localScale = WorldPopupMath.EvaluateCritScale(entry.Elapsed, duration);

            // Damped rotational kick (±6°) right at impact that quickly settles onto the launch angle.
            float wobbleDeg = Mathf.Exp(-entry.Elapsed * 9f) * Mathf.Sin(entry.Elapsed * 44f) * 6f;
            entry.Rect.localRotation = Quaternion.Euler(0f, 0f, entry.Spec.UnityZRotationDeg + wobbleDeg);

            Color mainColor;
            Color headerColor;
            if (entry.Elapsed < 0.09f)
            {
                float flashU = entry.Elapsed / 0.09f;
                mainColor = Color.Lerp(Color.white, CritGoldColor, flashU);
                headerColor = Color.Lerp(Color.white, CritHeaderCreamColor, flashU);
            }
            else
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin((entry.Elapsed - 0.09f) * 16f);
                mainColor = Color.Lerp(CritGoldColor, CritFireOrangeColor, pulse);
                headerColor = Color.Lerp(CritHeaderCreamColor, CritGoldColor, pulse * 0.65f);
            }

            Color outlineColor = WithAlpha(CritDarkOutlineColor, alpha);
            Color shadowColor = WithAlpha(SoftShadowColor, alpha * 0.85f);

            entry.HeaderLabel.color = WithAlpha(headerColor, alpha);
            ApplyOutlineColors(entry.HeaderOutlineA, entry.HeaderOutlineB, entry.HeaderShadow, outlineColor, shadowColor);

            entry.MainLabel.color = WithAlpha(mainColor, alpha);
            ApplyOutlineColors(entry.MainOutlineA, entry.MainOutlineB, entry.MainShadow, outlineColor, shadowColor);
        }

        private static void ApplyCoinVisuals(PopupEntry entry, float t)
        {
            float alpha;
            if (t < 0.06f)
            {
                alpha = t / 0.06f;
            }
            else if (t < 0.72f)
            {
                alpha = 1f;
            }
            else
            {
                alpha = 1f - (t - 0.72f) / 0.28f;
            }

            float scale = EvaluateCoinScale(entry.CoinTier, t);
            entry.Rect.localScale = new Vector3(scale, scale, 1f);

            float wobbleAmp = entry.CoinTier == CoinValueTier.GoldenTicket
                ? 4.5f
                : (entry.CoinTier == CoinValueTier.Gold ? 2.5f : 0f);
            float wobbleDeg = wobbleAmp > 0f
                ? Mathf.Exp(-entry.Elapsed * 8f) * Mathf.Sin(entry.Elapsed * 36f) * wobbleAmp
                : 0f;
            entry.Rect.localRotation = Quaternion.Euler(0f, 0f, entry.Spec.UnityZRotationDeg + wobbleDeg);

            Color fillColor;
            Color outlineColor;

            switch (entry.CoinTier)
            {
                case CoinValueTier.GoldenTicket:
                    if (entry.Elapsed < 0.12f)
                    {
                        fillColor = Color.Lerp(Color.white, TicketShimmerLightColor, entry.Elapsed / 0.12f);
                    }
                    else
                    {
                        float shimmer = 0.5f + 0.5f * Mathf.Sin((entry.Elapsed - 0.12f) * 18f);
                        fillColor = Color.Lerp(TicketShimmerLightColor, TicketShimmerGoldColor, shimmer);
                    }

                    outlineColor = TicketOutlineColor;
                    break;

                case CoinValueTier.Gold:
                    fillColor = entry.Elapsed < 0.10f
                        ? Color.Lerp(Color.white, GoldCoinColor, entry.Elapsed / 0.10f)
                        : GoldCoinColor;
                    outlineColor = GoldOutlineColor;
                    break;

                case CoinValueTier.Silver:
                    fillColor = SilverCoinColor;
                    outlineColor = SilverOutlineColor;
                    break;

                default:
                    fillColor = BronzeCoinColor;
                    outlineColor = BronzeOutlineColor;
                    break;
            }

            entry.MainLabel.color = WithAlpha(fillColor, alpha);
            ApplyOutlineColors(
                entry.MainOutlineA,
                entry.MainOutlineB,
                entry.MainShadow,
                WithAlpha(outlineColor, alpha),
                WithAlpha(SoftShadowColor, alpha * 0.75f));
        }

        private static float EvaluateCoinScale(CoinValueTier tier, float t)
        {
            if (tier == CoinValueTier.GoldenTicket)
            {
                if (t < 0.11f)
                {
                    float u = t / 0.11f;
                    return Mathf.Lerp(0.40f, 1.50f, 1f - (1f - u) * (1f - u));
                }

                if (t < 0.22f)
                {
                    return Mathf.Lerp(1.50f, 0.98f, (t - 0.11f) / 0.11f);
                }

                if (t < 0.30f)
                {
                    return Mathf.Lerp(0.98f, 1.12f, (t - 0.22f) / 0.08f);
                }

                if (t < 0.38f)
                {
                    return Mathf.Lerp(1.12f, 1.06f, (t - 0.30f) / 0.08f);
                }

                if (t < 0.74f)
                {
                    float holdU = (t - 0.38f) / 0.36f;
                    return 1.06f + Mathf.Sin(holdU * Mathf.PI * 4f) * 0.04f;
                }

                return Mathf.Lerp(1.06f, 0.84f, (t - 0.74f) / 0.26f);
            }

            float peakScale;
            float holdScale;
            switch (tier)
            {
                case CoinValueTier.Gold:
                    peakScale = 1.32f;
                    holdScale = 1.05f;
                    break;

                case CoinValueTier.Silver:
                    peakScale = 1.18f;
                    holdScale = 1.02f;
                    break;

                default:
                    peakScale = 1.10f;
                    holdScale = 1.00f;
                    break;
            }

            if (t < 0.13f)
            {
                float u = t / 0.13f;
                return Mathf.Lerp(0.48f, peakScale, 1f - (1f - u) * (1f - u));
            }

            if (t < 0.28f)
            {
                return Mathf.Lerp(peakScale, holdScale, (t - 0.13f) / 0.15f);
            }

            if (t < 0.74f)
            {
                return holdScale;
            }

            return Mathf.Lerp(holdScale, 0.86f, (t - 0.74f) / 0.26f);
        }

        private void UpdateAnchoredPosition(PopupEntry entry, float t, Camera camera)
        {
            if (_popupsRoot == null)
            {
                return;
            }

            Camera activeCam = camera != null ? camera : Camera.main;
            if (activeCam == null)
            {
                return;
            }

            Vector2 offset = WorldPopupMath.EvaluateArcOffset(entry.Spec, t);
            Vector3 worldPos = new Vector3(
                entry.GridPosition.x + offset.x,
                entry.GridPosition.y + offset.y,
                0f);
            Vector3 screenPos = activeCam.WorldToScreenPoint(worldPos);

            Camera uiCam = _rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _rootCanvas.worldCamera
                : null;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_popupsRoot, screenPos, uiCam, out Vector2 localPos))
            {
                entry.Rect.anchoredPosition = WorldPopupMath.ClampToRect(
                    localPos,
                    _popupsRoot.rect,
                    ClampPaddingX,
                    ClampPaddingY);
            }
        }

        private static void ConfigureEffectDistances(
            Outline outlineA,
            Outline outlineB,
            Shadow shadow,
            float outlinePx,
            float shadowDropPx)
        {
            outlineA.effectDistance = new Vector2(outlinePx, -outlinePx);
            outlineB.effectDistance = new Vector2(-outlinePx, outlinePx);
            shadow.effectDistance = new Vector2(0f, -shadowDropPx);
        }

        private static void ApplyOutlineColors(
            Outline outlineA,
            Outline outlineB,
            Shadow shadow,
            Color outlineColor,
            Color shadowColor)
        {
            outlineA.effectColor = outlineColor;
            outlineB.effectColor = outlineColor;
            shadow.effectColor = shadowColor;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
        }

        private sealed class PopupEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public Text HeaderLabel;
            public Outline HeaderOutlineA;
            public Outline HeaderOutlineB;
            public Shadow HeaderShadow;
            public Text MainLabel;
            public Outline MainOutlineA;
            public Outline MainOutlineB;
            public Shadow MainShadow;

            public WorldPopupKind Kind;
            public CoinValueTier CoinTier;
            public GridPos GridPosition;
            public PopupLaunchSpec Spec;
            public float Elapsed;
            public bool IsActive;
        }
    }
}
