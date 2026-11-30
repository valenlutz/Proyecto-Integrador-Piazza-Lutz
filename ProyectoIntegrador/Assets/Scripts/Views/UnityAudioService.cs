using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// WebGL-safe runtime audio engine implementing <see cref="IAudioService"/>.
    /// Provides dual-channel BGM crossfading with ShuffleBag anti-fatigue rotation,
    /// smooth modal/pause ducking, a 10-voice 2D SFX pool with anti-clipping polyphony control,
    /// and automatic WebGL first-gesture autoplay unlocking.
    /// </summary>
    public class UnityAudioService : MonoBehaviour, IAudioService
    {
        private const int SfxPoolSize = 10;
        private const float DefaultMusicVolume = 0.65f;
        private const float DefaultSfxVolume = 0.85f;
        private const float GameplayCrossfadeSeconds = 2.5f;
        private const float MenuCrossfadeSeconds = 1.8f;
        private const float GameOverFadeOutSeconds = 0.6f;
        private const float DuckedVolumeMultiplier = 0.35f;
        private const float DuckTransitionSeconds = 0.35f;
        private const float DuckTransitionSpeed = (1.0f - DuckedVolumeMultiplier) / DuckTransitionSeconds;

        private const float EnemyKillPolyphonyWindowSeconds = 0.06f;
        private const int MaxEnemyKillVoicesPerWindow = 3;
        private const float EnemyKillStaggerSeconds = 0.025f;
        private const float CritChimeStaggerSeconds = 0.035f;

        private sealed class ClipGroup
        {
            private readonly AudioClip[] _clips;
            private readonly ShuffleBagSelector _selector;

            public bool HasClips => _clips.Length > 0;

            public ClipGroup(AudioClip[] clips, System.Random rng)
            {
                _clips = clips != null && clips.Length > 0 ? clips : Array.Empty<AudioClip>();
                _selector = new ShuffleBagSelector(_clips.Length, rng);
            }

            public AudioClip Next()
            {
                if (_clips.Length == 0)
                {
                    return null;
                }

                int index = _selector.NextIndex();
                return index >= 0 && index < _clips.Length ? _clips[index] : null;
            }
        }

        [SerializeField] private WonkaAudioLibrary defaultLibrary = null;

        private readonly System.Random _rng = new System.Random();
        private readonly CoinComboTracker _coinComboTracker = new CoinComboTracker();
        private readonly Dictionary<EnemyType, ClipGroup> _enemyDeathGroups = new Dictionary<EnemyType, ClipGroup>();
        private readonly Dictionary<CoinValueTier, ClipGroup> _coinPickupGroups = new Dictionary<CoinValueTier, ClipGroup>();

        private IAudioPreferencesStorage _preferencesStorage;
        private WonkaAudioLibrary _library;
        private bool _initialized;

        // Dual BGM crossfade state (channel 0 = _bgmA, channel 1 = _bgmB).
        private readonly AudioSource[] _bgmChannels = new AudioSource[2];
        private readonly float[] _channelWeights = new float[2];
        private readonly float[] _channelStartWeights = new float[2];
        private readonly float[] _channelTargetWeights = new float[2];
        private int _activeBgmChannel;
        private float _fadeDuration;
        private float _fadeElapsed;

        private static readonly Dictionary<MusicContext, IMusicContextState> MusicContextStates =
            new Dictionary<MusicContext, IMusicContextState>
            {
                [MusicContext.Menu] = new MenuMusicState(),
                [MusicContext.Gameplay] = new GameplayMusicState(),
                [MusicContext.GameOver] = new SilentMusicState(MusicContext.GameOver),
                [MusicContext.None] = new SilentMusicState(MusicContext.None)
            };

        private AudioClip _menuMusicClip;
        private ClipGroup _gameplayMusicGroup;
        private IMusicContextState _currentMusicState = MusicContextStates[MusicContext.None];
        private MusicContext _currentMusicContext = MusicContext.None;
        private MusicContext _pendingMusicContext = MusicContext.None;
        private bool _hasPendingMusicContext;
        private bool _isMusicDucked;
        private float _duckFactor = 1.0f;

#if UNITY_WEBGL && !UNITY_EDITOR
        private bool _audioUnlocked;
#else
        private bool _audioUnlocked = true;
#endif

        // 10-voice 2D SFX pool.
        private readonly AudioSource[] _sfxPool = new AudioSource[SfxPoolSize];
        private readonly float[] _sfxBusyUntil = new float[SfxPoolSize];
        private int _sfxPoolCursor;

        private ClipGroup _explosionGroup;
        private ClipGroup _critImpactGroup;
        private ClipGroup _immolatorDetonationGroup;
        private ClipGroup _coinDestroyedGroup;
        private ClipGroup _storePurchaseGroup;
        private ClipGroup _taxPaidGroup;
        private ClipGroup _triviaCorrectGroup;
        private ClipGroup _triviaWrongGroup;
        private ClipGroup _bankruptcyGroup;
        private ClipGroup _victoryGroup;
        private ClipGroup _uiClickGroup;

        private float _enemyKillWindowStart = float.NegativeInfinity;
        private int _enemyKillVoicesInWindow;

        public float MusicVolume { get; private set; } = DefaultMusicVolume;
        public float SfxVolume { get; private set; } = DefaultSfxVolume;

        public void Initialize(IAudioPreferencesStorage preferencesStorage, WonkaAudioLibrary libraryOverride = null)
        {
            if (preferencesStorage != null)
            {
                _preferencesStorage = preferencesStorage;
            }

            WonkaAudioLibrary resolvedLibrary = libraryOverride != null ? libraryOverride : defaultLibrary;
            bool libraryChanged = resolvedLibrary != _library;
            _library = resolvedLibrary;

            if (!_initialized)
            {
                CreateAudioSources();
                LoadClipBanks();
                _initialized = true;
            }
            else if (libraryChanged)
            {
                LoadClipBanks();
            }

            MusicVolume = _preferencesStorage != null
                ? Clamp01(_preferencesStorage.LoadMusicVolume(DefaultMusicVolume))
                : DefaultMusicVolume;
            SfxVolume = _preferencesStorage != null
                ? Clamp01(_preferencesStorage.LoadSfxVolume(DefaultSfxVolume))
                : DefaultSfxVolume;

            ApplyBgmVolumes();
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (!_audioUnlocked && HasUserGesture())
            {
                UnlockAudio();
            }

            UpdateMusic(Time.unscaledDeltaTime);
        }

        public void SetMusicVolume(float volume)
        {
            MusicVolume = Clamp01(volume);
            _preferencesStorage?.SaveMusicVolume(MusicVolume);
            ApplyBgmVolumes();
        }

        public void SetSfxVolume(float volume)
        {
            SfxVolume = Clamp01(volume);
            _preferencesStorage?.SaveSfxVolume(SfxVolume);
        }

        public void SetMusicContext(MusicContext context)
        {
            if (!_initialized)
            {
                _pendingMusicContext = context;
                _hasPendingMusicContext = true;
                return;
            }

            if (!_audioUnlocked)
            {
                _pendingMusicContext = context;
                _hasPendingMusicContext = true;
                return;
            }

            ApplyMusicContext(context);
        }

        public void SetMusicDucked(bool ducked)
        {
            _isMusicDucked = ducked;
        }

        public void UnlockAudio()
        {
            bool wasLocked = !_audioUnlocked;
            _audioUnlocked = true;

            if (!_initialized)
            {
                return;
            }

            if (_hasPendingMusicContext)
            {
                MusicContext pending = _pendingMusicContext;
                _hasPendingMusicContext = false;
                ApplyMusicContext(pending);
            }
            else if (wasLocked && _currentMusicState.ResumesAfterUnlock)
            {
                ApplyMusicContext(_currentMusicContext);
            }
        }

        public void PlayExplosion(bool isCritical)
        {
            if (!_initialized || _explosionGroup == null || !_explosionGroup.HasClips)
            {
                return;
            }

            float pitch = 1.0f + NextRange(-0.05f, 0.05f);
            PlayPooledClip(_explosionGroup.Next(), 1.0f, pitch);
        }

        public void PlayCriticalHitImpact(int simultaneousHitCount)
        {
            if (!_initialized || simultaneousHitCount <= 0 || _critImpactGroup == null || !_critImpactGroup.HasClips)
            {
                return;
            }

            float basePitch = CritAudioBurstCalculator.ComputeCritPitch(simultaneousHitCount);
            float baseVolume = CritAudioBurstCalculator.ComputeCritVolumeScale(simultaneousHitCount);
            int chimeCount = CritAudioBurstCalculator.ComputeStaggeredChimeCount(simultaneousHitCount);

            PlayPooledClip(_critImpactGroup.Next(), baseVolume, basePitch);

            for (int i = 1; i < chimeCount; i++)
            {
                float chimePitch = basePitch + 0.05f * i;
                float chimeVolume = baseVolume * (0.72f - 0.10f * (i - 1));
                PlayPooledClip(_critImpactGroup.Next(), chimeVolume, chimePitch, CritChimeStaggerSeconds * i);
            }
        }

        public void PlayEnemyKilled(EnemyType enemyType)
        {
            if (!_initialized)
            {
                return;
            }

            if (!_enemyDeathGroups.TryGetValue(enemyType, out ClipGroup group) || !group.HasClips)
            {
                return;
            }

            float now = Time.unscaledTime;
            if ((now - _enemyKillWindowStart) > EnemyKillPolyphonyWindowSeconds)
            {
                _enemyKillWindowStart = now;
                _enemyKillVoicesInWindow = 0;
            }

            if (_enemyKillVoicesInWindow >= MaxEnemyKillVoicesPerWindow)
            {
                return;
            }

            int voiceIndex = _enemyKillVoicesInWindow++;
            float delay = voiceIndex * EnemyKillStaggerSeconds;
            float pitch = 1.0f + NextRange(-0.04f, 0.04f);
            float volumeScale = 1.0f - 0.08f * voiceIndex;

            PlayPooledClip(group.Next(), volumeScale, pitch, delay);
        }

        public void PlayImmolatorDetonation()
        {
            if (!_initialized || _immolatorDetonationGroup == null || !_immolatorDetonationGroup.HasClips)
            {
                return;
            }

            PlayPooledClip(_immolatorDetonationGroup.Next(), 1.0f, 1.0f + NextRange(-0.04f, 0.04f));
        }

        public void PlayCoinCollected(int value)
        {
            if (!_initialized)
            {
                return;
            }

            CoinValueTier tier = CoinTierResolver.Resolve(value);
            if (!_coinPickupGroups.TryGetValue(tier, out ClipGroup group) || !group.HasClips)
            {
                return;
            }

            float comboPitch = _coinComboTracker.AdvanceComboPitch(Time.unscaledTime);
            float pitch = WonkaAudioLibrary.ResolveCoinPickupPitch(tier, comboPitch);

            PlayPooledClip(group.Next(), 1.0f, pitch);
        }

        public void PlayCoinDestroyed()
        {
            if (!_initialized || _coinDestroyedGroup == null || !_coinDestroyedGroup.HasClips)
            {
                return;
            }

            PlayPooledClip(_coinDestroyedGroup.Next(), 0.95f, 1.0f + NextRange(-0.04f, 0.04f));
        }

        public void PlayStorePurchase()
        {
            if (!_initialized || _storePurchaseGroup == null || !_storePurchaseGroup.HasClips)
            {
                return;
            }

            PlayPooledClip(_storePurchaseGroup.Next(), 1.0f, 1.0f + NextRange(-0.02f, 0.02f));
        }

        public void PlayTaxPaid()
        {
            if (!_initialized || _taxPaidGroup == null || !_taxPaidGroup.HasClips)
            {
                return;
            }

            PlayPooledClip(_taxPaidGroup.Next(), 1.0f, 1.0f);
        }

        public void PlayTriviaResult(bool isCorrect)
        {
            if (!_initialized)
            {
                return;
            }

            ClipGroup group = isCorrect ? _triviaCorrectGroup : _triviaWrongGroup;
            if (group == null || !group.HasClips)
            {
                return;
            }

            PlayPooledClip(group.Next(), 1.0f, 1.0f);
        }

        public void PlayGameOver(bool isVictory)
        {
            if (!_initialized)
            {
                return;
            }

            ClipGroup group = isVictory ? _victoryGroup : _bankruptcyGroup;
            if (group == null || !group.HasClips)
            {
                return;
            }

            PlayPooledClip(group.Next(), 1.0f, 1.0f);
        }

        public void PlayUiClick()
        {
            if (!_initialized || _uiClickGroup == null || !_uiClickGroup.HasClips)
            {
                return;
            }

            PlayPooledClip(_uiClickGroup.Next(), 0.85f, 1.0f + NextRange(-0.03f, 0.03f));
        }

        private void CreateAudioSources()
        {
            for (int i = 0; i < _bgmChannels.Length; i++)
            {
                AudioSource bgm = gameObject.AddComponent<AudioSource>();
                bgm.playOnAwake = false;
                bgm.loop = false;
                bgm.spatialBlend = 0f;
                bgm.volume = 0f;
                _bgmChannels[i] = bgm;
            }

            for (int i = 0; i < SfxPoolSize; i++)
            {
                AudioSource sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false;
                sfx.loop = false;
                sfx.spatialBlend = 0f;
                sfx.volume = 0f;
                _sfxPool[i] = sfx;
                _sfxBusyUntil[i] = float.NegativeInfinity;
            }
        }

        private void LoadClipBanks()
        {
            AudioClip[] resourceSfx = LoadSortedClips(WonkaAudioLibrary.SfxResourcesPath);
            AudioClip[] resourceMusic = LoadSortedClips(WonkaAudioLibrary.MusicResourcesPath);

            // Music tracks: prefer Inspector overrides, fall back to Resources/Audio/Music.
            AudioClip[] gameplayTracks = ResolveClips(
                _library != null ? _library.GetGameplayMusicTracks() : null,
                resourceMusic,
                WonkaAudioLibrary.GameplayMusicPrefix);

            if (gameplayTracks.Length == 0 && resourceMusic.Length > 0)
            {
                gameplayTracks = WonkaAudioLibrary.FilterExcludingPrefix(resourceMusic, WonkaAudioLibrary.MenuMusicPrefix);
            }

            _gameplayMusicGroup = new ClipGroup(gameplayTracks, _rng);

            if (_library != null && _library.MenuMusic != null)
            {
                _menuMusicClip = _library.MenuMusic;
            }
            else
            {
                AudioClip[] menuCandidates = WonkaAudioLibrary.FilterByPrefix(resourceMusic, WonkaAudioLibrary.MenuMusicPrefix);
                if (menuCandidates.Length > 0)
                {
                    _menuMusicClip = menuCandidates[0];
                }
                else if (gameplayTracks.Length > 0)
                {
                    _menuMusicClip = gameplayTracks[0];
                }
                else
                {
                    _menuMusicClip = null;
                }
            }

            // Combat SFX.
            _explosionGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetExplosionClips() : null, resourceSfx, WonkaAudioLibrary.ExplosionPrefix),
                _rng);
            _critImpactGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetCritImpactClips() : null, resourceSfx, WonkaAudioLibrary.CritImpactPrefix),
                _rng);
            _immolatorDetonationGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetImmolatorDetonationClips() : null, resourceSfx, WonkaAudioLibrary.ImmolatorDetonatePrefix),
                _rng);

            _enemyDeathGroups.Clear();
            EnemyType[] enemyTypes = (EnemyType[])Enum.GetValues(typeof(EnemyType));
            for (int i = 0; i < enemyTypes.Length; i++)
            {
                EnemyType enemyType = enemyTypes[i];
                AudioClip[] clips = ResolveClips(
                    _library != null ? _library.GetEnemyDeathClips(enemyType) : null,
                    resourceSfx,
                    WonkaAudioLibrary.GetEnemyDeathPrefix(enemyType));
                _enemyDeathGroups[enemyType] = new ClipGroup(clips, _rng);
            }

            // Coin SFX.
            _coinPickupGroups.Clear();
            CoinValueTier[] tiers = (CoinValueTier[])Enum.GetValues(typeof(CoinValueTier));
            for (int i = 0; i < tiers.Length; i++)
            {
                CoinValueTier tier = tiers[i];
                AudioClip[] clips = ResolveClips(
                    _library != null ? _library.GetCoinClips(tier) : null,
                    resourceSfx,
                    WonkaAudioLibrary.GetCoinTierPrefix(tier));
                _coinPickupGroups[tier] = new ClipGroup(clips, _rng);
            }

            _coinDestroyedGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetCoinDestroyedClips() : null, resourceSfx, WonkaAudioLibrary.CoinDestroyedPrefix),
                _rng);

            // Progression, Economy & UI SFX.
            _storePurchaseGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetStorePurchaseClips() : null, resourceSfx, WonkaAudioLibrary.StorePurchasePrefix),
                _rng);
            _taxPaidGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetTaxPaidClips() : null, resourceSfx, WonkaAudioLibrary.TaxPaidPrefix),
                _rng);
            _triviaCorrectGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetTriviaCorrectClips() : null, resourceSfx, WonkaAudioLibrary.TriviaCorrectPrefix),
                _rng);
            _triviaWrongGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetTriviaWrongClips() : null, resourceSfx, WonkaAudioLibrary.TriviaWrongPrefix),
                _rng);
            _bankruptcyGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetBankruptcyClips() : null, resourceSfx, WonkaAudioLibrary.BankruptcyPrefix),
                _rng);
            _victoryGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetVictoryClips() : null, resourceSfx, WonkaAudioLibrary.VictoryPrefix),
                _rng);
            _uiClickGroup = new ClipGroup(
                ResolveClips(_library != null ? _library.GetUiClickClips() : null, resourceSfx, WonkaAudioLibrary.UiClickPrefix),
                _rng);
        }

        private void ApplyMusicContext(MusicContext context)
        {
            AudioSource active = _bgmChannels[_activeBgmChannel];
            bool activePlayingAndRising = active != null
                && active.isPlaying
                && _channelTargetWeights[_activeBgmChannel] > 0.5f;

            if (_currentMusicContext == context && activePlayingAndRising)
            {
                return;
            }

            _currentMusicContext = context;
            _currentMusicState = ResolveMusicState(context);
            _currentMusicState.Enter(this, active);
        }

        private static IMusicContextState ResolveMusicState(MusicContext context)
        {
            return MusicContextStates.TryGetValue(context, out IMusicContextState state)
                ? state
                : MusicContextStates[MusicContext.None];
        }

        private interface IMusicContextState
        {
            bool ResumesAfterUnlock { get; }
            bool AutoAdvancesGameplayPlaylist { get; }
            void Enter(UnityAudioService service, AudioSource active);
        }

        private sealed class MenuMusicState : IMusicContextState
        {
            public bool ResumesAfterUnlock => true;
            public bool AutoAdvancesGameplayPlaylist => false;

            public void Enter(UnityAudioService service, AudioSource active)
            {
                if (service._menuMusicClip == null)
                {
                    service.StartFadeOutToSilence(MenuCrossfadeSeconds);
                    return;
                }

                if (active != null && active.clip == service._menuMusicClip && active.isPlaying && active.loop)
                {
                    service.EnsureChannelFadingIn(service._activeBgmChannel, MenuCrossfadeSeconds);
                    return;
                }

                service.CrossfadeToClip(service._menuMusicClip, loop: true, fadeDuration: MenuCrossfadeSeconds);
            }
        }

        private sealed class GameplayMusicState : IMusicContextState
        {
            public bool ResumesAfterUnlock => true;
            public bool AutoAdvancesGameplayPlaylist => true;

            public void Enter(UnityAudioService service, AudioSource active)
            {
                if (service._gameplayMusicGroup == null || !service._gameplayMusicGroup.HasClips)
                {
                    service.StartFadeOutToSilence(GameplayCrossfadeSeconds);
                    return;
                }

                AudioClip nextGameplayClip = service._gameplayMusicGroup.Next();
                service.CrossfadeToClip(
                    nextGameplayClip,
                    loop: false,
                    fadeDuration: ResolveSafeCrossfade(nextGameplayClip, GameplayCrossfadeSeconds));
            }
        }

        private sealed class SilentMusicState : IMusicContextState
        {
            public MusicContext Context { get; }
            public bool ResumesAfterUnlock => false;
            public bool AutoAdvancesGameplayPlaylist => false;

            public SilentMusicState(MusicContext context)
            {
                Context = context;
            }

            public void Enter(UnityAudioService service, AudioSource active)
            {
                service.StartFadeOutToSilence(GameOverFadeOutSeconds);
            }
        }

        private void UpdateMusic(float unscaledDeltaTime)
        {
            float targetDuck = _isMusicDucked ? DuckedVolumeMultiplier : 1.0f;
            _duckFactor = Mathf.MoveTowards(_duckFactor, targetDuck, DuckTransitionSpeed * unscaledDeltaTime);

            float fadeT = 1.0f;
            if (_fadeDuration > 0f)
            {
                _fadeElapsed += unscaledDeltaTime;
                fadeT = Mathf.Clamp01(_fadeElapsed / _fadeDuration);
            }

            for (int i = 0; i < _bgmChannels.Length; i++)
            {
                _channelWeights[i] = Mathf.Lerp(_channelStartWeights[i], _channelTargetWeights[i], fadeT);
                AudioSource channel = _bgmChannels[i];
                if (channel == null)
                {
                    continue;
                }

                channel.volume = _channelWeights[i] * MusicVolume * _duckFactor;

                if (fadeT >= 1.0f && _channelTargetWeights[i] <= 0f && channel.isPlaying)
                {
                    channel.Stop();
                }
            }

            // Auto-advance gameplay playlist via ShuffleBagSelector with smooth crossfade before track end.
            if (!_audioUnlocked
                || !_currentMusicState.AutoAdvancesGameplayPlaylist
                || _gameplayMusicGroup == null
                || !_gameplayMusicGroup.HasClips)
            {
                return;
            }

            AudioSource active = _bgmChannels[_activeBgmChannel];
            if (active == null)
            {
                return;
            }

            bool isCurrentlyFadingIn = _fadeDuration > 0f
                && _fadeElapsed < _fadeDuration
                && _channelTargetWeights[_activeBgmChannel] > 0.5f;

            if (isCurrentlyFadingIn)
            {
                return;
            }

            bool trackEnded = !active.isPlaying;
            bool approachingEnd = active.isPlaying
                && active.clip != null
                && active.clip.length > GameplayCrossfadeSeconds
                && (active.clip.length - active.time) <= GameplayCrossfadeSeconds;

            if (trackEnded || approachingEnd)
            {
                AudioClip nextClip = _gameplayMusicGroup.Next();
                if (nextClip != null)
                {
                    CrossfadeToClip(nextClip, loop: false, fadeDuration: ResolveSafeCrossfade(nextClip, GameplayCrossfadeSeconds));
                }
            }
        }

        private void CrossfadeToClip(AudioClip clip, bool loop, float fadeDuration)
        {
            if (clip == null)
            {
                StartFadeOutToSilence(fadeDuration);
                return;
            }

            int outgoing = _activeBgmChannel;
            int incoming = 1 - _activeBgmChannel;

            AudioSource incomingSource = _bgmChannels[incoming];
            if (incomingSource == null)
            {
                return;
            }

            incomingSource.Stop();
            incomingSource.clip = clip;
            incomingSource.loop = loop;
            incomingSource.time = 0f;
            incomingSource.volume = 0f;
            incomingSource.Play();

            _channelStartWeights[outgoing] = _channelWeights[outgoing];
            _channelTargetWeights[outgoing] = 0f;

            _channelStartWeights[incoming] = 0f;
            _channelTargetWeights[incoming] = 1.0f;
            _channelWeights[incoming] = 0f;

            _activeBgmChannel = incoming;
            _fadeDuration = Mathf.Max(0f, fadeDuration);
            _fadeElapsed = 0f;

            if (_fadeDuration <= 0f)
            {
                AudioSource outgoingSource = _bgmChannels[outgoing];
                if (outgoingSource != null && outgoingSource.isPlaying)
                {
                    outgoingSource.Stop();
                }

                _channelWeights[outgoing] = 0f;
                _channelWeights[incoming] = 1.0f;
                ApplyBgmVolumes();
            }
        }

        private void EnsureChannelFadingIn(int channelIndex, float fadeDuration)
        {
            int other = 1 - channelIndex;
            _channelStartWeights[channelIndex] = _channelWeights[channelIndex];
            _channelTargetWeights[channelIndex] = 1.0f;
            _channelStartWeights[other] = _channelWeights[other];
            _channelTargetWeights[other] = 0f;
            _fadeDuration = Mathf.Max(0f, fadeDuration);
            _fadeElapsed = 0f;
        }

        private void StartFadeOutToSilence(float fadeDuration)
        {
            for (int i = 0; i < _bgmChannels.Length; i++)
            {
                _channelStartWeights[i] = _channelWeights[i];
                _channelTargetWeights[i] = 0f;
            }

            _fadeDuration = Mathf.Max(0f, fadeDuration);
            _fadeElapsed = 0f;
        }

        private void ApplyBgmVolumes()
        {
            for (int i = 0; i < _bgmChannels.Length; i++)
            {
                if (_bgmChannels[i] != null)
                {
                    _bgmChannels[i].volume = _channelWeights[i] * MusicVolume * _duckFactor;
                }
            }
        }

        private void PlayPooledClip(AudioClip clip, float volumeScale, float pitch, float delaySeconds = 0f)
        {
            if (clip == null || SfxVolume <= 0.0001f)
            {
                return;
            }

            AudioSource source = AcquireSfxSource(out int slotIndex);
            if (source == null)
            {
                return;
            }

            float clampedPitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            float safeDelay = Mathf.Max(0f, delaySeconds);

            source.Stop();
            source.clip = clip;
            source.pitch = clampedPitch;
            source.volume = Mathf.Clamp01(SfxVolume * Mathf.Max(0f, volumeScale));

            if (safeDelay > 0.0001f)
            {
                source.PlayDelayed(safeDelay);
            }
            else
            {
                source.Play();
            }

            _sfxBusyUntil[slotIndex] = Time.unscaledTime + safeDelay + (clip.length / clampedPitch);
        }

        private AudioSource AcquireSfxSource(out int slotIndex)
        {
            float now = Time.unscaledTime;

            for (int offset = 0; offset < SfxPoolSize; offset++)
            {
                int idx = (_sfxPoolCursor + offset) % SfxPoolSize;
                AudioSource candidate = _sfxPool[idx];
                if (candidate != null && !candidate.isPlaying && _sfxBusyUntil[idx] <= now)
                {
                    _sfxPoolCursor = (idx + 1) % SfxPoolSize;
                    slotIndex = idx;
                    return candidate;
                }
            }

            // All voices busy: steal the voice closest to finishing.
            int stealIdx = _sfxPoolCursor;
            float earliestEnd = _sfxBusyUntil[stealIdx];
            for (int i = 0; i < SfxPoolSize; i++)
            {
                if (_sfxBusyUntil[i] < earliestEnd)
                {
                    earliestEnd = _sfxBusyUntil[i];
                    stealIdx = i;
                }
            }

            _sfxPoolCursor = (stealIdx + 1) % SfxPoolSize;
            slotIndex = stealIdx;
            return _sfxPool[stealIdx];
        }

        private float NextRange(float min, float max)
        {
            return min + (float)_rng.NextDouble() * (max - min);
        }

        private static bool HasUserGesture()
        {
            return Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.touchCount > 0;
        }

        private static float ResolveSafeCrossfade(AudioClip clip, float preferredSeconds)
        {
            if (clip == null || clip.length <= 0f)
            {
                return preferredSeconds;
            }

            return clip.length <= preferredSeconds
                ? Mathf.Min(preferredSeconds, clip.length * 0.4f)
                : preferredSeconds;
        }

        private static AudioClip[] LoadSortedClips(string resourcesPath)
        {
            AudioClip[] loaded = Resources.LoadAll<AudioClip>(resourcesPath);
            if (loaded == null || loaded.Length == 0)
            {
                return Array.Empty<AudioClip>();
            }

            Array.Sort(loaded, (a, b) => string.Compare(
                a != null ? a.name : string.Empty,
                b != null ? b.name : string.Empty,
                StringComparison.OrdinalIgnoreCase));
            return loaded;
        }

        private static AudioClip[] ResolveClips(AudioClip[] overrideClips, AudioClip[] resourceClips, string prefix)
        {
            if (overrideClips != null && overrideClips.Length > 0)
            {
                return overrideClips;
            }

            return WonkaAudioLibrary.FilterByPrefix(resourceClips, prefix);
        }

        private static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0f)
            {
                return 0f;
            }

            return value > 1f ? 1f : value;
        }
    }
}
