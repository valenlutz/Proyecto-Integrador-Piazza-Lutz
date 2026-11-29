using System;
using IncrementalExplosions.ViewContracts;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Wonka-styled in-round Pause modal implementing <see cref="IPauseView"/>.
    /// </summary>
    public class UnityPauseView : MonoBehaviour, IPauseView
    {
        private Font _uiFont;
        private GameObject _modalRoot;
        private Text _titleText;
        private Text _subtitleText;
        private Text _resumeLabel;
        private Text _restartLabel;
        private Text _mainMenuLabel;
        private Slider _musicVolumeSlider;
        private Text _musicVolumeLabel;
        private Text _musicVolumeValueText;
        private Slider _sfxVolumeSlider;
        private Text _sfxVolumeLabel;
        private Text _sfxVolumeValueText;

        private Func<string, string> _translate;
        private float _musicVolume = 0.65f;
        private float _sfxVolume = 0.85f;

        public event Action OnResumeClicked;
        public event Action OnRestartClicked;
        public event Action OnMainMenuClicked;
        public event Action<float> OnMusicVolumeChanged;
        public event Action<float> OnSfxVolumeChanged;

        /// <summary>
        /// Builds the Pause modal inside the shared UI Canvas and starts hidden. Idempotent.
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
                : WonkaUiFactory.FindOrCreateOverlayCanvas(transform, "PauseCanvas");

            RectTransform card = WonkaUiFactory.CreateModalBackdropAndCard(
                parentCanvas,
                "WonkaPauseModal",
                new Vector2(0.20f, 0.12f),
                new Vector2(0.80f, 0.88f),
                out _modalRoot);

            GameObject header = WonkaUiFactory.CreatePanel(
                "Header",
                card,
                WonkaUiFactory.WonkaHeaderColor,
                new Vector2(0f, 0.76f),
                new Vector2(1f, 1f),
                Vector2.zero,
                Vector2.zero);

            _titleText = WonkaUiFactory.CreateText(
                "PauseTitle",
                header.transform,
                _uiFont,
                "PAUSA",
                40,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.GoldAccentColor,
                new Vector2(0.05f, 0.36f),
                new Vector2(0.95f, 0.94f));

            _subtitleText = WonkaUiFactory.CreateText(
                "PauseSubtitle",
                header.transform,
                _uiFont,
                "Fábrica en pausa",
                22,
                TextAnchor.MiddleCenter,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.06f, 0.06f),
                new Vector2(0.94f, 0.38f));

            Button resumeButton = WonkaUiFactory.CreateButton(
                "ResumeButton",
                card,
                _uiFont,
                "CONTINUAR",
                28,
                WonkaUiFactory.SuccessGreenColor,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.18f, 0.62f),
                new Vector2(0.82f, 0.73f),
                out _resumeLabel);
            resumeButton.onClick.AddListener(() => OnResumeClicked?.Invoke());

            Button restartButton = WonkaUiFactory.CreateButton(
                "RestartButton",
                card,
                _uiFont,
                "REINICIAR (RONDA 1)",
                26,
                WonkaUiFactory.ActionPurpleColor,
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.18f, 0.485f),
                new Vector2(0.82f, 0.595f),
                out _restartLabel);
            restartButton.onClick.AddListener(() => OnRestartClicked?.Invoke());

            Button mainMenuButton = WonkaUiFactory.CreateButton(
                "MainMenuButton",
                card,
                _uiFont,
                "MENÚ PRINCIPAL",
                26,
                new Color(0.55f, 0.14f, 0.24f, 1f),
                WonkaUiFactory.CreamTextColor,
                new Vector2(0.18f, 0.35f),
                new Vector2(0.82f, 0.46f),
                out _mainMenuLabel);
            mainMenuButton.onClick.AddListener(() => OnMainMenuClicked?.Invoke());

            _musicVolumeSlider = WonkaUiFactory.CreateVolumeSlider(
                "MusicVolumeSlider",
                card,
                _uiFont,
                WonkaUiFactory.TranslateOrFallback(_translate, "audio.music_volume", "MÚSICA"),
                _musicVolume,
                new Vector2(0.14f, 0.205f),
                new Vector2(0.86f, 0.315f),
                out _musicVolumeLabel,
                out _musicVolumeValueText,
                HandleMusicVolumeChanged);

            _sfxVolumeSlider = WonkaUiFactory.CreateVolumeSlider(
                "SfxVolumeSlider",
                card,
                _uiFont,
                WonkaUiFactory.TranslateOrFallback(_translate, "audio.sfx_volume", "EFECTOS"),
                _sfxVolume,
                new Vector2(0.14f, 0.07f),
                new Vector2(0.86f, 0.18f),
                out _sfxVolumeLabel,
                out _sfxVolumeValueText,
                HandleSfxVolumeChanged);

            SetAudioVolumes(_musicVolume, _sfxVolume);
            _modalRoot.SetActive(false);
        }

        public void Show()
        {
            if (_modalRoot == null)
            {
                Initialize(null);
            }

            _modalRoot.SetActive(true);
        }

        public void Hide()
        {
            if (_modalRoot != null)
            {
                _modalRoot.SetActive(false);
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

        public void UpdateTexts(Func<string, string> translate)
        {
            _translate = translate;
            if (_modalRoot == null)
            {
                return;
            }

            _titleText.text = WonkaUiFactory.TranslateOrFallback(_translate, "pause.title", "PAUSA");
            _subtitleText.text = WonkaUiFactory.TranslateOrFallback(_translate, "pause.subtitle", "Fábrica en pausa");
            _resumeLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "pause.resume", "CONTINUAR");
            _restartLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "pause.restart", "REINICIAR (RONDA 1)");
            _mainMenuLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "pause.main_menu", "MENÚ PRINCIPAL");

            if (_musicVolumeLabel != null)
            {
                _musicVolumeLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "audio.music_volume", "MÚSICA");
            }

            if (_sfxVolumeLabel != null)
            {
                _sfxVolumeLabel.text = WonkaUiFactory.TranslateOrFallback(_translate, "audio.sfx_volume", "EFECTOS");
            }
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
