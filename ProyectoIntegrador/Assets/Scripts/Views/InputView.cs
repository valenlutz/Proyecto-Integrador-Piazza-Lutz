using System;
using System.Collections.Generic;
using IncrementalExplosions.Infrastructure;
using IncrementalExplosions.Presenters;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Captures keyboard (WASD / Arrow keys), debug round keys, touch swipe gestures,
    /// and an on-screen D-Pad, forwarding intents to <see cref="InputPresenter"/>.
    /// </summary>
    public class InputView : MonoBehaviour
    {
        private const float SwipeThresholdPixels = 40f;

        private static readonly (KeyCode key, int round)[] DebugRoundHotkeys =
        {
            (KeyCode.Alpha1, 1),
            (KeyCode.Alpha2, 6),
            (KeyCode.Alpha3, 11),
            (KeyCode.Alpha4, 16),
            (KeyCode.Alpha5, 21),
            (KeyCode.Alpha6, 26),
            (KeyCode.Alpha7, 31),
            (KeyCode.Alpha8, 36),
            (KeyCode.Alpha9, 41),
            (KeyCode.Alpha0, 46)
        };

        private readonly HashSet<object> _activeOverlayBlockers = new HashSet<object>();

        private InputPresenter _inputPresenter;
        private GameObject _dpadRoot;
        private Font _uiFont;

        private bool _controlsVisible = true;
        private bool _trackingSwipe;
        private int _trackedFingerId = -1;
        private Vector2 _swipeStartPosition;
        private Vector2Int _heldDpadDirection = Vector2Int.zero;

        private bool IsOverlayBlocking => _activeOverlayBlockers.Count > 0;

        /// <summary>
        /// Binds the <see cref="InputPresenter"/> and builds the on-screen D-Pad inside the provided Canvas.
        /// </summary>
        public void Initialize(InputPresenter inputPresenter, Transform canvasTransform = null)
        {
            _inputPresenter = inputPresenter ?? throw new ArgumentNullException(nameof(inputPresenter));

            if (_dpadRoot == null)
            {
                Transform targetCanvas = canvasTransform != null
                    ? canvasTransform
                    : WonkaUiFactory.FindOrCreateOverlayCanvas(transform, "InputCanvas");
                BuildOnScreenDPad(targetCanvas);
            }

            SetControlsVisible(_controlsVisible);
        }

        /// <summary>
        /// Shows or hides the on-screen D-Pad and pauses gameplay input while modals are open.
        /// </summary>
        public void SetControlsVisible(bool visible)
        {
            _controlsVisible = visible;
            RefreshDPadVisibility();
        }

        /// <summary>
        /// Suppresses or restores the on-screen D-Pad and movement input while an overlay modal
        /// (such as Pause or Tutorial) is open, while keeping Escape/P toggle keys active.
        /// </summary>
        public void SetModalOverlayActive(object overlayOwner, bool active)
        {
            if (overlayOwner == null)
            {
                return;
            }

            if (active)
            {
                _activeOverlayBlockers.Add(overlayOwner);
            }
            else
            {
                _activeOverlayBlockers.Remove(overlayOwner);
            }

            RefreshDPadVisibility();
        }

        private void RefreshDPadVisibility()
        {
            bool showDpad = _controlsVisible && !IsOverlayBlocking;
            if (!showDpad)
            {
                _heldDpadDirection = Vector2Int.zero;
                _trackingSwipe = false;
                _trackedFingerId = -1;
            }

            if (_dpadRoot != null)
            {
                _dpadRoot.SetActive(showDpad);
            }
        }

        private void Update()
        {
            if (_inputPresenter == null || !_controlsVisible)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P))
            {
                _inputPresenter.OnPauseInput();
                return;
            }

            if (IsOverlayBlocking)
            {
                return;
            }

            ProcessDebugRoundKeys();

            Vector2Int keyboardDirection = ReadKeyboardDirection();
            if (keyboardDirection != Vector2Int.zero)
            {
                _inputPresenter.OnMoveInput(keyboardDirection.ToGridPos());
                return;
            }

            if (_heldDpadDirection != Vector2Int.zero)
            {
                _inputPresenter.OnMoveInput(_heldDpadDirection.ToGridPos());
                return;
            }

            ProcessTouchSwipe();
        }

        private void ProcessDebugRoundKeys()
        {
            for (int i = 0; i < DebugRoundHotkeys.Length; i++)
            {
                if (Input.GetKeyDown(DebugRoundHotkeys[i].key))
                {
                    _inputPresenter.OnDebugJumpRound(DebugRoundHotkeys[i].round);
                    return;
                }
            }

            if (Input.GetKeyDown(KeyCode.F2) ||
                Input.GetKeyDown(KeyCode.Equals) ||
                Input.GetKeyDown(KeyCode.Plus) ||
                Input.GetKeyDown(KeyCode.KeypadPlus) ||
                Input.GetKeyDown(KeyCode.PageUp))
            {
                _inputPresenter.OnDebugStepRound(1);
                return;
            }

            if (Input.GetKeyDown(KeyCode.F1) ||
                Input.GetKeyDown(KeyCode.Minus) ||
                Input.GetKeyDown(KeyCode.KeypadMinus) ||
                Input.GetKeyDown(KeyCode.PageDown))
            {
                _inputPresenter.OnDebugStepRound(-1);
            }
        }

        private static Vector2Int ReadKeyboardDirection()
        {
            // Prioritize fresh key presses before held keys for responsive directional turns.
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) return Vector2Int.up;
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) return Vector2Int.down;
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) return Vector2Int.left;
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) return Vector2Int.right;

            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) return Vector2Int.up;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) return Vector2Int.down;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) return Vector2Int.left;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) return Vector2Int.right;

            return Vector2Int.zero;
        }

        private void ProcessTouchSwipe()
        {
            if (Input.touchCount <= 0)
            {
                _trackingSwipe = false;
                _trackedFingerId = -1;
                return;
            }

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);

                if (touch.phase == TouchPhase.Began && !_trackingSwipe)
                {
                    if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                    {
                        continue;
                    }

                    _trackingSwipe = true;
                    _trackedFingerId = touch.fingerId;
                    _swipeStartPosition = touch.position;
                    return;
                }

                if (_trackingSwipe && touch.fingerId == _trackedFingerId)
                {
                    if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Ended)
                    {
                        Vector2 delta = touch.position - _swipeStartPosition;
                        if (delta.magnitude >= SwipeThresholdPixels)
                        {
                            Vector2Int swipeDir = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                                ? (delta.x > 0f ? Vector2Int.right : Vector2Int.left)
                                : (delta.y > 0f ? Vector2Int.up : Vector2Int.down);

                            _inputPresenter.OnMoveInput(swipeDir.ToGridPos());
                            _swipeStartPosition = touch.position;
                        }
                    }

                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        _trackingSwipe = false;
                        _trackedFingerId = -1;
                    }

                    return;
                }
            }
        }

        private void OnDPadPressed(Vector2Int direction)
        {
            if (!_controlsVisible)
            {
                return;
            }

            _heldDpadDirection = direction;
            _inputPresenter?.OnMoveInput(direction.ToGridPos());
        }

        private void OnDPadReleased(Vector2Int direction)
        {
            if (_heldDpadDirection == direction)
            {
                _heldDpadDirection = Vector2Int.zero;
            }
        }

        private void BuildOnScreenDPad(Transform canvasTransform)
        {
            _uiFont = WonkaUiFactory.LoadBuiltinFont();

            _dpadRoot = new GameObject("OnScreenDPad", typeof(RectTransform));
            var rootRect = _dpadRoot.GetComponent<RectTransform>();
            rootRect.SetParent(canvasTransform, false);
            rootRect.anchorMin = new Vector2(1f, 0f);
            rootRect.anchorMax = new Vector2(1f, 0f);
            rootRect.pivot = new Vector2(1f, 0f);
            rootRect.anchoredPosition = new Vector2(-40f, 40f);
            rootRect.sizeDelta = new Vector2(240f, 240f);

            const float btnSize = 74f;
            CreateDPadButton("DPadUp", "^", new Vector2(0f, btnSize), btnSize, Vector2Int.up);
            CreateDPadButton("DPadDown", "v", new Vector2(0f, -btnSize), btnSize, Vector2Int.down);
            CreateDPadButton("DPadLeft", "<", new Vector2(-btnSize, 0f), btnSize, Vector2Int.left);
            CreateDPadButton("DPadRight", ">", new Vector2(btnSize, 0f), btnSize, Vector2Int.right);
        }

        private void CreateDPadButton(string name, string label, Vector2 anchoredOffset, float size, Vector2Int direction)
        {
            var btnGo = new GameObject(name, typeof(RectTransform));
            var rect = btnGo.GetComponent<RectTransform>();
            rect.SetParent(_dpadRoot.transform, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredOffset;
            rect.sizeDelta = new Vector2(size, size);

            var image = btnGo.AddComponent<Image>();
            image.color = new Color(0.26f, 0.11f, 0.36f, 0.72f);

            var button = btnGo.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.26f, 0.11f, 0.36f, 0.72f);
            colors.highlightedColor = new Color(0.42f, 0.18f, 0.55f, 0.85f);
            colors.pressedColor = new Color(0.92f, 0.74f, 0.22f, 0.95f);
            button.colors = colors;
            button.targetGraphic = image;

            var holdHandler = btnGo.AddComponent<DPadHoldButton>();
            holdHandler.Setup(direction, OnDPadPressed, OnDPadReleased);

            WonkaUiFactory.CreateText(
                "Label",
                rect,
                _uiFont,
                label,
                32,
                TextAnchor.MiddleCenter,
                new Color(1f, 0.88f, 0.38f, 1f),
                Vector2.zero,
                Vector2.one,
                bestFit: false,
                withOutline: false);
        }

        private sealed class DPadHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            private Vector2Int _direction;
            private Action<Vector2Int> _onDown;
            private Action<Vector2Int> _onUp;

            public void Setup(Vector2Int direction, Action<Vector2Int> onDown, Action<Vector2Int> onUp)
            {
                _direction = direction;
                _onDown = onDown;
                _onUp = onUp;
            }

            public void OnPointerDown(PointerEventData eventData) => _onDown?.Invoke(_direction);
            public void OnPointerUp(PointerEventData eventData) => _onUp?.Invoke(_direction);
            public void OnPointerExit(PointerEventData eventData) => _onUp?.Invoke(_direction);
        }
    }
}
