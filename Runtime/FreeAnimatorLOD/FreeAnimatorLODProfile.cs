using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD
{
    /// <summary>
    /// Distance bands shared by every Free Animator LOD object that uses this profile.
    /// </summary>
    [CreateAssetMenu(fileName = "FreeAnimatorLODProfile", menuName = "Free Tools/Free Animator LOD Profile")]
    public sealed class FreeAnimatorLODProfile : ScriptableObject
    {
        [SerializeField] private FreeAnimatorLODTier[] _tiers = FreeAnimatorLODTier.CreateDefaultSet();
        [SerializeField, Range(0f, 0.9f)] private float _hysteresis = FreeAnimatorLODTable.DefaultHysteresis;

        public FreeAnimatorLODTier[] Tiers => _tiers;

        public float Hysteresis => _hysteresis;

        public FreeAnimatorLODTable BuildTable()
        {
            return new FreeAnimatorLODTable(_tiers, _hysteresis);
        }

        public void SortTiers()
        {
            FreeAnimatorLODTable.SortTiersInPlace(_tiers);
        }

        public void ResetToDefaults()
        {
            _tiers = FreeAnimatorLODTier.CreateDefaultSet();
            _hysteresis = FreeAnimatorLODTable.DefaultHysteresis;
        }

        private void OnValidate()
        {
            _hysteresis = Mathf.Clamp(_hysteresis, 0f, 0.9f);
        }
    }
}
