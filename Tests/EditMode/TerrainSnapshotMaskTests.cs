#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace NextnityStudio.SplineRoad.Tests
{
    public sealed class TerrainSnapshotMaskTests
    {
        private const int HeightResolution = 33;
        private const int GridResolution = 32;
        private const float TileSize = 32f;
        private const float TileHeight = 20f;
        private const float RoadCenterX = 16f;
        private const float RoadHeight = 2f;
        private const float Tolerance = 0.01f;
        private const float DetailBandMin = 8f;
        private const float DetailBandMax = 10f;
        private const int BandCellX = 27;
        private const int GapCellX = 22;

        private readonly List<Object> _objects = new List<Object>();
        private TerrainData _terrainData;
        private RoadProfile _profile;
        private RoadField _heightField;
        private RoadField _alphaField;
        private RoadField _detailField;

        [SetUp]
        public void SetUp()
        {
            _terrainData = CreateTerrainData();
            _profile = new RoadProfile();

            var polylines = new List<Vector3[]>
            {
                new[] { new Vector3(RoadCenterX, RoadHeight, -8f), new Vector3(RoadCenterX, RoadHeight, TileSize + 8f) }
            };

            _heightField = Rasterize(HeightResolution, false, polylines, _profile.Reach, _profile.JunctionBlendRadius);
            _alphaField = Rasterize(GridResolution, false, polylines, _profile.Reach, 0f);
            _detailField = Rasterize(GridResolution, true, polylines, _profile.Reach, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                Object.DestroyImmediate(_objects[i]);
            }

            _objects.Clear();
            _terrainData = null;
            _profile = null;
            _heightField = null;
            _alphaField = null;
            _detailField = null;
        }

        [Test]
        public void Capture_StoresOnlyTheCellsTheRoadTouches()
        {
            var snapshot = Capture();

            Assert.Greater(snapshot.HeightCellCount, 0);
            Assert.Less(snapshot.HeightCellCount, _heightField.Rect.width * _heightField.Rect.height);

            Assert.Greater(snapshot.AlphaCellCount, 0);
            Assert.Less(snapshot.AlphaCellCount, _alphaField.Rect.width * _alphaField.Rect.height);

            Assert.Greater(snapshot.DetailCellCount, 0);
            Assert.Less(snapshot.DetailCellCount, _detailField.Rect.width * _detailField.Rect.height);
        }

        [Test]
        public void RestoreHeights_KeepsEditsOutsideTheRoadBand()
        {
            var snapshot = Capture();
            var edited = new[,] { { 0.5f } };
            _terrainData.SetHeights(9, 16, edited);

            Assert.IsTrue(snapshot.RestoreHeights(_terrainData));

            Assert.AreEqual(0f, _terrainData.GetHeight(16, 16), Tolerance);
            Assert.AreEqual(0.5f * TileHeight, _terrainData.GetHeight(9, 16), Tolerance);
        }

        [Test]
        public void RestoreSurfaceAndVegetation_KeepsAlphamapsAndDetailsOutsideTheRoadBand()
        {
            var snapshot = Capture();
            var alpha = new float[1, 1, 2];
            alpha[0, 0, 0] = 0.2f;
            alpha[0, 0, 1] = 0.8f;
            _terrainData.SetAlphamaps(GapCellX, 16, alpha);
            _terrainData.SetDetailLayer(GapCellX, 16, 0, new[,] { { 9 } });

            Assert.IsTrue(snapshot.RestoreSurfaceAndVegetation(_terrainData));

            var keptAlpha = _terrainData.GetAlphamaps(GapCellX, 16, 1, 1);
            Assert.AreEqual(0.2f, keptAlpha[0, 0, 0], Tolerance);
            Assert.AreEqual(0.8f, keptAlpha[0, 0, 1], Tolerance);
            Assert.AreEqual(9, _terrainData.GetDetailLayer(GapCellX, 16, 1, 1, 0)[0, 0]);

            var restoredAlpha = _terrainData.GetAlphamaps(16, 16, 1, 1);
            Assert.AreEqual(1f, restoredAlpha[0, 0, 0], Tolerance);
            Assert.AreEqual(0f, restoredAlpha[0, 0, 1], Tolerance);
            Assert.AreEqual(0, _terrainData.GetDetailLayer(16, 16, 1, 1, 0)[0, 0]);
        }

        [Test]
        public void Capture_IncludesRoadsideDetailBandsOutsideTheClearZone()
        {
            AddDetailRule(_profile, DetailBandMin, DetailBandMax);
            var detailField = Rasterize(GridResolution, true, new List<Vector3[]>
            {
                new[] { new Vector3(RoadCenterX, RoadHeight, -8f), new Vector3(RoadCenterX, RoadHeight, TileSize + 8f) }
            }, _profile.Reach, 0f);

            var snapshot = new TerrainSnapshot();
            snapshot.Capture(_terrainData, _profile, _heightField, _alphaField, detailField);

            _terrainData.SetDetailLayer(BandCellX, 16, 0, new[,] { { 7 } });
            _terrainData.SetDetailLayer(GapCellX, 16, 0, new[,] { { 9 } });

            Assert.IsTrue(snapshot.RestoreSurfaceAndVegetation(_terrainData));

            Assert.AreEqual(0, _terrainData.GetDetailLayer(BandCellX, 16, 1, 1, 0)[0, 0]);
            Assert.AreEqual(9, _terrainData.GetDetailLayer(GapCellX, 16, 1, 1, 0)[0, 0]);
        }

        private TerrainSnapshot Capture()
        {
            var snapshot = new TerrainSnapshot();
            snapshot.Capture(_terrainData, _profile, _heightField, _alphaField, _detailField);

            return snapshot;
        }

        private RoadField Rasterize(int resolution, bool cellCentered, IReadOnlyList<Vector3[]> polylines, float reach, float blendRadius)
        {
            var grid = new TerrainGrid(resolution, Vector2.zero, new Vector2(TileSize, TileSize), cellCentered);

            return new RoadFieldRasterizer().Rasterize(grid, polylines, reach, blendRadius);
        }

        private TerrainData CreateTerrainData()
        {
            var terrainData = new TerrainData();
            terrainData.heightmapResolution = HeightResolution;
            terrainData.size = new Vector3(TileSize, TileHeight, TileSize);

            var layerA = new TerrainLayer();
            var layerB = new TerrainLayer();
            _objects.Add(layerA);
            _objects.Add(layerB);

            terrainData.terrainLayers = new[] { layerA, layerB };
            terrainData.alphamapResolution = GridResolution;
            terrainData.SetDetailResolution(GridResolution, 16);

            var texture = new Texture2D(1, 1);
            _objects.Add(texture);
            terrainData.detailPrototypes = new[] { new DetailPrototype { prototypeTexture = texture } };

            _objects.Add(terrainData);

            return terrainData;
        }

        private static void AddDetailRule(RoadProfile profile, float offsetMin, float offsetMax)
        {
            var field = typeof(RoadProfile).GetField("_roadside", BindingFlags.Instance | BindingFlags.NonPublic);
            var rules = (List<RoadsideRule>)field.GetValue(profile);
            var rule = new RoadsideRule(RoadsideKind.Detail);

            SetField(rule, "_offsetMin", offsetMin);
            SetField(rule, "_offsetMax", offsetMax);
            rules.Add(rule);
        }

        private static void SetField(object target, string name, object value)
        {
            typeof(RoadsideRule).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }
    }
}
#endif
