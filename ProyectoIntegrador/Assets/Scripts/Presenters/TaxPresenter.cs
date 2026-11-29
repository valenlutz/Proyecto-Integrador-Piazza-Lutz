using System;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;
using IncrementalExplosions.ViewContracts;

namespace IncrementalExplosions.Presenters
{
    public class TaxPresenter : IDisposable
    {
        private readonly ITaxView _view;
        private readonly TaxManager _tax;
        private readonly Player _player;
        private readonly LocalizationSubscription _localization;
        private readonly IAudioService _audio;

        private bool _awaitingConfirmation;
        private bool _disposed;

        public event Action<bool> OnTaxResolved;

        public TaxPresenter(
            ITaxView view,
            TaxManager tax,
            Player player,
            ITranslationService translationService = null,
            IAudioService audioService = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _tax = tax ?? throw new ArgumentNullException(nameof(tax));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _audio = audioService ?? NullAudioService.Instance;

            _view.OnConfirmTaxClicked += HandleConfirmTaxClicked;
            _localization = new LocalizationSubscription(translationService, ts => _view.UpdateTexts(ts.GetText));
        }

        public void ShowForRound(int completedRound)
        {
            if (_disposed)
            {
                return;
            }

            _awaitingConfirmation = true;
            _localization.Apply();
            _view.ShowTaxPayment(
                _tax.CurrentTax,
                _player.Balance,
                _tax.CanAffordTax(_player),
                completedRound);
            _view.Show();
        }

        public void Hide()
        {
            if (_disposed)
            {
                return;
            }

            _awaitingConfirmation = false;
            _view.Hide();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _awaitingConfirmation = false;
            _view.OnConfirmTaxClicked -= HandleConfirmTaxClicked;
            _localization.Dispose();
        }

        private void HandleConfirmTaxClicked()
        {
            if (_disposed || !_awaitingConfirmation)
            {
                return;
            }

            _awaitingConfirmation = false;
            _view.Hide();
            bool paid = _tax.TryPayTax(_player);
            if (paid)
            {
                _audio.PlayTaxPaid();
            }

            OnTaxResolved?.Invoke(paid);
        }
    }
}
