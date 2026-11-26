using System;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.Presenters
{
    public class TaxPresenter : IDisposable
    {
        private readonly ITaxView _view;
        private readonly TaxManager _tax;
        private readonly Player _player;
        private readonly ITranslationService _translationService;

        private bool _awaitingConfirmation;
        private bool _disposed;

        public event Action<bool> OnTaxResolved;

        public TaxPresenter(
            ITaxView view,
            TaxManager tax,
            Player player,
            ITranslationService translationService = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _tax = tax ?? throw new ArgumentNullException(nameof(tax));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _translationService = translationService;

            _view.OnConfirmTaxClicked += HandleConfirmTaxClicked;

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged += HandleLanguageChanged;
                ApplyTranslations();
            }
        }

        public void ShowForRound(int completedRound)
        {
            if (_disposed)
            {
                return;
            }

            _awaitingConfirmation = true;
            ApplyTranslations();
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

            if (_translationService != null)
            {
                _translationService.OnLanguageChanged -= HandleLanguageChanged;
            }
        }

        private void ApplyTranslations()
        {
            if (_disposed || _translationService == null)
            {
                return;
            }

            _view.UpdateTexts(_translationService.GetText);
        }

        private void HandleLanguageChanged()
        {
            ApplyTranslations();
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
            OnTaxResolved?.Invoke(paid);
        }
    }
}
