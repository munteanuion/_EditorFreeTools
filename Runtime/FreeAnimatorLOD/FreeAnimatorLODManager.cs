using System.Collections.Generic;
using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD
{
    /// <summary>
    /// How the manager should drive Animator.cullingMode while the LOD system is active.
    /// </summary>
    public enum FreeAnimatorLODCullingMode
    {
        KeepCurrent = 0,
        AlwaysAnimate = 1,
        CullUpdateTransforms = 2,
        CullCompletely = 3
    }

    /// <summary>
    /// Central update loop for the Free Animator LOD system. A manager is created automatically
    /// when the first FreeAnimatorLODObject is enabled, so no scene setup is required.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Free Tools/Free Animator LOD Manager")]
    [HelpURL("https://github.com/munteanuion/_EditorFreeTools#free-animator-lod")]
    public sealed class FreeAnimatorLODManager : MonoBehaviour
    {
        public const int DefaultRecheckIntervalFrames = 6;

        private const string AutoManagerName = "[FreeAnimatorLOD] (Auto)";
        private const int CameraRefreshIntervalFrames = 60;

        private static FreeAnimatorLODManager _instance;

        [SerializeField] private FreeAnimatorLODProfile _profile;
        [Tooltip("Camera transform used for distance checks. When empty, Camera.main is used.")]
        [SerializeField] private Transform _cameraTransform;
        [Tooltip("Start the system automatically when the manager awakes.")]
        [SerializeField] private bool _runOnStart = true;
        [Tooltip("How often each object re-checks its distance, in frames. Higher values are cheaper but react slower.")]
        [SerializeField, Min(1)] private int _recheckIntervalFrames = DefaultRecheckIntervalFrames;
        [Tooltip("Keeps the Animator's own culling setting untouched by default. Culling modes cut offscreen cost but stop offscreen root motion.")]
        [SerializeField] private FreeAnimatorLODCullingMode _cullingMode = FreeAnimatorLODCullingMode.KeepCurrent;

        private readonly List<FreeAnimatorLODObject> _objects = new List<FreeAnimatorLODObject>(64);
        private FreeAnimatorLODTable _table;
        private Transform _resolvedCamera;
        private bool _running;
        private bool _isAutoCreated;
        private bool _cameraWarningLogged;
        private int _cameraRefreshCountdown;

        public static FreeAnimatorLODManager Instance => _instance;

        public bool IsRunning => _running;

        public int RegisteredCount => _objects.Count;

        public int RecheckIntervalFrames => _recheckIntervalFrames;

        public FreeAnimatorLODCullingMode CullingMode => _cullingMode;

        public FreeAnimatorLODTable Table => _table;

        public Transform CameraTransform => ResolveCamera();

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                BuildTable();
                _running = _runOnStart;
                return;
            }

            if (_instance == this)
            {
                return;
            }

            FreeAnimatorLODManager previous = _instance;
            if (!previous._isAutoCreated)
            {
                Debug.LogWarning($"[FreeAnimatorLOD] A manager already exists on '{previous.name}'. The duplicate manager on '{name}' is disabled.", this);
                enabled = false;
                return;
            }

            _objects.AddRange(previous._objects);
            previous._objects.Clear();
            _running = previous._running;
            previous._isAutoCreated = false;
            _instance = this;
            previous.enabled = false;
            Destroy(previous.gameObject);
            BuildTable();

            if (_running)
            {
                RebindObjects();
            }
        }

        private void OnEnable()
        {
            if (_instance != this || !_running)
            {
                return;
            }

            BindObjects();
        }

        private void OnDisable()
        {
            if (_instance != this)
            {
                return;
            }

            ReleaseObjects();
        }

        private void OnDestroy()
        {
            if (_instance != this)
            {
                return;
            }

            ReleaseObjects();
            _objects.Clear();
            _instance = null;
        }

        private void Update()
        {
            if (!_running)
            {
                return;
            }

            Transform cameraTransform = ResolveCamera();
            if (cameraTransform == null)
            {
                return;
            }

            ProcessObjects(cameraTransform.position);
        }

        /// <summary>
        /// Enables the system and starts controlling every registered object.
        /// </summary>
        public void EnableSystem()
        {
            if (_running)
            {
                return;
            }

            EnsureTable();
            _running = true;
            BindObjects();
        }

        /// <summary>
        /// Stops the system and restores every registered object to its original animator state.
        /// </summary>
        public void DisableSystem()
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            ReleaseObjects();
        }

        public void SetProfile(FreeAnimatorLODProfile profile)
        {
            _profile = profile;
            BuildTable();

            if (_running)
            {
                RebindObjects();
            }
        }

        public void SetCamera(Camera camera)
        {
            SetCamera(camera != null ? camera.transform : null);
        }

        public void SetCamera(Transform cameraTransform)
        {
            _cameraTransform = cameraTransform;
            _resolvedCamera = null;
            _cameraRefreshCountdown = 0;
        }

        /// <summary>
        /// Rebuilds the band table and pushes the current settings to every registered object.
        /// </summary>
        public void RefreshSettings()
        {
            _recheckIntervalFrames = Mathf.Max(1, _recheckIntervalFrames);
            BuildTable();

            if (_running)
            {
                RebindObjects();
            }
        }

        internal void AddObject(FreeAnimatorLODObject lodObject)
        {
            if (lodObject == null || _objects.Contains(lodObject))
            {
                return;
            }

            _objects.Add(lodObject);

            if (_running)
            {
                EnsureTable();
                int recheckInterval = Mathf.Max(1, _recheckIntervalFrames);
                lodObject.BeginControl(_table, recheckInterval, _cullingMode, (_objects.Count - 1) % recheckInterval);
            }
        }

        internal void RemoveObject(FreeAnimatorLODObject lodObject)
        {
            if (lodObject == null)
            {
                return;
            }

            _objects.Remove(lodObject);
        }

        internal void ProcessObjects(Vector3 cameraPosition)
        {
            for (int i = _objects.Count - 1; i >= 0; i--)
            {
                FreeAnimatorLODObject lodObject = _objects[i];
                if (lodObject == null)
                {
                    _objects.RemoveAt(i);
                    continue;
                }

                lodObject.Tick(cameraPosition);
            }
        }

        internal static void RegisterObject(FreeAnimatorLODObject lodObject)
        {
            FreeAnimatorLODManager manager = _instance;
            if (manager == null)
            {
                manager = CreateAutoManager();
            }

            manager.AddObject(lodObject);
        }

        internal static void UnregisterObject(FreeAnimatorLODObject lodObject)
        {
            FreeAnimatorLODManager manager = _instance;
            if (manager != null)
            {
                manager.RemoveObject(lodObject);
            }
        }

        private static FreeAnimatorLODManager CreateAutoManager()
        {
            GameObject managerObject = new GameObject(AutoManagerName);
            Object.DontDestroyOnLoad(managerObject);
            FreeAnimatorLODManager manager = managerObject.AddComponent<FreeAnimatorLODManager>();
            manager._isAutoCreated = true;
            return manager;
        }

        private void BuildTable()
        {
            _table = _profile != null ? _profile.BuildTable() : FreeAnimatorLODTable.Default;
        }

        private void EnsureTable()
        {
            if (_table == null)
            {
                BuildTable();
            }
        }

        private void BindObjects()
        {
            EnsureTable();
            int recheckInterval = Mathf.Max(1, _recheckIntervalFrames);

            for (int i = 0; i < _objects.Count; i++)
            {
                FreeAnimatorLODObject lodObject = _objects[i];
                if (lodObject != null)
                {
                    lodObject.BeginControl(_table, recheckInterval, _cullingMode, i % recheckInterval);
                }
            }
        }

        private void ReleaseObjects()
        {
            for (int i = 0; i < _objects.Count; i++)
            {
                FreeAnimatorLODObject lodObject = _objects[i];
                if (lodObject != null)
                {
                    lodObject.EndControl();
                }
            }
        }

        private void RebindObjects()
        {
            int recheckInterval = Mathf.Max(1, _recheckIntervalFrames);

            for (int i = 0; i < _objects.Count; i++)
            {
                FreeAnimatorLODObject lodObject = _objects[i];
                if (lodObject != null)
                {
                    lodObject.Rebind(_table, recheckInterval, _cullingMode, i % recheckInterval);
                }
            }
        }

        private Transform ResolveCamera()
        {
            if (_cameraTransform != null)
            {
                return _cameraTransform;
            }

            if (_resolvedCamera == null)
            {
                if (_cameraRefreshCountdown > 0)
                {
                    _cameraRefreshCountdown--;
                }
                else
                {
                    _cameraRefreshCountdown = CameraRefreshIntervalFrames;
                    Camera mainCamera = Camera.main;
                    if (mainCamera != null)
                    {
                        _resolvedCamera = mainCamera.transform;
                    }
                }
            }

            if (_resolvedCamera == null)
            {
                if (!_cameraWarningLogged)
                {
                    _cameraWarningLogged = true;
                    Debug.LogWarning("[FreeAnimatorLOD] No camera assigned and no Camera.main found; the system stays idle until one exists.", this);
                }

                return null;
            }

            _cameraWarningLogged = false;
            return _resolvedCamera;
        }

        private void OnValidate()
        {
            _recheckIntervalFrames = Mathf.Max(1, _recheckIntervalFrames);

            if (!Application.isPlaying || _instance != this)
            {
                return;
            }

            RefreshSettings();
        }
    }
}
