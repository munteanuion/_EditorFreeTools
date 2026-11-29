using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD
{
    /// <summary>
    /// Registers an animated character with the Free Animator LOD system and applies the band
    /// that matches its distance to the manager camera.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Free Tools/Free Animator LOD Object")]
    [HelpURL("https://github.com/munteanuion/_EditorFreeTools#free-animator-lod")]
    public sealed class FreeAnimatorLODObject : MonoBehaviour
    {
        private const int GizmoCircleSegments = 32;

        private static readonly Color NearTierGizmoColor = new Color(0.2f, 0.9f, 0.3f);
        private static readonly Color FarTierGizmoColor = new Color(0.95f, 0.25f, 0.2f);

        [SerializeField] private Animator _animator;
        [SerializeField] private Transform _trackedTransform;
        [SerializeField] private SkinnedMeshRenderer[] _renderers;
        [Tooltip("Optional profile for this object only. When empty, the manager profile (or the built-in defaults) is used.")]
        [SerializeField] private FreeAnimatorLODProfile _profileOverride;
        [Tooltip("Throttle the animator evaluation and compensate its speed so animation time stays correct.")]
        [SerializeField] private bool _controlFrameRate = true;
        [Tooltip("Apply the band skin quality to the tracked SkinnedMeshRenderers.")]
        [SerializeField] private bool _controlSkinQuality = true;

        private FreeAnimatorLODTable _table;
        private FreeAnimatorLODCullingMode _cullingMode = FreeAnimatorLODCullingMode.KeepCurrent;
        private bool _controlled;
        private bool _animatorActive;
        private bool _renderersHidden;
        private bool _hasAppliedQuality;
        private bool _originalAnimatorEnabled;
        private AnimatorCullingMode _originalCullingMode;
        private SkinQuality _appliedQuality;
        private SkinQuality[] _originalQualities;
        private bool[] _hiddenBySystem;
        private int _currentTierIndex = -1;
        private int _currentInterval;
        private int _intervalCountdown;
        private int _recheckCountdown;
        private int _recheckInterval = 1;
        private int _recheckPhase;
        private int _appliedInterval = 1;
        private float _baseSpeed;
        private float _appliedSpeed;
        private float _lastDistanceSquared;

        public Animator TrackedAnimator => _animator;

        public SkinnedMeshRenderer[] TrackedRenderers => _renderers;

        public FreeAnimatorLODProfile ProfileOverride => _profileOverride;

        public bool IsControlled => _controlled;

        public int CurrentTierIndex => _currentTierIndex;

        public int CurrentUpdateInterval => _currentInterval;

        public float LastDistance => _lastDistanceSquared > 0f ? Mathf.Sqrt(_lastDistanceSquared) : 0f;

        /// <summary>
        /// Number of tracked renderer entries that are missing or inactive in the character hierarchy.
        /// </summary>
        public int InvalidRendererCount
        {
            get
            {
                if (_renderers == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < _renderers.Length; i++)
                {
                    SkinnedMeshRenderer renderer = _renderers[i];
                    if (renderer == null || !IsRendererActiveInHierarchy(renderer))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        private void Awake()
        {
            AutoResolveReferences();
        }

        private void Reset()
        {
            AutoResolveReferences();
        }

        private void OnEnable()
        {
            FreeAnimatorLODManager.RegisterObject(this);
        }

        private void OnDisable()
        {
            FreeAnimatorLODManager.UnregisterObject(this);
            EndControl();
        }

        /// <summary>
        /// Fills missing animator, tracking transform, and renderer references from the hierarchy.
        /// </summary>
        public void AutoResolveReferences()
        {
            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
                if (_animator == null)
                {
                    _animator = GetComponentInChildren<Animator>(true);
                }
            }

            if (_trackedTransform == null)
            {
                _trackedTransform = transform;
            }

            RemoveInvalidRenderers();

            if (_renderers == null || _renderers.Length == 0)
            {
                _renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                RemoveInvalidRenderers();
            }

            CacheRuntimeBuffers();
        }

        internal void BeginControl(FreeAnimatorLODTable managerTable, int recheckInterval, FreeAnimatorLODCullingMode cullingMode, int recheckPhase)
        {
            _table = _profileOverride != null ? _profileOverride.BuildTable() : managerTable;
            _recheckInterval = Mathf.Max(1, recheckInterval);
            _recheckPhase = Mathf.Max(0, recheckPhase);

            if (_controlled)
            {
                return;
            }

            _controlled = true;
            _cullingMode = cullingMode;
            _currentTierIndex = -1;
            _currentInterval = 0;
            _intervalCountdown = 0;
            _recheckCountdown = Mathf.Max(1, _recheckPhase % _recheckInterval + 1);
            _renderersHidden = false;
            _hasAppliedQuality = false;
            _lastDistanceSquared = 0f;

            if (_animator != null)
            {
                _originalAnimatorEnabled = _animator.enabled;
                _originalCullingMode = _animator.cullingMode;
                _baseSpeed = _animator.speed;
                _appliedSpeed = _baseSpeed;
                _appliedInterval = 1;
                _animatorActive = _originalAnimatorEnabled;
                ApplyCullingMode();
            }

            RemoveInvalidRenderers();
            CacheRuntimeBuffers();
            CacheRendererOriginals();
        }

        internal void Rebind(FreeAnimatorLODTable managerTable, int recheckInterval, FreeAnimatorLODCullingMode cullingMode, int recheckPhase)
        {
            if (!_controlled)
            {
                BeginControl(managerTable, recheckInterval, cullingMode, recheckPhase);
                return;
            }

            _table = _profileOverride != null ? _profileOverride.BuildTable() : managerTable;
            _recheckInterval = Mathf.Max(1, recheckInterval);
            _recheckPhase = Mathf.Max(0, recheckPhase);
            _currentTierIndex = -1;
            _intervalCountdown = 0;
            _recheckCountdown = 1;
            UpdateCullingMode(cullingMode);
        }

        internal void EndControl()
        {
            if (!_controlled)
            {
                return;
            }

            _controlled = false;

            if (_controlFrameRate)
            {
                RestoreAnimatorMotion();
            }

            RestoreRendererQualities();
            SetRenderersHidden(false);

            if (_animator != null && _cullingMode != FreeAnimatorLODCullingMode.KeepCurrent)
            {
                _animator.cullingMode = _originalCullingMode;
            }

            _renderersHidden = false;
            _currentTierIndex = -1;
            _currentInterval = 0;
            _intervalCountdown = 0;
            _recheckCountdown = 0;
            _lastDistanceSquared = 0f;
        }

        internal void Tick(Vector3 cameraPosition)
        {
            if (!_controlled)
            {
                return;
            }

            _recheckCountdown--;
            if (_recheckCountdown <= 0)
            {
                _recheckCountdown = _recheckInterval;
                RecheckDistance(cameraPosition);
            }

            if (!_controlFrameRate)
            {
                return;
            }

            if (_renderersHidden || _currentTierIndex < 0 || _currentInterval <= 0)
            {
                SetAnimatorActive(false);
                return;
            }

            if (_intervalCountdown <= 0)
            {
                _intervalCountdown = _currentInterval - 1;
                SetAnimatorActive(true);
                ApplySpeed(_currentInterval);
                return;
            }

            _intervalCountdown--;
            SetAnimatorActive(false);
        }

        private void RecheckDistance(Vector3 cameraPosition)
        {
            Transform tracked = _trackedTransform != null ? _trackedTransform : transform;
            if (tracked == null || _table == null || _table.IsEmpty)
            {
                return;
            }

            Vector3 delta = tracked.position - cameraPosition;
            float distanceSquared = delta.sqrMagnitude;
            if (float.IsNaN(distanceSquared))
            {
                return;
            }

            _lastDistanceSquared = distanceSquared;

            int tierIndex = _table.ResolveTierIndex(distanceSquared, _currentTierIndex);
            if (tierIndex < 0 || tierIndex == _currentTierIndex)
            {
                return;
            }

            ApplyTier(tierIndex);
        }

        private void ApplyTier(int tierIndex)
        {
            FreeAnimatorLODTier tier = _table.GetTier(tierIndex);
            _currentTierIndex = tierIndex;
            _currentInterval = tier.updateInterval;
            _intervalCountdown = 0;

            if (_controlSkinQuality)
            {
                ApplySkinQuality(tier.skinQuality);
            }

            SetRenderersHidden(tier.hideRenderers);
        }

        private void ApplySkinQuality(SkinQuality quality)
        {
            if (_hasAppliedQuality && _appliedQuality == quality)
            {
                return;
            }

            _hasAppliedQuality = true;
            _appliedQuality = quality;

            if (_renderers == null)
            {
                return;
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                SkinnedMeshRenderer renderer = _renderers[i];
                if (renderer != null)
                {
                    renderer.quality = quality;
                }
            }
        }

        private void RestoreRendererQualities()
        {
            if (!_hasAppliedQuality || _renderers == null || _originalQualities == null)
            {
                _hasAppliedQuality = false;
                return;
            }

            int count = Mathf.Min(_renderers.Length, _originalQualities.Length);
            for (int i = 0; i < count; i++)
            {
                SkinnedMeshRenderer renderer = _renderers[i];
                if (renderer != null)
                {
                    renderer.quality = _originalQualities[i];
                }
            }

            _hasAppliedQuality = false;
        }

        private void SetRenderersHidden(bool hide)
        {
            if (hide == _renderersHidden || _renderers == null || _hiddenBySystem == null)
            {
                return;
            }

            _renderersHidden = hide;
            int count = Mathf.Min(_renderers.Length, _hiddenBySystem.Length);

            if (hide)
            {
                for (int i = 0; i < count; i++)
                {
                    SkinnedMeshRenderer renderer = _renderers[i];
                    if (renderer != null && renderer.enabled)
                    {
                        _hiddenBySystem[i] = true;
                        renderer.enabled = false;
                    }
                }

                return;
            }

            for (int i = 0; i < count; i++)
            {
                if (!_hiddenBySystem[i])
                {
                    continue;
                }

                _hiddenBySystem[i] = false;
                SkinnedMeshRenderer renderer = _renderers[i];
                if (renderer != null)
                {
                    renderer.enabled = true;
                }
            }
        }

        private void SetAnimatorActive(bool active)
        {
            if (_animator == null || _animatorActive == active)
            {
                return;
            }

            _animatorActive = active;
            _animator.enabled = active;
        }

        private void ApplySpeed(int interval)
        {
            if (_animator == null)
            {
                return;
            }

            float currentSpeed = _animator.speed;
            if (!Mathf.Approximately(currentSpeed, _appliedSpeed))
            {
                // Another script changed the speed (pause, slow motion): adopt it as the effective speed.
                _baseSpeed = _appliedInterval > 0 ? currentSpeed / _appliedInterval : currentSpeed;
            }

            _appliedInterval = interval;
            _appliedSpeed = _baseSpeed * interval;
            _animator.speed = _appliedSpeed;
        }

        private void RestoreAnimatorMotion()
        {
            if (_animator == null)
            {
                return;
            }

            _animator.speed = _baseSpeed;
            _animator.enabled = _originalAnimatorEnabled;
            _animatorActive = _originalAnimatorEnabled;
            _appliedInterval = 1;
            _appliedSpeed = _baseSpeed;
        }

        private void UpdateCullingMode(FreeAnimatorLODCullingMode cullingMode)
        {
            _cullingMode = cullingMode;
            if (_animator != null)
            {
                ApplyCullingMode();
            }
        }

        private void ApplyCullingMode()
        {
            switch (_cullingMode)
            {
                case FreeAnimatorLODCullingMode.AlwaysAnimate:
                    _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    break;
                case FreeAnimatorLODCullingMode.CullUpdateTransforms:
                    _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    break;
                case FreeAnimatorLODCullingMode.CullCompletely:
                    _animator.cullingMode = AnimatorCullingMode.CullCompletely;
                    break;
                default:
                    _animator.cullingMode = _originalCullingMode;
                    break;
            }
        }

        private void RemoveInvalidRenderers()
        {
            if (_renderers == null || _renderers.Length == 0)
            {
                return;
            }

            int invalidCount = 0;
            for (int i = 0; i < _renderers.Length; i++)
            {
                SkinnedMeshRenderer renderer = _renderers[i];
                if (renderer == null || !IsRendererActiveInHierarchy(renderer))
                {
                    invalidCount++;
                }
            }

            if (invalidCount == 0)
            {
                return;
            }

            SkinnedMeshRenderer[] compacted = new SkinnedMeshRenderer[_renderers.Length - invalidCount];
            int writeIndex = 0;

            for (int i = 0; i < _renderers.Length; i++)
            {
                SkinnedMeshRenderer renderer = _renderers[i];
                if (renderer != null && IsRendererActiveInHierarchy(renderer))
                {
                    compacted[writeIndex] = renderer;
                    writeIndex++;
                }
            }

            _renderers = compacted;
        }

        private bool IsRendererActiveInHierarchy(SkinnedMeshRenderer renderer)
        {
            Transform root = transform;
            Transform current = renderer.transform;

            while (current != null && current != root)
            {
                if (!current.gameObject.activeSelf)
                {
                    return false;
                }

                current = current.parent;
            }

            // The character root's own active state is irrelevant: the component can be configured while the character is off.
            return current == root || renderer.gameObject.activeInHierarchy;
        }

        private void CacheRuntimeBuffers()
        {
            int count = _renderers == null ? 0 : _renderers.Length;

            if (_originalQualities == null || _originalQualities.Length != count)
            {
                _originalQualities = new SkinQuality[count];
            }

            if (_hiddenBySystem == null || _hiddenBySystem.Length != count)
            {
                _hiddenBySystem = new bool[count];
            }
        }

        private void CacheRendererOriginals()
        {
            if (_renderers == null || _originalQualities == null)
            {
                return;
            }

            int count = Mathf.Min(_renderers.Length, _originalQualities.Length);
            for (int i = 0; i < count; i++)
            {
                SkinnedMeshRenderer renderer = _renderers[i];
                _originalQualities[i] = renderer != null ? renderer.quality : SkinQuality.Auto;
                _hiddenBySystem[i] = false;
            }
        }

        private void OnValidate()
        {
            if (!Application.isPlaying || !_controlled)
            {
                return;
            }

            if (!_controlFrameRate)
            {
                RestoreAnimatorMotion();
            }

            if (!_controlSkinQuality)
            {
                RestoreRendererQualities();
            }

            _currentTierIndex = -1;
            _recheckCountdown = 1;
        }

        private void OnDrawGizmosSelected()
        {
            FreeAnimatorLODTable table = _table;
            if (table == null || table.IsEmpty)
            {
                table = _profileOverride != null ? _profileOverride.BuildTable() : FreeAnimatorLODTable.Default;
            }

            if (table == null || table.IsEmpty)
            {
                return;
            }

            Transform cameraTransform = null;
            FreeAnimatorLODManager manager = FreeAnimatorLODManager.Instance;
            if (manager != null)
            {
                cameraTransform = manager.CameraTransform;
            }

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            if (cameraTransform == null)
            {
                return;
            }

            Vector3 cameraPosition = cameraTransform.position;
            Vector3 objectPosition = transform.position;

            Gizmos.color = TierGizmoColor(_currentTierIndex, table.Count);
            Gizmos.DrawLine(cameraPosition, objectPosition);

            for (int i = 1; i < table.Count; i++)
            {
                float radius = table.GetTier(i).startDistance;
                if (radius <= 0f)
                {
                    continue;
                }

                Gizmos.color = TierGizmoColor(i, table.Count);
                DrawHorizontalCircle(cameraPosition, radius);
            }
        }

        private static Color TierGizmoColor(int tierIndex, int tierCount)
        {
            float t = tierCount <= 1 ? 0f : Mathf.Clamp01(tierIndex / (float)(tierCount - 1));
            return Color.Lerp(NearTierGizmoColor, FarTierGizmoColor, t);
        }

        private static void DrawHorizontalCircle(Vector3 center, float radius)
        {
            float step = Mathf.PI * 2f / GizmoCircleSegments;
            Vector3 previous = center + new Vector3(radius, 0f, 0f);

            for (int i = 1; i <= GizmoCircleSegments; i++)
            {
                float angle = step * i;
                Vector3 current = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(previous, current);
                previous = current;
            }
        }
    }
}
