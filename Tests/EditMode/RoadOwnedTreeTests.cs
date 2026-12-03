#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace NextnityStudio.SplineRoad.Tests
{
    public sealed class RoadOwnedTreeTests
    {
        private const float PositionTolerance = 1e-5f;

        private readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                Object.DestroyImmediate(_objects[i]);
            }

            _objects.Clear();
        }

        [Test]
        public void TreeRecord_MatchesOnPrototypeAndPositionOnly()
        {
            var tree = CreateTree(0.2f, 0.3f);
            var record = new TreeRecord(tree);

            tree.color = new Color32(12, 34, 56, 255);
            tree.lightmapColor = new Color32(1, 2, 3, 255);
            tree.widthScale *= 2f;
            tree.heightScale *= 2f;
            tree.rotation += 1f;

            Assert.IsTrue(record.Matches(tree));

            tree.position = new Vector3(tree.position.x + 0.01f, tree.position.y, tree.position.z);
            Assert.IsFalse(record.Matches(tree));
        }

        [Test]
        public void TreeRecord_RejectsADifferentPrototypeAtTheSamePosition()
        {
            var tree = CreateTree(0.2f, 0.3f);
            var record = new TreeRecord(tree);

            tree.prototypeIndex = 1;

            Assert.IsFalse(record.Matches(tree));
        }

        [Test]
        public void OwnedTreeBatch_RemovesItsTreesEvenWhenUnityChangedTheirVisualFields()
        {
            var terrainData = CreateTreeTerrain();
            var kept = CreateTree(0.2f, 0.3f);
            var placed = CreateTree(0.8f, 0.7f);
            terrainData.SetTreeInstances(new[] { kept, placed }, false);

            var record = new TreeRecord(placed);
            var stored = terrainData.treeInstances;
            stored[1].color = new Color32(12, 34, 56, 255);
            stored[1].lightmapColor = new Color32(1, 2, 3, 255);
            stored[1].widthScale *= 1.2f;
            terrainData.SetTreeInstances(stored, false);

            var batch = new OwnedTreeBatch(terrainData, new List<TreeRecord> { record });

            Assert.IsTrue(batch.RemoveFromTerrain());

            var remaining = terrainData.treeInstances;
            Assert.AreEqual(1, remaining.Length);
            Assert.AreEqual(kept.position.x, remaining[0].position.x, PositionTolerance);
            Assert.AreEqual(kept.position.z, remaining[0].position.z, PositionTolerance);
        }

        [Test]
        public void OwnedTreeBatch_DoesNotTouchOtherTrees()
        {
            var terrainData = CreateTreeTerrain();
            var kept = CreateTree(0.2f, 0.3f);
            terrainData.SetTreeInstances(new[] { kept }, false);

            var batch = new OwnedTreeBatch(terrainData, new List<TreeRecord> { new TreeRecord(CreateTree(0.8f, 0.7f)) });

            Assert.IsFalse(batch.RemoveFromTerrain());
            Assert.AreEqual(1, terrainData.treeInstances.Length);
        }

        [Test]
        public void RemoveFirstTerrainSnapshots_KeepsTheRemainingEntries()
        {
            var terrainData = CreateTreeTerrain();
            var data = ScriptableObject.CreateInstance<SplineRoadData>();
            _objects.Add(data);
            data.AddTerrainSnapshot(terrainData, new TerrainSnapshot());
            data.AddTerrainSnapshot(terrainData, new TerrainSnapshot());
            data.AddTerrainSnapshot(terrainData, new TerrainSnapshot());
            data.RemoveFirstTerrainSnapshots(2);

            Assert.AreEqual(1, data.TerrainSnapshots.Count);
        }

        [Test]
        public void Build_HandsPlacedTreesToTheRoadAndRemoveOwnedTreesClearsThem()
        {
            var terrainData = CreateTreeTerrain();
            var tile = new TerrainTile(CreateTerrain(terrainData));
            var profile = new RoadProfile();
            AddTreeRule(profile);
            var data = ScriptableObject.CreateInstance<SplineRoadData>();
            _objects.Add(data);

            var polylines = new List<Vector3[]>
            {
                new[] { new Vector3(16f, 0f, -8f), new Vector3(16f, 0f, 40f) }
            };

            var built = new RoadTerrainBuilder().Build(new[] { tile }, polylines, profile, data);

            Assert.Greater(built, 0);
            Assert.Greater(data.OwnedTrees.Count, 0);
            Assert.IsTrue(data.OwnedTrees[0].HasTrees);
            Assert.Greater(terrainData.treeInstances.Length, 0);

            Assert.Greater(data.RemoveOwnedTrees(), 0);
            Assert.AreEqual(0, terrainData.treeInstances.Length);
        }

        private Terrain CreateTerrain(TerrainData terrainData)
        {
            var terrainObject = Terrain.CreateTerrainGameObject(terrainData);
            terrainObject.name = "Tile";
            _objects.Add(terrainObject);

            return terrainObject.GetComponent<Terrain>();
        }

        private static void AddTreeRule(RoadProfile profile)
        {
            var field = typeof(RoadProfile).GetField("_roadside", BindingFlags.Instance | BindingFlags.NonPublic);
            var rules = (List<RoadsideRule>)field.GetValue(profile);
            var rule = new RoadsideRule(RoadsideKind.Tree);

            SetRuleField(rule, "_offsetMin", 1f);
            SetRuleField(rule, "_offsetMax", 4f);
            SetRuleField(rule, "_chance", 1f);
            SetRuleField(rule, "_spacing", 4f);
            SetRuleField(rule, "_minSeparation", 2f);
            SetRuleField(rule, "_maxSlope", 90f);
            rules.Add(rule);
        }

        private static void SetRuleField(RoadsideRule rule, string name, object value)
        {
            typeof(RoadsideRule).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(rule, value);
        }

        private TerrainData CreateTreeTerrain()
        {
            var terrainData = new TerrainData();
            terrainData.heightmapResolution = 33;
            terrainData.size = new Vector3(32f, 20f, 32f);

            var prototype = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prototype.name = "TreePrototype";
            _objects.Add(prototype);
            terrainData.treePrototypes = new[] { new TreePrototype { prefab = prototype, bendFactor = 0f } };

            _objects.Add(terrainData);

            return terrainData;
        }

        private static TreeInstance CreateTree(float x, float z)
        {
            return new TreeInstance
            {
                position = new Vector3(x, 0.3f, z),
                widthScale = 1f,
                heightScale = 1f,
                rotation = 0f,
                prototypeIndex = 0,
                color = Color.white,
                lightmapColor = Color.white
            };
        }
    }
}
#endif
