using IncrementalExplosions.Model;

namespace IncrementalExplosions.Services
{
    public interface IAudioService
    {
        float MusicVolume { get; }
        float SfxVolume { get; }

        void SetMusicVolume(float volume);
        void SetSfxVolume(float volume);
        void SetMusicContext(MusicContext context);
        void SetMusicDucked(bool ducked);
        void UnlockAudio();

        void PlayExplosion(bool isCritical);
        void PlayCriticalHitImpact(int simultaneousHitCount);
        void PlayEnemyKilled(EnemyType enemyType);
        void PlayImmolatorDetonation();
        void PlayCoinCollected(int value);
        void PlayCoinDestroyed();
        void PlayStorePurchase();
        void PlayTaxPaid();
        void PlayTriviaResult(bool isCorrect);
        void PlayGameOver(bool isVictory);
        void PlayUiClick();
    }
}
