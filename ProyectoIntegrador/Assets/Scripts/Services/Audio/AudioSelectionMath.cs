using System;

namespace IncrementalExplosions.Services
{
    public sealed class ShuffleBagSelector
    {
        private readonly int _count;
        private readonly Random _rng;
        private readonly int[] _order;
        private int _cursor;
        private int _lastReturned = -1;

        public int Count => _count;

        public ShuffleBagSelector(int count, Random rng = null)
        {
            _count = Math.Max(0, count);
            _rng = rng ?? new Random();
            _order = _count > 0 ? new int[_count] : Array.Empty<int>();
            _cursor = _count;
        }

        public int NextIndex()
        {
            if (_count <= 0)
            {
                return -1;
            }

            if (_count == 1)
            {
                _lastReturned = 0;
                return 0;
            }

            if (_cursor >= _count)
            {
                Refill();
            }

            int index = _order[_cursor++];
            _lastReturned = index;
            return index;
        }

        public void Reset()
        {
            _cursor = _count;
            _lastReturned = -1;
        }

        private void Refill()
        {
            for (int i = 0; i < _count; i++)
            {
                _order[i] = i;
            }

            for (int i = _count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                int tmp = _order[i];
                _order[i] = _order[j];
                _order[j] = tmp;
            }

            if (_lastReturned >= 0 && _order[0] == _lastReturned)
            {
                int swapIndex = 1 + _rng.Next(_count - 1);
                int tmp = _order[0];
                _order[0] = _order[swapIndex];
                _order[swapIndex] = tmp;
            }

            _cursor = 0;
        }
    }

    public sealed class CoinComboTracker
    {
        private float _lastPickupTime = float.NegativeInfinity;
        private int _comboCount;

        public int ComboCount => _comboCount;

        public float AdvanceComboPitch(
            float currentTimeSeconds,
            float windowSeconds = 0.90f,
            float step = 0.04f,
            float maxBonus = 0.28f)
        {
            float safeWindow = Math.Max(0f, windowSeconds);
            float safeStep = Math.Max(0f, step);
            float safeMaxBonus = Math.Max(0f, maxBonus);

            float elapsed = currentTimeSeconds - _lastPickupTime;
            if (elapsed >= 0f && elapsed <= safeWindow)
            {
                _comboCount++;
            }
            else
            {
                _comboCount = 0;
            }

            _lastPickupTime = currentTimeSeconds;
            float bonus = Math.Min(safeMaxBonus, _comboCount * safeStep);
            return 1.0f + bonus;
        }

        public void Reset()
        {
            _lastPickupTime = float.NegativeInfinity;
            _comboCount = 0;
        }
    }

    public static class CritAudioBurstCalculator
    {
        public static float ComputeCritPitch(int simultaneousHitCount)
        {
            int extraHits = Math.Max(0, simultaneousHitCount - 1);
            return 1.0f + Math.Min(0.24f, 0.055f * extraHits);
        }

        public static float ComputeCritVolumeScale(int simultaneousHitCount)
        {
            int extraHits = Math.Max(0, simultaneousHitCount - 1);
            return Math.Min(1.20f, 0.95f + 0.06f * extraHits);
        }

        public static int ComputeStaggeredChimeCount(int simultaneousHitCount)
        {
            if (simultaneousHitCount <= 1)
            {
                return 1;
            }

            return simultaneousHitCount >= 3 ? 3 : simultaneousHitCount;
        }
    }
}
