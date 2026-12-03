using System;
using System.Collections.Generic;
using UnityEngine;

namespace NextnityStudio.SplineRoad
{
    /// <summary>
    /// One tile's share of an applied road: which TerrainData was painted and everything needed to undo it.
    /// The snapshot lives next to the TerrainData reference because reverting needs the exact heightmap it captured.
    /// </summary>
    [Serializable]
    public sealed class TerrainSnapshotEntry
    {
        [SerializeField] private TerrainData _terrainData;
        [SerializeField] private TerrainSnapshot _snapshot = new TerrainSnapshot();

        public TerrainSnapshotEntry(TerrainData terrainData, TerrainSnapshot snapshot)
        {
            _terrainData = terrainData;
            _snapshot = snapshot;
        }

        public TerrainSnapshotEntry()
        {
        }

        public TerrainData TerrainData => _terrainData;

        public TerrainSnapshot Snapshot => _snapshot;

        public bool HasData => _terrainData != null && _snapshot != null && _snapshot.HasData;
    }

    [Serializable]
    public sealed class TerrainSnapshot
    {
        [SerializeField] private bool _hasData;
        [SerializeField] private int _heightResolution;
        [SerializeField] private RectInt _heightRect;
        [SerializeField, Tooltip("Legacy dense heights saved before the sparse format. Only restored when no cell lists exist.")]
        private float[] _heights;
        [SerializeField] private int[] _heightCellIndices;
        [SerializeField] private float[] _heightCellValues;
        [SerializeField] private int _alphaResolution;
        [SerializeField] private int _alphaLayers;
        [SerializeField] private RectInt _alphaRect;
        [SerializeField, Tooltip("Legacy dense alphamaps saved before the sparse format. Only restored when no cell lists exist.")]
        private float[] _alphas;
        [SerializeField] private int[] _alphaCellIndices;
        [SerializeField] private float[] _alphaCellValues;
        [SerializeField] private int _detailResolution;
        [SerializeField] private int _detailLayers;
        [SerializeField] private RectInt _detailRect;
        [SerializeField, Tooltip("Legacy dense detail layers saved before the sparse format. Only restored when no cell lists exist.")]
        private int[] _details;
        [SerializeField] private int[] _detailCellIndices;
        [SerializeField] private int[] _detailCellValues;
        [SerializeField] private bool _treesProcessed;
        [SerializeField] private RemovedTree[] _trees;
        [SerializeField, Tooltip("Legacy placed-tree records. New applies track them in SplineRoadData instead.")]
        private TreeRecord[] _placedTrees;

        public bool HasData => _hasData;

        /// <summary>Height cells stored by the sparse snapshot. Zero for a legacy dense snapshot.</summary>
        public int HeightCellCount => _heightCellIndices != null ? _heightCellIndices.Length : 0;

        /// <summary>Alphamap cells stored by the sparse snapshot. Zero for a legacy dense snapshot.</summary>
        public int AlphaCellCount => _alphaCellIndices != null ? _alphaCellIndices.Length : 0;

        /// <summary>Detail cells stored by the sparse snapshot. Zero for a legacy dense snapshot.</summary>
        public int DetailCellCount => _detailCellIndices != null ? _detailCellIndices.Length : 0;

        public IReadOnlyList<TreeRecord> LegacyPlacedTrees => _placedTrees;

        #region Capture

#if UNITY_EDITOR
        /// <summary>
        /// Saves only the cells this road actually touches: heights where the height blend has weight,
        /// alphamaps where the texture blend has weight and details inside the clear zone or a roadside
        /// detail band. Reverting then writes back just those cells, so edits elsewhere on the tile survive.
        /// </summary>
        public void Capture(TerrainData terrainData, RoadProfile profile, RoadField heightField, RoadField alphaField, RoadField detailField)
        {
            if (terrainData == null) throw new ArgumentNullException(nameof(terrainData));
            if (profile == null) throw new ArgumentNullException(nameof(profile));

            Clear();

            _heightResolution = terrainData.heightmapResolution;

            if (heightField != null)
            {
                CaptureHeights(terrainData, profile, heightField);
            }

            if (alphaField != null && IsValid(alphaField.Rect))
            {
                CaptureAlphas(terrainData, profile, alphaField);
            }

            if (detailField != null && IsValid(detailField.Rect))
            {
                CaptureDetails(terrainData, profile, detailField);
            }

            _hasData = true;
        }

        private void CaptureHeights(TerrainData terrainData, RoadProfile profile, RoadField field)
        {
            var rect = field.Rect;
            _heightRect = rect;

            var heights = terrainData.GetHeights(rect.x, rect.y, rect.width, rect.height);
            var indices = new List<int>();
            var values = new List<float>();

            for (var y = 0; y < rect.height; y++)
            {
                for (var x = 0; x < rect.width; x++)
                {
                    var index = y * rect.width + x;
                    if (profile.HeightWeight(field.DistanceAt(index)) <= 0f) continue;

                    indices.Add(index);
                    values.Add(heights[y, x]);
                }
            }

            _heightCellIndices = indices.ToArray();
            _heightCellValues = values.ToArray();
        }

