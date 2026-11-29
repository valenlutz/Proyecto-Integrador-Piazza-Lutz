using System;
using System.Collections.Generic;
using IncrementalExplosions.ViewContracts;
using IncrementalExplosions.Services;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Wonka-styled Main Menu modal implementing <see cref="IMenuView"/>.
    /// Supports New Game, Continue (disabled when no save exists), and a collapsible 10-language dropdown menu.
    /// </summary>
    public class UnityMenuView : MonoBehaviour, IMenuView
    {
        private static readonly Color InfoStatusColor = new Color(0.42f, 0.96f, 1f, 1f);
        private static readonly Color WarningStatusColor = new Color(1f, 0.72f, 0.30f, 1f);
        private static readonly Color DisabledRowColor = new Color(0.16f, 0.11f, 0.17f, 0.65f);
        private static readonly Color DisabledLabelColor = new Color(0.55f, 0.50f, 0.58f, 0.65f);

        private readonly List<Button> _dropdownOptionButtons = new List<Button>();
        private readonly List<Image> _dropdownOptionImages = new List<Image>();
        private readonly List<Text> _dropdownOptionLabels = new List<Text>();
        private readonly List<string> _languageCodes = new List<string>();

        private Font _uiFont;
        private GameObject _modalRoot;
        private Text _titleText;
        private Text _subtitleText;
        private Button _newGameButton;
        private Text _newGameLabel;
        private Button _continueButton;
        private Image _continueButtonImage;
        private Text _continueLabel;
        private Text _languageHeadingText;
        private Button _dropdownTriggerButton;
        private Text _dropdownTriggerLabel;
        private GameObject _dropdownOverlay;
        private Text _languageStatusText;
        private Slider _musicVolumeSlider;
        private Text _musicVolumeLabel;
        private Text _musicVolumeValueText;
        private Slider _sfxVolumeSlider;
        private Text _sfxVolumeLabel;
        private Text _sfxVolumeValueText;

        private Func<string, string> _translate;
        private string _currentLanguage = SupportedLanguages.Spanish;
        private HashSet<string> _enabledLanguages;
        private string _statusMessage;
        private bool _isStatusWarning;
        private bool _continueEnabled;
        private bool _isLanguageLoading;
        private bool _isDropdownOpen;
        private float _musicVolume = 0.65f;
        private float _sfxVolume = 0.85f;

        public event Action OnNewGameClicked;
        public event Action OnContinueClicked;
        public event Action OnLanguageDropdownRequested;
        public event Action<string> OnLanguageChanged;
        public event Action<float> OnMusicVolumeChanged;
        public event Action<float> OnSfxVolumeChanged;

        /// <summary>
        /// Builds the Main Menu UI inside the shared UI Canvas and starts hidden. Idempotent.
        /// </summary>
        public void Initialize(Transform canvasTransform)
        {
            if (_modalRoot != null)
            {
                return;
            }

            _uiFont = WonkaUiFactory.LoadBuiltinFont();
            Transform parentCanvas = canvasTransform != null
                ? canvasTransform
                : WonkaUiFactory.FindOrCreateOverlayCanvas(transform, "MenuCanvas");

            RectTransform card = WonkaUiFactory.CreateModalBackdropAndCard(
                parentCanvas,
                "WonkaMainMenuModal",
                new Vector2(0.14f, 0.06f),
                new Vector2(0.86f, 0.94f),
                out _modalRoot);

            GameObject header = WonkaUiFactory.CreatePanel(
                "Header",
                card,
                WonkaUiFactory.WonkaHeaderColor,
                new Vector2(0f, 0.78f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            _titleText = WonkaUiFactory.CreateText(
                "MenuTitle",
                header.transform,
                _uiFont,
                "INCREMENTAL EXPLOSIONS",
                44,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.05f, 0.36f),
                new Vector2(0.95f, 0.94f));

            _subtitleText = WonkaUiFactory.CreateText(
                "MenuSubtitle",
                header.transform,
                _uiFont,
                "Fábrica de Chocolate Wonka — Edición Explosiva",
                24,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.06f, 0.06f),
                new Vector2(0.94f, 0.38f));

            _newGameButton = WonkaUiFactory.CreateButton(
                "NewGameButton",
                card,
                _uiFont,
                "NUEVA PARTIDA",
                32,
                WonkaUiFactory.ActionGoldColor,
                new Color(0.14f, 0.05f, 0.08f, 1f),
                new Vector2(0.20f, 0.64f),
                new Vector2(0.80f, 0.75f),
                out _newGameLabel);
            _newGameButton.onClick.AddListener(HandleNewGameClicked);

            _continueButton = WonkaUiFactory.CreateButton(
                "ContinueButton",
                card,
                _uiFont,
                "SIN PARTIDA GUARDADA",
                26,
                WonkaUiFactory.ActionPurpleColor,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.20f, 0.52f),
                new Vector2(0.80f, 0.62f),
                out _continueLabel);
            _continueButtonImage = _continueButton.GetComponent<Image>();
            _continueButton.onClick.AddListener(HandleContinueClicked);

            _languageHeadingText = WonkaUiFactory.CreateText(
                "LanguageHeading",
                card,
                _uiFont,
                "IDIOMA",
                22,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.MutedCreamColor,
                new Vector2(0.22f, 0.445f),
                new Vector2(0.78f, 0.495f));

            _dropdownTriggerButton = WonkaUiFactory.CreateButton(
                "LanguageDropdownButton",
                card,
                _uiFont,
                "Español (ES)  ▼",
                26,
                WonkaUiFactory.ActionPurpleColor,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.22f, 0.345f),
                new Vector2(0.78f, 0.435f),
                out _dropdownTriggerLabel);
            _dropdownTriggerButton.onClick.AddListener(ToggleDropdown);

            _languageStatusText = WonkaUiFactory.CreateText(
                "LanguageStatus",
                card,
                _uiFont,
                string.Empty,
                20,
                TextAnchor.MiddleCenter,
                new Color(0.42f, 0.96f, 1f, 1f),
                new Vector2(0.15f, 0.29f),
                new Vector2(0.85f, 0.335f));
            _languageStatusText.gameObject.SetActive(false);

            _musicVolumeSlider = WonkaUiFactory.CreateVolumeSlider(
                "MusicVolumeSlider",
                card,
                _uiFont,
                WonkaUiFactory.TranslateOrFallback(_translate, "audio.music_volume", "MÚSICA"),
                _musicVolume,
                new Vector2(0.18f, 0.175f),
                new Vector2(0.82f, 0.27f),
                out _musicVolumeLabel,
                out _musicVolumeValueText,
                HandleMusicVolumeChanged);

            _sfxVolumeSlider = WonkaUiFactory.CreateVolumeSlider(
                "SfxVolumeSlider",
                card,
                _uiFont,
                WonkaUiFactory.TranslateOrFallback(_translate, "audio.sfx_volume", "EFECTOS"),
                _sfxVolume,
                new Vector2(0.18f, 0.06f),
                new Vector2(0.82f, 0.155f),
                out _sfxVolumeLabel,
                out _sfxVolumeValueText,
                HandleSfxVolumeChanged);

            // Created last so the dropdown overlay always renders on top of all card elements.
            BuildLanguageDropdownOverlay(card);

            SetContinueEnabled(_continueEnabled);
            SetLanguageLoading(_isLanguageLoading);
            SetAudioVolumes(_musicVolume, _sfxVolume);
            RefreshLanguageStatus();
            RefreshLanguageVisuals();
            _modalRoot.SetActive(false);
        }

        public void Show()
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            SetDropdownOpen(false);
            _modalRoot.SetActive(true);
        }

        public void Hide()
        {
            SetDropdownOpen(false);
            if (_modalRoot != null)
            {
                _modalRoot.SetActive(false);
            }
        }

        public void SetContinueEnabled(bool enabled)
        {
            _continueEnabled = enabled;
            if (_modalRoot == null)
            {
                return;
            }

            _continueButton.interactable = enabled;
            _continueButtonImage.color = enabled
                ? WonkaUiFactory.ActionPurpleColor
                : new Color(0.22f, 0.16f, 0.24f, 0.72f);

            RefreshContinueLabel();
        }

        public void SetLanguageLoading(bool isLoading)
        {
            _isLanguageLoading = isLoading;
            if (_modalRoot == null)
            {
                return;
            }

            if (isLoading)
            {
                SetDropdownOpen(false);
            }

            if (_dropdownTriggerButton != null)
            {
                _dropdownTriggerButton.interactable = !isLoading;
            }

            for (int i = 0; i < _dropdownOptionButtons.Count; i++)
            {
                _dropdownOptionButtons[i].interactable = !isLoading && IsLanguageEnabled(_languageCodes[i]);
            }

            RefreshLanguageStatus();
        }

        public void SetLanguageStatusMessage(string message, bool isWarning = false)
        {
            _statusMessage = message;
            _isStatusWarning = isWarning;
            RefreshLanguageStatus();
        }

        public void OpenLanguageDropdown(IReadOnlyCollection<string> enabledLanguages)
        {
            _enabledLanguages = enabledLanguages == null
                ? null
                : new HashSet<string>(enabledLanguages, StringComparer.OrdinalIgnoreCase);

            RefreshLanguageVisuals();
            if (_modalRoot != null && !_isLanguageLoading)
            {
                SetDropdownOpen(true);
            }
        }

        public void SetAudioVolumes(float musicVolume, float sfxVolume)
        {
            _musicVolume = Mathf.Clamp01(musicVolume);
            _sfxVolume = Mathf.Clamp01(sfxVolume);
            if (_modalRoot == null)
            {
                return;
            }

            WonkaUiFactory.UpdateVolumeSliderDisplay(_musicVolumeSlider, _musicVolumeValueText, _musicVolume);
            WonkaUiFactory.UpdateVolumeSliderDisplay(_sfxVolumeSlider, _sfxVolumeValueText, _sfxVolume);
        }

        public void UpdateTexts(Func<string, string> translate, string currentLanguage)
        {
            _translate = translate;
            if (!string.IsNullOrEmpty(currentLanguage))
            {
                _currentLanguage = SupportedLanguages.NormalizeLanguageCode(currentLanguage);
            }

            if (_modalRoot == null)
            {
                return;
            }

            _titleText.text = WonkaUiFactory.TranslateOrFallback(_translate, "menu.title", "INCREMENTAL EXPLOSIONS");
            _subtitleText.text = WonkaUiFactory.TranslateOrFallback(_translate, "menu.subtitle", "Fábrica de Chocolate Wonka — Edición Explosiva");
            _newGameLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "menu.new_game", "NUEVA PARTIDA");
            _languageHeadingText.text = WonkaUiFactory.TranslateOrFallback(_translate, "menu.language", "IDIOMA");

            if (_musicVolumeLabel != null)
            {
                _musicVolumeLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "audio.music_volume", "MÚSICA");
            }

            if (_sfxVolumeLabel != null)
            {
                _sfxVolumeLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "audio.sfx_volume", "EFECTOS");
            }

            RefreshContinueLabel();
            RefreshLanguageStatus();
            RefreshLanguageVisuals();
        }

        private void BuildLanguageDropdownOverlay(RectTransform card)
        {
            _dropdownOptionButtons.Clear();
            _dropdownOptionImages.Clear();
            _dropdownOptionLabels.Clear();
            _languageCodes.Clear();

            var overlayGo = new GameObject("LanguageDropdownOverlay", typeof(RectTransform));
            var overlayRect = overlayGo.GetComponent<RectTransform>();
            overlayRect.SetParent(card, false);
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;
            _dropdownOverlay = overlayGo;

            // Transparent click-outside backdrop to dismiss dropdown.
            var dismissGo = new GameObject("DropdownDismissBackdrop", typeof(RectTransform));
            var dismissRect = dismissGo.GetComponent<RectTransform>();
            dismissRect.SetParent(overlayRect, false);
            dismissRect.anchorMin = Vector2.zero;
            dismissRect.anchorMax = Vector2.one;
            dismissRect.offsetMin = Vector2.zero;
            dismissRect.offsetMax = Vector2.zero;
            var dismissImg = dismissGo.AddComponent<Image>();
            dismissImg.color = new Color(0f, 0f, 0f, 0.28f);
            var dismissBtn = dismissGo.AddComponent<Button>();
            dismissBtn.transition = Selectable.Transition.None;
            dismissBtn.onClick.AddListener(() => SetDropdownOpen(false));

            // Gold-bordered chocolate dropdown list positioned over the lower/center area.
            var borderGo = new GameObject("LanguageDropdownBorder", typeof(RectTransform));
            var borderRect = borderGo.GetComponent<RectTransform>();
            borderRect.SetParent(overlayRect, false);
            borderRect.anchorMin = new Vector2(0.22f, 0.04f);
            borderRect.anchorMax = new Vector2(0.78f, 0.72f);
            borderRect.offsetMin = new Vector2(-3f, -3f);
            borderRect.offsetMax = new Vector2(3f, 3f);
            var borderImg = borderGo.AddComponent<Image>();
            borderImg.color = WonkaUiFactory.GoldAccentColor;

            var listGo = new GameObject("LanguageDropdownList", typeof(RectTransform));
            var listRect = listGo.GetComponent<RectTransform>();
            listRect.SetParent(borderRect, false);
            listRect.anchorMin = Vector2.zero;
            listRect.anchorMax = Vector2.one;
            listRect.offsetMin = new Vector2(3f, 3f);
            listRect.offsetMax = new Vector2(-3f, -3f);
            var listImg = listGo.AddComponent<Image>();
            listImg.color = new Color(0.14f, 0.05f, 0.11f, 0.99f);

            IReadOnlyList<LanguageOption> languages = SupportedLanguages.All;
            float rowHeight = 1f / Mathf.Max(1, languages.Count);

            for (int i = 0; i < languages.Count; i++)
            {
                LanguageOption option = languages[i];
                float yMax = 1f - i * rowHeight - 0.004f;
                float yMin = 1f - (i + 1) * rowHeight + 0.004f;

                Button optionBtn = WonkaUiFactory.CreateButton(
                    $"DropdownOption_{option.ShortLabel}",
                    listRect,
                    _uiFont,
                    $"{option.NativeName} ({option.ShortLabel})",
                    22,
                    WonkaUiFactory.WonkaRowColor,
                    WonkaUiFactory.CreamTextColor,
                    new Vector2(0.02f, yMin),
                    new Vector2(0.98f, yMax),
                    out Text optionLabel);

                string code = option.Code;
                optionBtn.onClick.AddListener(() => HandleLanguageOptionSelected(code));

                _dropdownOptionButtons.Add(optionBtn);
                _dropdownOptionImages.Add(optionBtn.GetComponent<Image>());
                _dropdownOptionLabels.Add(optionLabel);
                _languageCodes.Add(code);
            }

            _dropdownOverlay.SetActive(false);
        }

        private void ToggleDropdown()
        {
            if (_isLanguageLoading)
            {
                return;
            }

            if (_isDropdownOpen)
            {
                SetDropdownOpen(false);
                return;
            }

            OnLanguageDropdownRequested?.Invoke();
        }

        private void SetDropdownOpen(bool open)
        {
            _isDropdownOpen = open;
            if (_dropdownOverlay != null)
            {
                _dropdownOverlay.SetActive(open);
            }

            RefreshTriggerLabel();
        }

        private void HandleLanguageOptionSelected(string code)
        {
            if (!IsLanguageEnabled(code))
            {
                return;
            }

            SetDropdownOpen(false);
            OnLanguageChanged?.Invoke(code);
        }

        private void RefreshContinueLabel()
        {
            if (_continueLabel == null)
            {
                return;
            }

            _continueLabel.text = _continueEnabled
                ? WonkaUiFactory.TranslateOrFallback(_translate, "menu.continue", "CONTINUAR")
                : WonkaUiFactory.TranslateOrFallback(_translate, "menu.continue_unavailable", "SIN PARTIDA GUARDADA");
            _continueLabel.color = _continueEnabled
                ? WonkaUiFactory.CreamTextColor
                : new Color(0.75f, 0.70f, 0.78f, 0.75f);
        }

        private void RefreshTriggerLabel()
        {
            if (_dropdownTriggerLabel == null)
            {
                return;
            }

            string activeCode = SupportedLanguages.NormalizeLanguageCode(_currentLanguage);
            string display = "Español (ES)";

            IReadOnlyList<LanguageOption> languages = SupportedLanguages.All;
            for (int i = 0; i < languages.Count; i++)
            {
                if (string.Equals(activeCode, languages[i].Code, StringComparison.OrdinalIgnoreCase))
                {
                    display = $"{languages[i].NativeName} ({languages[i].ShortLabel})";
                    break;
                }
            }

            string arrow = _isDropdownOpen ? "▲" : "▼";
            _dropdownTriggerLabel.text = $"{display}  {arrow}";
        }

        private bool IsLanguageEnabled(string code)
        {
            return _enabledLanguages == null || _enabledLanguages.Contains(code);
        }

        private void RefreshLanguageStatus()
        {
            if (_languageStatusText == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                _languageStatusText.text = _statusMessage;
                _languageStatusText.color = _isStatusWarning ? WarningStatusColor : InfoStatusColor;
                _languageStatusText.gameObject.SetActive(true);
            }
            else if (_isLanguageLoading)
            {
                _languageStatusText.text = WonkaUiFactory.TranslateOrFallback(_translate, "menu.translating", "Traduciendo...");
                _languageStatusText.color = InfoStatusColor;
                _languageStatusText.gameObject.SetActive(true);
            }
            else
            {
                _languageStatusText.gameObject.SetActive(false);
            }
        }

        private void RefreshLanguageVisuals()
        {
            string activeCode = SupportedLanguages.NormalizeLanguageCode(_currentLanguage);
            for (int i = 0; i < _languageCodes.Count; i++)
            {
                bool isEnabled = IsLanguageEnabled(_languageCodes[i]);
                bool isSelected = string.Equals(activeCode, _languageCodes[i], StringComparison.OrdinalIgnoreCase);

                if (i < _dropdownOptionButtons.Count && _dropdownOptionButtons[i] != null)
                {
                    _dropdownOptionButtons[i].interactable = !_isLanguageLoading && isEnabled;
                }

                if (!isEnabled)
                {
                    _dropdownOptionImages[i].color = DisabledRowColor;
                    _dropdownOptionLabels[i].color = DisabledLabelColor;
                }
                else
                {
                    _dropdownOptionImages[i].color = isSelected
                        ? WonkaUiFactory.ActionGoldColor
                        : WonkaUiFactory.WonkaRowColor;
                    _dropdownOptionLabels[i].color = isSelected
                        ? new Color(0.14f, 0.05f, 0.08f, 1f)
                        : WonkaUiFactory.CreamTextColor;
                }
            }

            RefreshTriggerLabel();
        }

        private void HandleNewGameClicked()
        {
            OnNewGameClicked?.Invoke();
        }

        private void HandleContinueClicked()
        {
            OnContinueClicked?.Invoke();
        }

        private void HandleMusicVolumeChanged(float volume)
        {
            _musicVolume = Mathf.Clamp01(volume);
            OnMusicVolumeChanged?.Invoke(_musicVolume);
        }

        private void HandleSfxVolumeChanged(float volume)
        {
            _sfxVolume = Mathf.Clamp01(volume);
            OnSfxVolumeChanged?.Invoke(_sfxVolume);
        }
    }
}
