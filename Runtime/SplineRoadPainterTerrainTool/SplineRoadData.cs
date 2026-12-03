using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Splines;

namespace NextnityStudio.SplineRoad
{
    [CreateAssetMenu(fileName = "SplineRoadData", menuName = "NextnityStudio/Spline Road Data")]
    public sealed class SplineRoadData : ScriptableObject
    {
        public const string ProfileFieldName = nameof(_profile);

        [SerializeField] private RoadProfile _profile = new RoadProfile();
        [SerializeField] private List<Spline> _splines = new List<Spline>();
        [SerializeField] private Vector3 _position;
        [SerializeField] private Quaternion _rotation = Quaternion.identity;
        [SerializeField] private Vector3 _localScale = Vector3.one;

        [FormerlySerializedAs("_snapshot")]
        [SerializeField, Tooltip("Snapshot of a road applied by the single-terrain version of this tool. New applies store one entry per terrain instead.")]
        private TerrainSnapshot _legacySnapshot = new TerrainSnapshot();

        [SerializeField] private List<TerrainSnapshotEntry> _terrainSnapshots = new List<TerrainSnapshotEntry>();

        [SerializeField, Tooltip("Trees this road placed on the terrain. Kept when Bake drops the terrain snapshot so a reapply never duplicates them.")]
        private List<OwnedTreeBatch> _ownedTrees = new List<OwnedTreeBatch>();

        public RoadProfile Profile => _profile;

        public IReadOnlyList<TerrainSnapshotEntry> TerrainSnapshots => _terrainSnapshots;

        public IReadOnlyList<OwnedTreeBatch> OwnedTrees => _ownedTrees;

        public TerrainSnapshot LegacySnapshot => _legacySnapshot;

        public bool HasLegacySnapshot => _legacySnapshot != null && _legacySnapshot.HasData;

        public bool HasSavedSpline => _splines.Count > 0;

        public bool HasSnapshot
        {
            get
            {
                if (HasLegacySnapshot) return true;

                for (var i = 0; i < _terrainSnapshots.Count; i++)
                {
                    var entry = _terrainSnapshots[i];
                    if (entry != null && entry.HasData) return true;
                }

                return false;
            }
        }

        public int SnapshotTerrainCount
        {
            get
            {
                var count = 0;

                for (var i = 0; i < _terrainSnapshots.Count; i++)
                {
                    var entry = _terrainSnapshots[i];
                    if (entry != null && entry.HasData) count++;
                }

                return count;
            }
        }

        public void AddTerrainSnapshot(TerrainData terrainData, TerrainSnapshot snapshot)
        {
            if (terrainData == null) throw new ArgumentNullException(nameof(terrainData));
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));

            _terrainSnapshots.Add(new TerrainSnapshotEntry(terrainData, snapshot));
        }

        public void ClearSnapshots()
        {
            _terrainSnapshots.Clear();

            if (_legacySnapshot != null)
            {
                _legacySnapshot.Clear();
            }
        }

        /// <summary>Drops only the per-terrain snapshots, leaving the legacy single-terrain one in place.</summary>
        public void RemoveFirstTerrainSnapshots(int count)
        {
            if (count <= 0) return;

            _terrainSnapshots.RemoveRange(0, Mathf.Min(count, _terrainSnapshots.Count));
        }

        /// <summary>
        /// Drops every terrain snapshot (heights, alphamaps, details, removed trees) but keeps the trees this
        /// road placed, so the next Apply can remove them instead of scattering a duplicate set.
        /// </summary>
        public void BakeSnapshots()
        {
            for (var i = 0; i < _terrainSnapshots.Count; i++)
            {
                var entry = _terrainSnapshots[i];
                var legacyTrees = entry?.Snapshot?.LegacyPlacedTrees;
                if (entry?.TerrainData == null || legacyTrees == null || legacyTrees.Count == 0) continue;

                _ownedTrees.Add(new OwnedTreeBatch(entry.TerrainData, new List<TreeRecord>(legacyTrees)));
            }

            ClearSnapshots();
        }

        public void AddOwnedTrees(TerrainData terrainData, List<TreeRecord> trees)
        {
            if (terrainData == null) throw new ArgumentNullException(nameof(terrainData));
            if (trees == null) throw new ArgumentNullException(nameof(trees));
            if (trees.Count == 0) return;

            _ownedTrees.Add(new OwnedTreeBatch(terrainData, trees));
        }

        /// <summary>Removes every tree this road placed and clears the list. Returns the number of terrain tiles touched.</summary>
        public int RemoveOwnedTrees()
        {
            var removed = 0;

            for (var i = 0; i < _ownedTrees.Count; i++)
            {
                var batch = _ownedTrees[i];
                if (batch != null && batch.RemoveFromTerrain()) removed++;
            }

            _ownedTrees.Clear();

            return removed;
        }

        public void ClearOwnedTrees()
        {
            _ownedTrees.Clear();
        }

        public void SaveSpline(SplineContainer container)
        {
            if (container == null) throw new ArgumentNullException(nameof(container));

            _splines.Clear();

            foreach (var spline in container.Splines)
            {
                _splines.Add(new Spline(spline, spline.Closed));
            }

            var containerTransform = container.transform;
            _position = containerTransform.position;
            _rotation = containerTransform.rotation;
            _localScale = containerTransform.localScale;
        }

        public bool LoadSpline(SplineContainer container)
        {
            if (container == null) throw new ArgumentNullException(nameof(container));
            if (_splines.Count == 0) return false;

            var restored = new List<Spline>(_splines.Count);

            foreach (var spline in _splines)
            {
                restored.Add(new Spline(spline, spline.Closed));
            }

            container.Splines = restored;

            var containerTransform = container.transform;
            containerTransform.SetPositionAndRotation(_position, _rotation);
            containerTransform.localScale = _localScale;

            return true;
        }
    }
}
