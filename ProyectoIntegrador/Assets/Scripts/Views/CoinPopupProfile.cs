using System.Collections.Generic;
using IncrementalExplosions.Services;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Polymorphic visual and launch profile for a coin pickup popup tier.
    /// Eliminates <see cref="CoinValueTier"/> switch/if chains in <see cref="WorldPopupMath"/> and <see cref="WorldPopupController"/>.
    /// </summary>
    public abstract class CoinPopupProfile
    {
        private static readonly Dictionary<CoinValueTier, CoinPopupProfile> Registry =
            new Dictionary<CoinValueTier, CoinPopupProfile>
            {
                [CoinValueTier.Bronze] = BronzeCoinPopupProfile.Instance,
                [CoinValueTier.Silver] = SilverCoinPopupProfile.Instance,
                [CoinValueTier.Gold] = GoldCoinPopupProfile.Instance,
                [CoinValueTier.GoldenTicket] = GoldenTicketCoinPopupProfile.Instance
            };

        public static CoinPopupProfile For(CoinValueTier tier)
        {
            return Registry.TryGetValue(tier, out CoinPopupProfile profile)
                ? profile
                : BronzeCoinPopupProfile.Instance;
        }

        public abstract CoinValueTier Tier { get; }
        public abstract float MinAngle { get; }
        public abstract float MaxAngle { get; }
        public abstract float HorizontalArc { get; }
        public abstract float PeakLift { get; }
        public abstract float GravityDrop { get; }
        public abstract float Duration { get; }

        public abstract int FontSize { get; }
        public abstract float OutlineDistance { get; }
        public abstract float ShadowDistance { get; }
        public virtual bool BringToFront => false;
        public virtual float WobbleAmplitude => 0f;
        public abstract Color OutlineColor { get; }
        public abstract Color EvaluateFillColor(float elapsed);

        protected virtual float PeakScale => 1.10f;
        protected virtual float HoldScale => 1.00f;

        public virtual float EvaluateScale(float t)
        {
            if (t < 0.13f)
            {
                float u = t / 0.13f;
                return Mathf.Lerp(0.48f, PeakScale, 1f - (1f - u) * (1f - u));
            }

            if (t < 0.28f)
            {
                return Mathf.Lerp(PeakScale, HoldScale, (t - 0.13f) / 0.15f);
            }

            if (t < 0.74f)
            {
                return HoldScale;
            }

            return Mathf.Lerp(HoldScale, 0.86f, (t - 0.74f) / 0.26f);
        }
    }

    public sealed class BronzeCoinPopupProfile : CoinPopupProfile
    {
        public static readonly BronzeCoinPopupProfile Instance = new BronzeCoinPopupProfile();

        private static readonly Color FillColor = new Color(0.92f, 0.64f, 0.34f, 1f);
        private static readonly Color Outline = new Color(0.18f, 0.08f, 0.04f, 1f);

        public override CoinValueTier Tier => CoinValueTier.Bronze;
        public override float MinAngle => 18f;
        public override float MaxAngle => 28f;
        public override float HorizontalArc => 0.45f;
        public override float PeakLift => 0.85f;
        public override float GravityDrop => 0.30f;
        public override float Duration => 0.90f;

        public override int FontSize => 22;
        public override float OutlineDistance => 1.4f;
        public override float ShadowDistance => 2f;
        public override Color OutlineColor => Outline;
        public override Color EvaluateFillColor(float elapsed) => FillColor;
    }

    public sealed class SilverCoinPopupProfile : CoinPopupProfile
    {
        public static readonly SilverCoinPopupProfile Instance = new SilverCoinPopupProfile();

        private static readonly Color FillColor = new Color(0.90f, 0.95f, 1f, 1f);
        private static readonly Color Outline = new Color(0.10f, 0.14f, 0.22f, 1f);

        public override CoinValueTier Tier => CoinValueTier.Silver;
        public override float MinAngle => 24f;
        public override float MaxAngle => 34f;
        public override float HorizontalArc => 0.58f;
        public override float PeakLift => 0.98f;
        public override float GravityDrop => 0.34f;
        public override float Duration => 1.00f;

        public override int FontSize => 26;
        public override float OutlineDistance => 1.7f;
        public override float ShadowDistance => 2.5f;
        public override Color OutlineColor => Outline;
        public override Color EvaluateFillColor(float elapsed) => FillColor;
        protected override float PeakScale => 1.18f;
        protected override float HoldScale => 1.02f;
    }

    public sealed class GoldCoinPopupProfile : CoinPopupProfile
    {
        public static readonly GoldCoinPopupProfile Instance = new GoldCoinPopupProfile();

        private static readonly Color FillColor = new Color(1f, 0.86f, 0.20f, 1f);
        private static readonly Color Outline = new Color(0.16f, 0.04f, 0.12f, 1f);

        public override CoinValueTier Tier => CoinValueTier.Gold;
        public override float MinAngle => 28f;
        public override float MaxAngle => 40f;
        public override float HorizontalArc => 0.72f;
        public override float PeakLift => 1.12f;
        public override float GravityDrop => 0.38f;
        public override float Duration => 1.15f;

        public override int FontSize => 32;
        public override float OutlineDistance => 2.1f;
        public override float ShadowDistance => 3.2f;
        public override bool BringToFront => true;
        public override float WobbleAmplitude => 2.5f;
        public override Color OutlineColor => Outline;

        public override Color EvaluateFillColor(float elapsed)
        {
            return elapsed < 0.10f
                ? Color.Lerp(Color.white, FillColor, elapsed / 0.10f)
                : FillColor;
        }

        protected override float PeakScale => 1.32f;
        protected override float HoldScale => 1.05f;
    }

    public sealed class GoldenTicketCoinPopupProfile : CoinPopupProfile
    {
        public static readonly GoldenTicketCoinPopupProfile Instance = new GoldenTicketCoinPopupProfile();

        private static readonly Color ShimmerLightColor = new Color(1f, 0.98f, 0.72f, 1f);
        private static readonly Color ShimmerGoldColor = new Color(1f, 0.82f, 0.14f, 1f);
        private static readonly Color Outline = new Color(0.14f, 0.02f, 0.10f, 1f);

        public override CoinValueTier Tier => CoinValueTier.GoldenTicket;
        public override float MinAngle => 30f;
        public override float MaxAngle => 42f;
        public override float HorizontalArc => 0.88f;
        public override float PeakLift => 1.30f;
        public override float GravityDrop => 0.42f;
        public override float Duration => 1.35f;

        public override int FontSize => 38;
        public override float OutlineDistance => 2.5f;
        public override float ShadowDistance => 4f;
        public override bool BringToFront => true;
        public override float WobbleAmplitude => 4.5f;
        public override Color OutlineColor => Outline;

        public override Color EvaluateFillColor(float elapsed)
        {
            if (elapsed < 0.12f)
            {
                return Color.Lerp(Color.white, ShimmerLightColor, elapsed / 0.12f);
            }

            float shimmer = 0.5f + 0.5f * Mathf.Sin((elapsed - 0.12f) * 18f);
            return Color.Lerp(ShimmerLightColor, ShimmerGoldColor, shimmer);
        }

        public override float EvaluateScale(float t)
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
    }
}
