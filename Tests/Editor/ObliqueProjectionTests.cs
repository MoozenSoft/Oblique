using NUnit.Framework;
using UnityEngine;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class ObliqueProjectionTests
    {
        [TestCase(0.25f, 0, 80, 32)]
        [TestCase(-0.25f, 0, 48, 32)]
        [TestCase(0.25f, 0.125f, 80, 40)]
        [TestCase(0, 0, 64, 32)]
        public void ProjectsReferencePoints(float x, float y, int px, int py)
        {
            Assert.True(ObliqueProjection.TryCreate(new Vector2(1, .5f), new Vector2(x, y), out var p));
            Assert.AreEqual(new Vector2(px, py), p.Project(Vector2.one) * 64);
            Assert.AreEqual(new Vector2(1, y), p.Project(Vector2.right));
            Assert.AreEqual(new Vector2(x, .5f), p.Project(Vector2.up));
            var cell = new Vector2(-2.25f, 3.75f);
            Assert.Less(Vector2.Distance(cell, p.Unproject(p.Project(cell))), 1e-5f);
        }

        [TestCase(-24, -1)]
        [TestCase(7, -1)]
        [TestCase(8, 0)]
        [TestCase(9, 0)]
        [TestCase(40, 0)]
        public void PicksAcrossSharedEdge(int pixel, int column)
        {
            Assert.True(ObliqueProjection.TryCreate(new Vector2(1, .5f), new Vector2(.25f, 0), out var p));
            Assert.AreEqual(new Vector2Int(column, 0), p.Pick(new Vector2(pixel, 16) / 64));
        }

        [TestCase(1f)]
        [TestCase(1024f)]
        [TestCase(0.001f)]
        public void RejectsInvalidBasis(float scale)
        {
            var stride = new Vector2(1, .5f) * scale;
            foreach (var y in new[] { .5f, .5001f, .4999999f, float.NaN, float.PositiveInfinity })
                Assert.False(ObliqueProjection.TryCreate(stride, new Vector2(1, y) * scale, out _));
            Assert.True(ObliqueProjection.TryCreate(stride, new Vector2(1, .49999f) * scale, out _));
            Assert.False(ObliqueProjection.TryCreate(Vector2.zero, Vector2.zero, out _));
            Assert.False(ObliqueProjection.TryCreate(-stride, Vector2.zero, out _));
        }

        [TestCase(99.99998474f, 99)]
        [TestCase(-100.00001526f, -101)]
        [TestCase(-0.0000005f, -1)]
        public void DistinctPointsBelowBoundaryStayInPreviousCell(float x, int expected)
        {
            Assert.True(ObliqueProjection.TryCreate(Vector2.one, new Vector2(.25f, 0), out var p));
            Assert.AreEqual(expected, p.Pick(new Vector2(x, 0)).x);
        }

        [Test]
        public void DoubleSkewRetainsFractionalPointsOnEachEdge()
        {
            Assert.True(ObliqueProjection.TryCreate(new Vector2(1, .5f), new Vector2(.25f, -.125f), out var p));
            var vertical = p.Project(new Vector2(1, .2f));
            Assert.AreEqual(Vector2Int.right, p.Pick(vertical));
            Assert.AreEqual(Vector2Int.zero, p.Pick(new Vector2(1.0499998f, vertical.y)));
            var horizontal = p.Project(new Vector2(.2f, 1));
            Assert.AreEqual(Vector2Int.up, p.Pick(horizontal));
            Assert.AreEqual(Vector2Int.zero, p.Pick(new Vector2(horizontal.x, .47499994f)));
        }
    }
}
