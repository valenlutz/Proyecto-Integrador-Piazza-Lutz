using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.Services;

namespace IncrementalExplosions.Presenters
{
    public class StorePresenter : IDisposable
    {
        private static readonly (
            UpgradeType Type,
            string NameKey,
            string DescKey,
            string DefaultName,
            string DefaultDesc)[] UpgradeCatalog =
        {
            (UpgradeType.Radius, "upgrade.radius.name", "upgrade.radius.desc", "Blast Radius", "+1 cell cross explosion arm length"),
            (UpgradeType.Time, "upgrade.time.name", "upgrade.time.desc", "Round Time", "+3s per round duration"),
            (UpgradeType.Speed, "upgrade.speed.name", "upgrade.speed.desc", "Fuse Speed", "-12% explosion cooldown (min 0.30s)"),
            (UpgradeType.Damage, "upgrade.damage.name", "upgrade.damage.desc", "Candy Power", "+12 explosion damage per level"),
            (UpgradeType.Luck, "upgrade.luck.name", "upgrade.luck.desc", "Golden Luck", "+4% crit chance (2x dmg) & better coins")
        };

        private readonly IStoreView _view;
        private readonly StoreManager _store;
        private readonly TaxManager _tax;
        private readonly Player _player;
        private readonly Action<float> _applyUpgrades;
        private readonly Func<float> _getBaseRoundDuration;
        private readonly ITranslationService _translationService;

        private int _completedRound;
        private bool _disposed;

        public event Action OnNextRoundRequested;

        public StorePresenter(
            IStoreView view,
            StoreManager store,
            TaxManager tax,
            Player player,
            Action<float> applyUpgrades,
            Func<float> getBaseRoundDuration = null,
            ITranslationService translationService = null)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _tax = tax ?? throw new ArgumentNullException(nameof(tax));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _applyUpgrades = applyUpgrades ?? throw new ArgumentNullException(nameof(applyUpgrades));
            _getBaseRoundDuration = getBaseRoundDuration;
            _translationService = translationService;

            _view.OnBuyUpgradeClicked += HandleBuyUpgradeClicked;
            _view.OnNextRoundClicked += HandleNextRoundClicked;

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

            _completedRound = completedRound;
            ApplyTranslations();
            RenderStore(completedRound);
            _view.Show();
        }

        public void Hide()
        {
            if (_disposed)
            {
                return;
            }

            _view.Hide();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _view.OnBuyUpgradeClicked -= HandleBuyUpgradeClicked;
            _view.OnNextRoundClicked -= HandleNextRoundClicked;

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

        private void HandleBuyUpgradeClicked(UpgradeType type)
        {
            if (_disposed)
            {
                return;
            }

            if (_store.BuyUpgrade(type, _player))
            {
                float baseDuration = _getBaseRoundDuration != null
                    ? _getBaseRoundDuration()
                    : GameBalanceConfig.BaseRoundDuration;
                _applyUpgrades(baseDuration);
                RenderStore(_completedRound);
            }
        }

        private void HandleNextRoundClicked()
        {
            if (_disposed)
            {
                return;
            }

            _view.Hide();
            OnNextRoundRequested?.Invoke();
        }

        private void RenderStore(int completedRound)
        {
            var items = new List<StoreItemDto>(UpgradeCatalog.Length);
            foreach (var entry in UpgradeCatalog)
            {
                string displayName = _translationService != null
                    ? _translationService.GetText(entry.NameKey)
                    : entry.DefaultName;
                string description = _translationService != null
                    ? _translationService.GetText(entry.DescKey)
                    : entry.DefaultDesc;

                items.Add(new StoreItemDto(
                    entry.Type,
                    displayName,
                    description,
                    _store.GetLevel(entry.Type),
                    _store.GetCost(entry.Type),
                    _store.CanAfford(entry.Type, _player)));
            }

            _storeViewRender(completedRound, items);
        }

        private void _storeViewRender(int completedRound, IReadOnlyList<StoreItemDto> items)
        {
            _view.RenderStore(
                _player.Balance,
                items,
                _tax.CurrentTax,
                _tax.GetRoundsUntilNextTax(completedRound),
                completedRound);
        }
    }
}
