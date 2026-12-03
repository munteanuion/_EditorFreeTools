using System;
using System.Collections.Generic;
using UnityEngine;

namespace NextnityStudio.SplineRoad
{
    /// <summary>
    /// Trees this road placed on one terrain. Kept next to the revert snapshot so Bake can drop the
    /// terrain snapshot without losing track of them: the next Apply removes them before re-scattering.
    /// </summary>
    [Serializable]
    public sealed class OwnedTreeBatch
    {
        [SerializeField] private TerrainData _terrainData;
        [SerializeField] private TreeRecord[] _trees;

        public OwnedTreeBatch(TerrainData terrainData, List<TreeRecord> trees)
        {
            _terrainData = terrainData;
            _trees = trees != null ? trees.ToArray() : new TreeRecord[0];
        }

        public bool HasTrees => _terrainData != null && _trees != null && _trees.Length > 0;

        /// <summary>Removes every recorded tree still present on the terrain. Returns true when one was removed.</summary>
        public bool RemoveFromTerrain()
        {
            if (!HasTrees) return false;

            var current = _terrainData.treeInstances;
            var kept = new List<TreeInstance>(current.Length);
            var removed = 0;

            for (var i = 0; i < current.Length; i++)
            {
                if (MatchesAny(current[i]))
                {
                    removed++;
                    continue;
                }

                kept.Add(current[i]);
            }

            if (removed == 0) return false;

            _terrainData.SetTreeInstances(kept.ToArray(), true);

            return true;
        }

        private bool MatchesAny(TreeInstance tree)
        {
            for (var i = 0; i < _trees.Length; i++)
            {
                if (_trees[i].Matches(tree)) return true;
            }

            return false;
        }
    }
}
