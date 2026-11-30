using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Optional Inspector-assignable audio clip override library.
    /// Any unassigned category automatically falls back to clips discovered under
    /// Resources/Audio/SFX and Resources/Audio/Music by filename prefix.
    /// </summary>
    [CreateAssetMenu(fileName = "WonkaAudioLibrary", menuName = "Incremental Explosions/Wonka Audio Library")]
    public class WonkaAudioLibrary : ScriptableObject
    {
        [Serializable]
        public struct EnemyDeathAudioSet
        {
            public EnemyType EnemyType;
            public AudioClip[] Clips;
        }

        public const string SfxResourcesPath = "Audio/SFX";
        public const string MusicResourcesPath = "Audio/Music";

        public const string MenuMusicPrefix = "bgm_menu_";
        public const string GameplayMusicPrefix = "bgm_gameplay_";
        public const string ExplosionPrefix = "sfx_explosion_";
        public const string CritImpactPrefix = "sfx_crit_impact_";
        public const string EnemyDeathPrefixFormat = "sfx_enemy_{0}_";
        public const string ImmolatorDetonatePrefix = "sfx_immolator_detonate_";
        public const string CoinBronzePrefix = "sfx_coin_bronze_";
        public const string CoinSilverPrefix = "sfx_coin_silver_";
        public const string CoinGoldPrefix = "sfx_coin_gold_";
        public const string CoinGoldenTicketPrefix = "sfx_coin_ticket_";
        public const string CoinDestroyedPrefix = "sfx_coin_destroyed_";
        public const string StorePurchasePrefix = "sfx_store_buy_";
        public const string TaxPaidPrefix = "sfx_tax_paid";
        public const string TriviaCorrectPrefix = "sfx_trivia_correct";
        public const string TriviaWrongPrefix = "sfx_trivia_wrong";
        public const string BankruptcyPrefix = "sfx_gameover_bankrupt";
        public const string VictoryPrefix = "sfx_gameover_victory";
        public const string UiClickPrefix = "sfx_ui_click_";

        [Header("Music")]
        [SerializeField] private AudioClip menuMusic = null;
        [SerializeField] private AudioClip[] gameplayMusicTracks = null;

        [Header("Combat SFX")]
        [SerializeField] private AudioClip[] explosionClips = null;
        [SerializeField] private AudioClip[] critImpactClips = null;
        [SerializeField] private EnemyDeathAudioSet[] enemyDeathClips = null;
        [SerializeField] private AudioClip[] immolatorDetonationClips = null;

        [Header("Coins SFX")]
        [SerializeField] private AudioClip[] coinBronzeClips = null;
        [SerializeField] private AudioClip[] coinSilverClips = null;
        [SerializeField] private AudioClip[] coinGoldClips = null;
        [SerializeField] private AudioClip[] coinGoldenTicketClips = null;
        [SerializeField] private AudioClip[] coinDestroyedClips = null;

        [Header("Progression, Economy & UI SFX")]
        [SerializeField] private AudioClip[] storePurchaseClips = null;
        [SerializeField] private AudioClip taxPaidClip = null;
        [SerializeField] private AudioClip triviaCorrectClip = null;
        [SerializeField] private AudioClip triviaWrongClip = null;
        [SerializeField] private AudioClip bankruptcyClip = null;
        [SerializeField] private AudioClip victoryClip = null;
        [SerializeField] private AudioClip[] uiClickClips = null;

        public AudioClip MenuMusic => menuMusic;

        public AudioClip[] GetGameplayMusicTracks() => FilterValid(gameplayMusicTracks);
        public AudioClip[] GetExplosionClips() => FilterValid(explosionClips);
        public AudioClip[] GetCritImpactClips() => FilterValid(critImpactClips);
        public AudioClip[] GetImmolatorDetonationClips() => FilterValid(immolatorDetonationClips);
        public AudioClip[] GetCoinDestroyedClips() => FilterValid(coinDestroyedClips);
        public AudioClip[] GetStorePurchaseClips() => FilterValid(storePurchaseClips);
        public AudioClip[] GetTaxPaidClips() => SingleOrEmpty(taxPaidClip);
        public AudioClip[] GetTriviaCorrectClips() => SingleOrEmpty(triviaCorrectClip);
        public AudioClip[] GetTriviaWrongClips() => SingleOrEmpty(triviaWrongClip);
        public AudioClip[] GetBankruptcyClips() => SingleOrEmpty(bankruptcyClip);
        public AudioClip[] GetVictoryClips() => SingleOrEmpty(victoryClip);
        public AudioClip[] GetUiClickClips() => FilterValid(uiClickClips);

        public AudioClip[] GetEnemyDeathClips(EnemyType enemyType)
        {
            if (enemyDeathClips == null)
            {
                return Array.Empty<AudioClip>();
            }

            for (int i = 0; i < enemyDeathClips.Length; i++)
            {
                if (enemyDeathClips[i].EnemyType == enemyType)
                {
                    AudioClip[] valid = FilterValid(enemyDeathClips[i].Clips);
                    if (valid.Length > 0)
                    {
                        return valid;
                    }
                }
            }

            return Array.Empty<AudioClip>();
        }

        public AudioClip[] GetCoinClips(CoinValueTier tier)
        {
            return FilterValid(CoinAudioTierProfile.For(tier).SelectRawClips(this));
        }

        public static string GetEnemyDeathPrefix(EnemyType enemyType)
        {
            return string.Format(EnemyDeathPrefixFormat, enemyType.ToString().ToLowerInvariant());
        }

        public static string GetCoinTierPrefix(CoinValueTier tier)
        {
            return CoinAudioTierProfile.For(tier).ResourcePrefix;
        }

        public static float ResolveCoinPickupPitch(CoinValueTier tier, float comboPitch)
        {
            return CoinAudioTierProfile.For(tier).ResolvePitch(comboPitch);
        }

        internal abstract class CoinAudioTierProfile
        {
            private static readonly Dictionary<CoinValueTier, CoinAudioTierProfile> Registry =
                new Dictionary<CoinValueTier, CoinAudioTierProfile>
                {
                    [CoinValueTier.Bronze] = new BronzeCoinAudioProfile(),
                    [CoinValueTier.Silver] = new SilverCoinAudioProfile(),
                    [CoinValueTier.Gold] = new GoldCoinAudioProfile(),
                    [CoinValueTier.GoldenTicket] = new GoldenTicketCoinAudioProfile()
                };

            public static CoinAudioTierProfile For(CoinValueTier tier)
            {
                return Registry.TryGetValue(tier, out CoinAudioTierProfile profile)
                    ? profile
                    : Registry[CoinValueTier.Bronze];
            }

            public abstract string ResourcePrefix { get; }
            public abstract AudioClip[] SelectRawClips(WonkaAudioLibrary library);
            public virtual float ResolvePitch(float comboPitch) => comboPitch;
        }

        private sealed class BronzeCoinAudioProfile : CoinAudioTierProfile
        {
            public override string ResourcePrefix => CoinBronzePrefix;
            public override AudioClip[] SelectRawClips(WonkaAudioLibrary library) => library.coinBronzeClips;
        }

        private sealed class SilverCoinAudioProfile : CoinAudioTierProfile
        {
            public override string ResourcePrefix => CoinSilverPrefix;
            public override AudioClip[] SelectRawClips(WonkaAudioLibrary library) => library.coinSilverClips;
        }

        private sealed class GoldCoinAudioProfile : CoinAudioTierProfile
        {
            public override string ResourcePrefix => CoinGoldPrefix;
            public override AudioClip[] SelectRawClips(WonkaAudioLibrary library) => library.coinGoldClips;
        }

        private sealed class GoldenTicketCoinAudioProfile : CoinAudioTierProfile
        {
            public override string ResourcePrefix => CoinGoldenTicketPrefix;
            public override AudioClip[] SelectRawClips(WonkaAudioLibrary library) => library.coinGoldenTicketClips;
            public override float ResolvePitch(float comboPitch) =>
                Mathf.Clamp(1.0f + (comboPitch - 1.0f) * 0.15f, 0.97f, 1.03f);
        }

        public static AudioClip[] FilterByPrefix(AudioClip[] source, string prefix)
        {
            if (source == null || source.Length == 0 || string.IsNullOrEmpty(prefix))
            {
                return Array.Empty<AudioClip>();
            }

            List<AudioClip> matches = null;
            for (int i = 0; i < source.Length; i++)
            {
                AudioClip clip = source[i];
                if (clip != null && clip.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    if (matches == null)
                    {
                        matches = new List<AudioClip>();
                    }

                    matches.Add(clip);
                }
            }

            return matches != null ? matches.ToArray() : Array.Empty<AudioClip>();
        }

        public static AudioClip[] FilterExcludingPrefix(AudioClip[] source, string excludedPrefix)
        {
            if (source == null || source.Length == 0)
            {
                return Array.Empty<AudioClip>();
            }

            List<AudioClip> matches = null;
            for (int i = 0; i < source.Length; i++)
            {
                AudioClip clip = source[i];
                if (clip == null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(excludedPrefix)
                    && clip.name.StartsWith(excludedPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (matches == null)
                {
                    matches = new List<AudioClip>();
                }

                matches.Add(clip);
            }

            return matches != null ? matches.ToArray() : Array.Empty<AudioClip>();
        }

        public static AudioClip[] FilterValid(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
            {
                return Array.Empty<AudioClip>();
            }

            int validCount = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null)
                {
                    validCount++;
                }
            }

            if (validCount == 0)
            {
                return Array.Empty<AudioClip>();
            }

            if (validCount == clips.Length)
            {
                return clips;
            }

            AudioClip[] result = new AudioClip[validCount];
            int idx = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null)
                {
                    result[idx++] = clips[i];
                }
            }

            return result;
        }

        private static AudioClip[] SingleOrEmpty(AudioClip clip)
        {
            return clip != null ? new[] { clip } : Array.Empty<AudioClip>();
        }
    }
}