        private void CaptureAlphas(TerrainData terrainData, RoadProfile profile, RoadField field)
        {
            var rect = field.Rect;
            _alphaResolution = terrainData.alphamapResolution;
            _alphaLayers = terrainData.alphamapLayers;
            _alphaRect = rect;

            var alphas = terrainData.GetAlphamaps(rect.x, rect.y, rect.width, rect.height);
            var indices = new List<int>();
            var values = new List<float>();

            for (var y = 0; y < rect.height; y++)
            {
                for (var x = 0; x < rect.width; x++)
                {
                    var index = y * rect.width + x;
                    if (profile.TextureWeight(field.DistanceAt(index)) <= 0f) continue;

                    indices.Add(index);

                    for (var layer = 0; layer < _alphaLayers; layer++)
                    {
                        values.Add(alphas[y, x, layer]);
                    }
                }
            }

            _alphaCellIndices = indices.ToArray();
            _alphaCellValues = values.ToArray();
        }

        private void CaptureDetails(TerrainData terrainData, RoadProfile profile, RoadField field)
        {
            var rect = field.Rect;
            _detailResolution = terrainData.detailResolution;
            _detailLayers = terrainData.detailPrototypes.Length;
            _detailRect = rect;

            var indices = new List<int>();

            for (var index = 0; index < rect.width * rect.height; index++)
            {
                if (IsDetailCellAffected(profile, field, index))
                {
                    indices.Add(index);
                }
            }

            _detailCellIndices = indices.ToArray();
            _detailCellValues = new int[_detailCellIndices.Length * _detailLayers];

            for (var layer = 0; layer < _detailLayers; layer++)
            {
                var map = terrainData.GetDetailLayer(rect.x, rect.y, rect.width, rect.height, layer);

                for (var i = 0; i < _detailCellIndices.Length; i++)
                {
                    var index = _detailCellIndices[i];
                    _detailCellValues[i * _detailLayers + layer] = map[index / rect.width, index % rect.width];
                }
            }
        }

        private static bool IsDetailCellAffected(RoadProfile profile, RoadField field, int index)
        {
            var distance = field.DistanceAt(index);
            if (profile.ClearDetails && distance <= profile.VegetationRadius) return true;

            var rules = profile.Roadside;
            if (rules == null) return false;

            var offset = distance - profile.HalfWidth;

            for (var i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                if (rule == null || !rule.Enabled || rule.Kind != RoadsideKind.Detail) continue;
                if (offset < rule.OffsetMin || offset > rule.OffsetMax) continue;
                if (!RoadsideDetailScatterer.MatchesSide(rule.Side, field.Side[index])) continue;

                return true;
            }

            return false;
        }
#endif

        public void StoreTrees(List<RemovedTree> removed)
        {
            if (removed == null) throw new ArgumentNullException(nameof(removed));

            _treesProcessed = true;
            _trees = removed.ToArray();
        }

        public void Clear()
        {
            _hasData = false;
            _heights = null;
            _heightCellIndices = null;
            _heightCellValues = null;
            _alphas = null;
            _alphaCellIndices = null;
            _alphaCellValues = null;
            _details = null;
            _detailCellIndices = null;
            _detailCellValues = null;
            _trees = null;
            _placedTrees = null;
            _treesProcessed = false;
        }

        #endregion

        #region Restore

        public bool Restore(TerrainData terrainData)
        {
            if (!RestoreHeights(terrainData)) return false;

            return RestoreSurfaceAndVegetation(terrainData);
        }

        public bool RestoreHeights(TerrainData terrainData)
        {
            if (terrainData == null) throw new ArgumentNullException(nameof(terrainData));
            if (!_hasData) return true;

            if (_heightCellIndices == null && (_heights == null || _heights.Length == 0)) return true;
            if (terrainData.heightmapResolution != _heightResolution) return false;

            if (_heightCellIndices != null)
            {
                if (_heightCellIndices.Length == 0 || _heightCellValues == null) return true;

                var heights = terrainData.GetHeights(_heightRect.x, _heightRect.y, _heightRect.width, _heightRect.height);

                for (var i = 0; i < _heightCellIndices.Length; i++)
                {
                    var index = _heightCellIndices[i];
                    heights[index / _heightRect.width, index % _heightRect.width] = _heightCellValues[i];
                }

                terrainData.SetHeightsDelayLOD(_heightRect.x, _heightRect.y, heights);
                terrainData.SyncHeightmap();

                return true;
            }

            var dense = new float[_heightRect.height, _heightRect.width];
            Buffer.BlockCopy(_heights, 0, dense, 0, _heights.Length * sizeof(float));
            terrainData.SetHeightsDelayLOD(_heightRect.x, _heightRect.y, dense);
            terrainData.SyncHeightmap();

            return true;
        }

