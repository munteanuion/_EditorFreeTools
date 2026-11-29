using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD
{
    /// <summary>
    /// Immutable, precomputed distance band table. Pure logic with no scene access, so it can be tested directly.
    /// </summary>
    public sealed class FreeAnimatorLODTable
    {
        public const float DefaultHysteresis = 0.15f;

        private const float MaxHysteresis = 0.9f;

        private static FreeAnimatorLODTable _default;

        private readonly FreeAnimatorLODTier[] _tiers;
        private readonly float[] _startSquared;
        private readonly float[] _farBoundarySquared;
        private readonly float[] _nearBoundarySquared;

        public static FreeAnimatorLODTable Default
        {
            get
            {
                if (_default == null)
                {
                    _default = new FreeAnimatorLODTable(FreeAnimatorLODTier.CreateDefaultSet(), DefaultHysteresis);
                }

                return _default;
            }
        }

        public int Count => _tiers.Length;

        public bool IsEmpty => _tiers.Length == 0;

        public FreeAnimatorLODTable(FreeAnimatorLODTier[] source, float hysteresis)
        {
            int count = source == null ? 0 : source.Length;
            _tiers = new FreeAnimatorLODTier[count];

            for (int i = 0; i < count; i++)
            {
                FreeAnimatorLODTier tier = source[i];
                tier.startDistance = Mathf.Max(0f, tier.startDistance);
                tier.updateInterval = Mathf.Max(0, tier.updateInterval);
                _tiers[i] = tier;
            }

            SortTiersInPlace(_tiers);

            float clampedHysteresis = Mathf.Clamp(hysteresis, 0f, MaxHysteresis);
            float farScale = 1f + clampedHysteresis;
            float nearScale = 1f - clampedHysteresis;

            _startSquared = new float[count];
            _farBoundarySquared = new float[count];
            _nearBoundarySquared = new float[count];

            for (int i = 0; i < count; i++)
            {
                float start = _tiers[i].startDistance;
                float far = start * farScale;
                float near = start * nearScale;
                _startSquared[i] = start * start;
                _farBoundarySquared[i] = far * far;
                _nearBoundarySquared[i] = near * near;
            }
        }

        public FreeAnimatorLODTier GetTier(int index)
        {
            return index >= 0 && index < _tiers.Length ? _tiers[index] : default;
        }

        /// <summary>
        /// Resolves the band for a squared distance, keeping the current band inside the hysteresis margin.
        /// </summary>
        public int ResolveTierIndex(float distanceSquared, int currentIndex)
        {
            int count = _tiers.Length;
            if (count == 0)
            {
                return -1;
            }

            if (float.IsNaN(distanceSquared))
            {
                return currentIndex >= 0 && currentIndex < count ? currentIndex : 0;
            }

            int rawIndex = 0;
            while (rawIndex + 1 < count && distanceSquared >= _startSquared[rawIndex + 1])
            {
                rawIndex++;
            }

            if (currentIndex < 0 || currentIndex >= count || rawIndex == currentIndex)
            {
                return rawIndex;
            }

            if (rawIndex > currentIndex)
            {
                return distanceSquared >= _farBoundarySquared[currentIndex + 1] ? rawIndex : currentIndex;
            }

            return distanceSquared <= _nearBoundarySquared[currentIndex] ? rawIndex : currentIndex;
        }

        public static void SortTiersInPlace(FreeAnimatorLODTier[] tiers)
        {
            if (tiers == null)
            {
                return;
            }

            for (int i = 1; i < tiers.Length; i++)
            {
                FreeAnimatorLODTier value = tiers[i];
                int j = i - 1;
                while (j >= 0 && tiers[j].startDistance > value.startDistance)
                {
                    tiers[j + 1] = tiers[j];
                    j--;
                }

                tiers[j + 1] = value;
            }
        }
    }
}
