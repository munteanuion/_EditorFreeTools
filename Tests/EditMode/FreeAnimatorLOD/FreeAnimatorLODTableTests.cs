#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

namespace NextnityStudio.FreeAnimatorLOD.Tests
{
    public sealed class FreeAnimatorLODTableTests
    {
        private static FreeAnimatorLODTable CreateTable(float hysteresis)
        {
            return new FreeAnimatorLODTable(
                new[]
                {
                    new FreeAnimatorLODTier(0f, 1, SkinQuality.Auto, false),
                    new FreeAnimatorLODTier(10f, 2, SkinQuality.Bone4, false),
                    new FreeAnimatorLODTier(25f, 4, SkinQuality.Bone2, false),
                    new FreeAnimatorLODTier(45f, 6, SkinQuality.Bone1, false)
                },
                hysteresis);
        }

        [Test]
        public void Resolve_EmptyTable_ReturnsMinusOne()
        {
            var table = new FreeAnimatorLODTable(null, 0f);

            Assert.AreEqual(0, table.Count);
            Assert.IsTrue(table.IsEmpty);
            Assert.AreEqual(-1, table.ResolveTierIndex(0f, -1));
        }

        [Test]
        public void Resolve_UsesStartDistanceBands()
        {
            var table = CreateTable(0f);

            Assert.AreEqual(0, table.ResolveTierIndex(0f, -1));
            Assert.AreEqual(0, table.ResolveTierIndex(9.99f * 9.99f, -1));
            Assert.AreEqual(1, table.ResolveTierIndex(10f * 10f, -1));
            Assert.AreEqual(1, table.ResolveTierIndex(24f * 24f, -1));
            Assert.AreEqual(2, table.ResolveTierIndex(25f * 25f, -1));
            Assert.AreEqual(3, table.ResolveTierIndex(1000f * 1000f, -1));
        }

        [Test]
        public void Resolve_WithoutHysteresis_SwitchesAtBoundary()
        {
            var table = CreateTable(0f);

            Assert.AreEqual(1, table.ResolveTierIndex(10f * 10f, 0));
            Assert.AreEqual(0, table.ResolveTierIndex(9.99f * 9.99f, 1));
        }

        [Test]
        public void Resolve_Hysteresis_KeepsTheCurrentBandNearTheBoundary()
        {
            var table = CreateTable(0.2f);

            // Leaving band 0 towards band 1: 10 m start, 20% margin means 12 m.
            Assert.AreEqual(0, table.ResolveTierIndex(11f * 11f, 0));
            Assert.AreEqual(1, table.ResolveTierIndex(12.1f * 12.1f, 0));

            // Coming back from band 1: the same boundary is crossed below 8 m.
            Assert.AreEqual(1, table.ResolveTierIndex(9f * 9f, 1));
            Assert.AreEqual(0, table.ResolveTierIndex(7.9f * 7.9f, 1));
        }

        [Test]
        public void Resolve_MovingAway_CanJumpMultipleBands()
        {
            var table = CreateTable(0.2f);

            Assert.AreEqual(3, table.ResolveTierIndex(100f * 100f, 0));
        }

        [Test]
        public void Resolve_NaN_KeepsTheCurrentBand()
        {
            var table = CreateTable(0.2f);

            Assert.AreEqual(2, table.ResolveTierIndex(float.NaN, 2));
            Assert.AreEqual(0, table.ResolveTierIndex(float.NaN, -1));
        }

        [Test]
        public void Table_SortsBandsAndClampsNegativeValues()
        {
            var table = new FreeAnimatorLODTable(
                new[]
                {
                    new FreeAnimatorLODTier(45f, 6, SkinQuality.Bone1, false),
                    new FreeAnimatorLODTier(-5f, -2, SkinQuality.Auto, false),
                    new FreeAnimatorLODTier(10f, 2, SkinQuality.Bone4, false)
                },
                0f);

            Assert.AreEqual(0f, table.GetTier(0).startDistance);
            Assert.AreEqual(0, table.GetTier(0).updateInterval);
            Assert.AreEqual(10f, table.GetTier(1).startDistance);
            Assert.AreEqual(45f, table.GetTier(2).startDistance);
            Assert.AreEqual(1, table.ResolveTierIndex(20f * 20f, -1));
        }

        [Test]
        public void GetTier_InvalidIndex_ReturnsDefaultValue()
        {
            var table = CreateTable(0f);

            Assert.AreEqual(0f, table.GetTier(-1).startDistance);
            Assert.AreEqual(0f, table.GetTier(99).startDistance);
            Assert.AreEqual(0, table.GetTier(99).updateInterval);
        }

        [Test]
        public void DefaultTable_UsesTheShippedBands()
        {
            FreeAnimatorLODTable table = FreeAnimatorLODTable.Default;

            Assert.GreaterOrEqual(table.Count, 2);
            Assert.AreEqual(0f, table.GetTier(0).startDistance);
            Assert.IsTrue(table.GetTier(table.Count - 1).hideRenderers);
        }
    }
}
#endif