        public bool RestoreSurfaceAndVegetation(TerrainData terrainData)
        {
            if (terrainData == null) throw new ArgumentNullException(nameof(terrainData));
            if (!_hasData) return true;
            if (terrainData.heightmapResolution != _heightResolution) return false;

            var success = RestoreAlphas(terrainData);
            success &= RestoreDetails(terrainData);
            RestoreTrees(terrainData);

            return success;
        }

        private bool RestoreAlphas(TerrainData terrainData)
        {
            if (_alphaCellIndices == null && (_alphas == null || _alphas.Length == 0)) return true;
            if (terrainData.alphamapResolution != _alphaResolution) return false;
            if (terrainData.alphamapLayers != _alphaLayers) return false;

            if (_alphaCellIndices != null)
            {
                if (_alphaCellIndices.Length == 0 || _alphaCellValues == null) return true;

                var alphas = terrainData.GetAlphamaps(_alphaRect.x, _alphaRect.y, _alphaRect.width, _alphaRect.height);

                for (var i = 0; i < _alphaCellIndices.Length; i++)
                {
                    var index = _alphaCellIndices[i];
                    var y = index / _alphaRect.width;
                    var x = index % _alphaRect.width;

                    for (var layer = 0; layer < _alphaLayers; layer++)
                    {
                        alphas[y, x, layer] = _alphaCellValues[i * _alphaLayers + layer];
                    }
                }

                terrainData.SetAlphamaps(_alphaRect.x, _alphaRect.y, alphas);

                return true;
            }

            var dense = new float[_alphaRect.height, _alphaRect.width, _alphaLayers];
            Buffer.BlockCopy(_alphas, 0, dense, 0, _alphas.Length * sizeof(float));
            terrainData.SetAlphamaps(_alphaRect.x, _alphaRect.y, dense);

            return true;
        }

        private bool RestoreDetails(TerrainData terrainData)
        {
            if (_detailCellIndices == null && (_details == null || _details.Length == 0)) return true;
            if (terrainData.detailResolution != _detailResolution) return false;
            if (terrainData.detailPrototypes.Length != _detailLayers) return false;

            var cellCount = _detailRect.width * _detailRect.height;

            if (_detailCellIndices != null)
            {
                if (_detailCellIndices.Length == 0 || _detailCellValues == null) return true;

                for (var layer = 0; layer < _detailLayers; layer++)
                {
                    var map = terrainData.GetDetailLayer(_detailRect.x, _detailRect.y, _detailRect.width, _detailRect.height, layer);

                    for (var i = 0; i < _detailCellIndices.Length; i++)
                    {
                        var index = _detailCellIndices[i];
                        map[index / _detailRect.width, index % _detailRect.width] = _detailCellValues[i * _detailLayers + layer];
                    }

                    terrainData.SetDetailLayer(_detailRect.x, _detailRect.y, layer, map);
                }

                return true;
            }

            for (var layer = 0; layer < _detailLayers; layer++)
            {
                var map = new int[_detailRect.height, _detailRect.width];
                Buffer.BlockCopy(_details, layer * cellCount * sizeof(int), map, 0, cellCount * sizeof(int));
                terrainData.SetDetailLayer(_detailRect.x, _detailRect.y, layer, map);
            }

            return true;
        }

        private void RestoreTrees(TerrainData terrainData)
        {
            var hasPlaced = _placedTrees != null && _placedTrees.Length > 0;
            if (!_treesProcessed && !hasPlaced) return;

            var current = terrainData.treeInstances;
            var prototypeCount = terrainData.treePrototypes.Length;
            var removedCount = _trees != null ? _trees.Length : 0;
            var merged = new List<TreeInstance>(current.Length + removedCount);

            for (var i = 0; i < current.Length; i++)
            {
                if (hasPlaced && IsPlaced(current[i])) continue;

                merged.Add(current[i]);
            }

            for (var i = 0; i < removedCount; i++)
            {
                if (_trees[i].PrototypeIndex >= prototypeCount) continue;

                merged.Add(_trees[i].ToInstance());
            }

            terrainData.SetTreeInstances(merged.ToArray(), true);
        }

        private bool IsPlaced(TreeInstance tree)
        {
            for (var i = 0; i < _placedTrees.Length; i++)
            {
                if (_placedTrees[i].Matches(tree)) return true;
            }

            return false;
        }

        #endregion

        private static bool IsValid(RectInt rect) => rect.width > 0 && rect.height > 0;
    }
}
