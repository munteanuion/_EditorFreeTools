using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD
{
    /// <summary>
    /// One distance band of the Free Animator LOD system. Distances are measured from the manager camera.
    /// </summary>
    [System.Serializable]
    public struct FreeAnimatorLODTier
    {
        [Tooltip("Distance, in meters, where this band starts. The first band starts at 0; the last band continues past its start distance.")]
        [Min(0f)] public float startDistance;

        [Tooltip("Evaluate the animator once every N frames (1 = every frame, 2 = every second frame, and so on). 0 keeps the animator stopped.")]
        [Min(0)] public int updateInterval;

        [Tooltip("Skin quality applied to the tracked SkinnedMeshRenderers while this band is active.")]
        public SkinQuality skinQuality;

        [Tooltip("Disable the tracked SkinnedMeshRenderers while this band is active. Stops skinning and rendering; the animator is not evaluated either. Use it for the most distant band.")]
        public bool hideRenderers;

        public FreeAnimatorLODTier(float startDistance, int updateInterval, SkinQuality skinQuality, bool hideRenderers)
        {
            this.startDistance = startDistance;
            this.updateInterval = updateInterval;
            this.skinQuality = skinQuality;
            this.hideRenderers = hideRenderers;
        }

        public static FreeAnimatorLODTier[] CreateDefaultSet()
        {
            return new[]
            {
                new FreeAnimatorLODTier(0f, 1, SkinQuality.Auto, false),
                new FreeAnimatorLODTier(10f, 2, SkinQuality.Bone4, false),
                new FreeAnimatorLODTier(25f, 4, SkinQuality.Bone2, false),
                new FreeAnimatorLODTier(45f, 6, SkinQuality.Bone2, false),
                new FreeAnimatorLODTier(80f, 10, SkinQuality.Bone1, false),
                new FreeAnimatorLODTier(150f, 0, SkinQuality.Bone1, true)
            };
        }
    }
}
