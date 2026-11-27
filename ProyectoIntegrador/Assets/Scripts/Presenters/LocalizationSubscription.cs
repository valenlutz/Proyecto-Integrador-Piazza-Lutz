using System;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.Presenters
{
    internal sealed class LocalizationSubscription : IDisposable
    {
        private readonly ITranslationService _translationService;
        private readonly Action<ITranslationService> _applyAction;
        private bool _disposed;

        public LocalizationSubscription(
            ITranslationService translationService,
            Action<ITranslationService> applyAction,
            bool applyImmediately = true)
        {
            _translationService = translationService;
            _applyAction = applyAction ?? throw new ArgumentNullException(nameof(applyAction));

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged += HandleLanguageChanged;
                if (applyImmediately)
                {
                    Apply();
                }
            }
        }

        public void Apply()
        {
            if (_disposed || _translationService == null)
            {
                return;
            }

            _applyAction(_translationService);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_translationService != null)
            {
                _translationService.OnLanguageChanged -= HandleLanguageChanged;
            }
        }

        private void HandleLanguageChanged()
        {
            Apply();
        }
    }
}
