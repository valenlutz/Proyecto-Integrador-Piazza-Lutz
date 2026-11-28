using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Visual categories supported by <see cref="WorldPopupController"/>.
    /// </summary>
    public enum WorldPopupKind
    {
        NormalDamage,
        CriticalDamage,
        CoinPickup
    }

    /// <summary>
    /// Immutable ballistic trajectory and tilt parameters for a spawned world-space popup.
    /// </summary>
    public readonly struct PopupLaunchSpec
    {
        public int DirectionSign { get; }
        public float TiltMagnitudeDeg { get; }

        /// <summary>
        /// Unity UI Z rotation matching the launch direction:
        /// positive DirectionSign (up-right) tilts clockwise (-deg);
        /// negative DirectionSign (up-left) tilts counter-clockwise (+deg).
        /// </summary>
        public float UnityZRotationDeg => -DirectionSign * TiltMagnitudeDeg;

        public float InitialOffsetX { get; }
        public float InitialOffsetY { get; }
        public float HorizontalArc { get; }
        public float PeakLift { get; }
        public float GravityDrop { get; }
        public float Duration { get; }

        public PopupLaunchSpec(
            int directionSign,
            float tiltMagnitudeDeg,
            float initialOffsetX,
            float initialOffsetY,
            float horizontalArc,
            float peakLift,
            float gravityDrop,
            float duration)
        {
            DirectionSign = directionSign;
            TiltMagnitudeDeg = tiltMagnitudeDeg;
            InitialOffsetX = initialOffsetX;
            InitialOffsetY = initialOffsetY;
            HorizontalArc = horizontalArc;
            PeakLift = peakLift;
            GravityDrop = gravityDrop;
            Duration = duration;
        }
    }

    /// <summary>
    /// Pure deterministic math helpers for world-space damage, critical, and coin popups.
    /// </summary>
    public static class WorldPopupMath
    {
        public const float BurstWindowSeconds = 0.08f;

        /// <summary>
        /// Resolves the horizontal launch direction (+1 right, -1 left), biasing inward near board edges
        /// and alternating sides across simultaneous hits in a burst.
        /// </summary>
        public static int ResolveLaunchSign(
            int gridX,
            int boardWidth,
            int burstIndex,
            int previousSign,
            float unitRandom)
        {
            if (gridX <= 1)
            {
                return 1;
            }

            if (boardWidth > 0 && gridX >= boardWidth - 2)
            {
                return -1;
            }

            if (burstIndex > 0 && previousSign != 0)
            {
                return -previousSign;
            }

            return unitRandom < 0.5f ? -1 : 1;
        }

        /// <summary>
        /// Computes angled ballistic launch parameters for a critical hit popup.
        /// Tilt spans [28, 43] degrees (centered around [30, 40] degrees) with progressive burst staggering.
        /// </summary>
        public static PopupLaunchSpec ComputeCriticalLaunch(
            GridPos pos,
            int boardWidth,
            int burstIndex,
            int previousSign,
            float signRandom,
            float angleRandom,
            float jitterRandom)
        {
            int dirSign = ResolveLaunchSign(pos.x, boardWidth, burstIndex, previousSign, signRandom);
            int safeBurst = Mathf.Max(0, burstIndex);
            float clampedAngle = Mathf.Clamp01(angleRandom);
            float clampedJitter = Mathf.Clamp01(jitterRandom);

            float baseTilt = Mathf.Lerp(30f, 40f, clampedAngle);
            float tiltVariation = Mathf.Lerp(-2f, 3f, clampedJitter);
            float tiltDeg = Mathf.Clamp(baseTilt + tiltVariation, 28f, 43f);

            float initialOffsetX = dirSign * (0.20f + 0.08f * (safeBurst % 3));
            float initialOffsetY = 0.55f + 0.22f * (safeBurst / 2);
            float horizontalArc = 0.85f + clampedJitter * 0.25f;

            return new PopupLaunchSpec(
                dirSign,
                tiltDeg,
                initialOffsetX,
                initialOffsetY,
                horizontalArc,
                peakLift: 1.25f,
                gravityDrop: 0.45f,
                duration: 1.25f);
        }

        /// <summary>
        /// Computes tier-scaled ballistic launch parameters for a coin pickup popup.
        /// </summary>
        public static PopupLaunchSpec ComputeCoinLaunch(
            GridPos pos,
            int boardWidth,
            CoinValueTier tier,
            int burstIndex,
            int previousSign,
            float signRandom,
            float angleRandom)
        {
            int dirSign = ResolveLaunchSign(pos.x, boardWidth, burstIndex, previousSign, signRandom);
            int safeBurst = Mathf.Max(0, burstIndex);
            float clampedAngle = Mathf.Clamp01(angleRandom);

            float minAngle;
            float maxAngle;
            float horizontalArc;
            float peakLift;
            float gravityDrop;
            float duration;

            switch (tier)
            {
                case CoinValueTier.GoldenTicket:
                    minAngle = 30f;
                    maxAngle = 42f;
                    horizontalArc = 0.88f;
                    peakLift = 1.30f;
                    gravityDrop = 0.42f;
                    duration = 1.35f;
                    break;

                case CoinValueTier.Gold:
                    minAngle = 28f;
                    maxAngle = 40f;
                    horizontalArc = 0.72f;
                    peakLift = 1.12f;
                    gravityDrop = 0.38f;
                    duration = 1.15f;
                    break;

                case CoinValueTier.Silver:
                    minAngle = 24f;
                    maxAngle = 34f;
                    horizontalArc = 0.58f;
                    peakLift = 0.98f;
                    gravityDrop = 0.34f;
                    duration = 1.00f;
                    break;

                default:
                    minAngle = 18f;
                    maxAngle = 28f;
                    horizontalArc = 0.45f;
                    peakLift = 0.85f;
                    gravityDrop = 0.30f;
                    duration = 0.90f;
                    break;
            }

            float tiltDeg = Mathf.Lerp(minAngle, maxAngle, clampedAngle);
            float initialOffsetX = dirSign * (0.14f + 0.06f * (safeBurst % 3));
            float initialOffsetY = 0.45f + 0.18f * (safeBurst / 2);

            return new PopupLaunchSpec(
                dirSign,
                tiltDeg,
                initialOffsetX,
                initialOffsetY,
                horizontalArc,
                peakLift,
                gravityDrop,
                duration);
        }

        /// <summary>
        /// Evaluates world-space offset along the ballistic popup arc using EaseOutCubic horizontally
        /// and EaseOutQuad minus quadratic gravity vertically.
        /// </summary>
        public static Vector2 EvaluateArcOffset(PopupLaunchSpec spec, float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            float inv = 1f - t;
            float easeOutCubic = 1f - inv * inv * inv;
            float easeOutQuad = 1f - inv * inv;

            float x = spec.InitialOffsetX + spec.DirectionSign * spec.HorizontalArc * easeOutCubic;
            float y = spec.InitialOffsetY + spec.PeakLift * easeOutQuad - spec.GravityDrop * t * t;
            return new Vector2(x, y);
        }

        /// <summary>
        /// Evaluates aggressive elastic squash/stretch scale for critical hit popups:
        /// punch-in to (1.62, 1.48) -> settle 0.96 -> 1.12 -> 1.05 -> subtle power pulse -> exit to 0.82.
        /// </summary>
        public static Vector3 EvaluateCritScale(float elapsed, float duration)
        {
            if (duration <= 0f)
            {
                return Vector3.one;
            }

            float t = Mathf.Clamp01(elapsed / duration);

            if (t <= 0.09f)
            {
                float u = t / 0.09f;
                float ease = 1f - (1f - u) * (1f - u);
                float sx = Mathf.Lerp(0.35f, 1.62f, ease);
                float sy = Mathf.Lerp(0.35f, 1.48f, ease);
                return new Vector3(sx, sy, 1f);
            }

            if (t <= 0.18f)
            {
                float u = (t - 0.09f) / 0.09f;
                float sx = Mathf.Lerp(1.62f, 0.96f, u);
                float sy = Mathf.Lerp(1.48f, 0.96f, u);
                return new Vector3(sx, sy, 1f);
            }

            if (t <= 0.27f)
            {
                float u = (t - 0.18f) / 0.09f;
                float s = Mathf.Lerp(0.96f, 1.12f, u);
                return new Vector3(s, s, 1f);
            }

            if (t <= 0.36f)
            {
                float u = (t - 0.27f) / 0.09f;
                float s = Mathf.Lerp(1.12f, 1.05f, u);
                return new Vector3(s, s, 1f);
            }

            if (t <= 0.74f)
            {
                float holdU = (t - 0.36f) / 0.38f;
                float pulse = Mathf.Sin(holdU * Mathf.PI * 3f) * 0.035f;
                float s = 1.05f + pulse;
                return new Vector3(s, s, 1f);
            }

            float exitU = (t - 0.74f) / 0.26f;
            float exitScale = Mathf.Lerp(1.05f, 0.82f, exitU);
            return new Vector3(exitScale, exitScale, 1f);
        }

        /// <summary>
        /// Computes capped micro screen-shake intensity for simultaneous critical hits.
        /// </summary>
        public static float ComputeCritShakeIntensity(int simultaneousCritCount)
        {
            if (simultaneousCritCount <= 0)
            {
                return 0f;
            }

            return Mathf.Min(0.32f, 0.14f + 0.045f * Mathf.Max(0, simultaneousCritCount - 1));
        }

        /// <summary>
        /// Computes capped micro screen-shake duration for simultaneous critical hits.
        /// </summary>
        public static float ComputeCritShakeDuration(int simultaneousCritCount)
        {
            if (simultaneousCritCount <= 0)
            {
                return 0f;
            }

            return Mathf.Min(0.20f, 0.14f + 0.015f * Mathf.Max(0, simultaneousCritCount - 1));
        }

        /// <summary>
        /// Clamps a local UI point inside a container rect with safe padding, centering on either axis
        /// when the container is smaller than twice the requested padding.
        /// </summary>
        public static Vector2 ClampToRect(Vector2 localPos, Rect containerRect, float paddingX, float paddingY)
        {
            float safePadX = Mathf.Max(0f, paddingX);
            float safePadY = Mathf.Max(0f, paddingY);
            float minX = containerRect.xMin + safePadX;
            float maxX = containerRect.xMax - safePadX;
            float minY = containerRect.yMin + safePadY;
            float maxY = containerRect.yMax - safePadY;

            float x = minX <= maxX ? Mathf.Clamp(localPos.x, minX, maxX) : containerRect.center.x;
            float y = minY <= maxY ? Mathf.Clamp(localPos.y, minY, maxY) : containerRect.center.y;
            return new Vector2(x, y);
        }
    }
}
