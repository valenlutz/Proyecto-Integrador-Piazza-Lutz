using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using UnityEngine;
using UnityEngine.UI;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Pools and animates floating enemy damage popups on the HUD canvas.
    /// </summary>
    internal sealed class DamagePopupController
    {
        private const float EnterDuration = 0.4f;
        private const float HoldDuration = 0.7f;
        private const float ExitDuration = 0.3f;
        private const float TotalDuration = EnterDuration + HoldDuration + ExitDuration;

        private readonly List<DamagePopupEntry> _pool = new List<DamagePopupEntry>();
        private readonly RectTransform _root;
        private readonly Font _uiFont;

        public DamagePopupController(RectTransform root, Font uiFont)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _uiFont = uiFont;
        }

        public void Show(GridPos position, int damage, Camera camera)
        {
            if (damage <= 0 || _root == null)
            {
                return;
            }

            DamagePopupEntry entry = GetOrCreatePopup();
            entry.IsActive = true;
            entry.Elapsed = 0f;
            entry.GridPosition = position;
            entry.HorizontalJitter = UnityEngine.Random.Range(-0.18f, 0.18f);
            entry.Label.text = damage.ToString();
            entry.Root.SetActive(true);
            ApplyPopupVisuals(entry, camera);
        }

        public void Tick(float deltaTime, Camera camera)
        {
            if (_pool.Count == 0)
            {
                return;
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                DamagePopupEntry entry = _pool[i];
                if (!entry.IsActive)
                {
                    continue;
                }

                entry.Elapsed += deltaTime;
                if (entry.Elapsed >= TotalDuration)
                {
                    entry.IsActive = false;
                    entry.Root.SetActive(false);
                    continue;
                }

                ApplyPopupVisuals(entry, camera);
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                _pool[i].IsActive = false;
                if (_pool[i].Root != null)
                {
                    _pool[i].Root.SetActive(false);
                }
            }
        }

        private DamagePopupEntry GetOrCreatePopup()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (!_pool[i].IsActive)
                {
                    return _pool[i];
                }
            }

            var go = new GameObject($"DamagePopup_{_pool.Count}", typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(_root, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(180f, 64f);

            var label = go.AddComponent<Text>();
            label.font = _uiFont;
            label.fontSize = 18;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.color = new Color(0.95f, 0.12f, 0.12f, 1f);

            var outlineA = go.AddComponent<Outline>();
            outlineA.effectColor = Color.white;
            outlineA.effectDistance = new Vector2(0.5f, -0.5f);

            var outlineB = go.AddComponent<Outline>();
            outlineB.effectColor = Color.white;
            outlineB.effectDistance = new Vector2(-0.5f, 0.5f);

            var entry = new DamagePopupEntry
            {
                Root = go,
                Rect = rect,
                Label = label,
                OutlineA = outlineA,
                OutlineB = outlineB
            };

            go.SetActive(false);
            _pool.Add(entry);
            return entry;
        }

        private void ApplyPopupVisuals(DamagePopupEntry entry, Camera camera)
        {
            float elapsed = entry.Elapsed;
            float alpha;
            float scale;
            float riseOffset;

            if (elapsed < EnterDuration)
            {
                float t = Mathf.Clamp01(elapsed / EnterDuration);
                float easeOut = 1f - (1f - t) * (1f - t);
                alpha = easeOut;
                scale = t < 0.65f
                    ? Mathf.Lerp(0.55f, 1.15f, t / 0.65f)
                    : Mathf.Lerp(1.15f, 1.0f, (t - 0.65f) / 0.35f);
                riseOffset = 0.25f * easeOut;
            }
            else if (elapsed < EnterDuration + HoldDuration)
            {
                alpha = 1f;
                scale = 1.0f;
                riseOffset = 0.25f;
            }
            else
            {
                float exitElapsed = elapsed - (EnterDuration + HoldDuration);
                float t = Mathf.Clamp01(exitElapsed / ExitDuration);
                alpha = 1f - t;
                scale = Mathf.Lerp(1.0f, 0.88f, t);
                riseOffset = 0.25f + 0.25f * t;
            }

            entry.Label.color = new Color(0.95f, 0.12f, 0.12f, alpha);
            var whiteOutline = new Color(1f, 1f, 1f, alpha);
            entry.OutlineA.effectColor = whiteOutline;
            entry.OutlineB.effectColor = whiteOutline;
            entry.Rect.localScale = new Vector3(scale, scale, 1f);

            Camera cam = camera != null ? camera : Camera.main;
            if (cam != null && _root != null)
            {
                Vector3 worldPos = new Vector3(
                    entry.GridPosition.x + entry.HorizontalJitter,
                    entry.GridPosition.y + 0.55f + riseOffset,
                    0f);
                Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _root,
                    screenPos,
                    null,
                    out Vector2 localPos))
                {
                    entry.Rect.anchoredPosition = localPos;
                }
            }
        }

        private sealed class DamagePopupEntry
        {
            public GameObject Root;
            public RectTransform Rect;
            public Text Label;
            public Outline OutlineA;
            public Outline OutlineB;
            public GridPos GridPosition;
            public float HorizontalJitter;
            public float Elapsed;
            public bool IsActive;
        }
    }
}
