using IncrementalExplosions.Model;

namespace IncrementalExplosions.Services
{
    public sealed class NullAudioService : IAudioService
    {
        public static NullAudioService Instance { get; } = new NullAudioService();

        public float MusicVolume { get; private set; } = 0.65f;
        public float SfxVolume { get; private set; } = 0.85f;

        public void SetMusicVolume(float volume)
        {
            MusicVolume = Clamp01(volume);
        }

        public void SetSfxVolume(float volume)
        {
            SfxVolume = Clamp01(volume);
        }

        public void SetMusicContext(MusicContext context) { }
        public void SetMusicDucked(bool ducked) { }
        public void UnlockAudio() { }
        public void PlayExplosion(bool isCritical) { }
        public void PlayCriticalHitImpact(int simultaneousHitCount) { }
        public void PlayEnemyKilled(EnemyType enemyType) { }
        public void PlayImmolatorDetonation() { }
        public void PlayCoinCollected(int value) { }
        public void PlayCoinDestroyed() { }
        public void PlayStorePurchase() { }
        public void PlayTaxPaid() { }
        public void PlayTriviaResult(bool isCorrect) { }
        public void PlayGameOver(bool isVictory) { }
        public void PlayUiClick() { }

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
