using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Tests.PlayMode
{
    public class ObliqueGridTests
    {
        private Grid grid;
        private ObliqueGrid layout;
        private Tilemap map;

        [SetUp]
        public void SetUp()
        {
            grid = new GameObject("Grid", typeof(Grid)).GetComponent<Grid>();
            grid.cellSize = new Vector3(1, .5f, 1);
            layout = grid.gameObject.AddComponent<ObliqueGrid>();
            var layer = new GameObject("Layer");
            layer.transform.SetParent(grid.transform, false);
            map = layer.AddComponent<Tilemap>();
        }

        [TearDown]
        public void TearDown() => Object.Destroy(grid.gameObject);

        [TestCase(GridLayout.CellSwizzle.XYZ)]
        [TestCase(GridLayout.CellSwizzle.XZY)]
        public void ZeroSkewMatchesRectangle(GridLayout.CellSwizzle axes)
        {
            grid.cellSwizzle = axes;
            Assert.True(layout.TrySetSkew(Vector2.zero));
            var cell = new Vector3Int(-2, 3, 0);
            map.tileAnchor = new Vector3(.25f, .75f, 0);
            Assert.AreEqual(grid.CellToWorld(cell), layout.CellToWorld(cell));
            var center = map.GetCellCenterWorld(cell);
            Assert.AreEqual(center, layout.AnchorToWorld(map, cell));
            Assert.AreEqual(grid.WorldToCell(center), layout.WorldToCell(center));
        }

        [TestCase(GridLayout.CellSwizzle.XYZ)]
        [TestCase(GridLayout.CellSwizzle.XZY)]
        public void MovedGridStillPicksSameCell(GridLayout.CellSwizzle axes)
        {
            grid.cellSwizzle = axes;
            Assert.True(layout.TrySetSkew(new Vector2(.25f, 0)));
            Assert.AreEqual(Grid.Swizzle(axes, new Vector3(.625f, .25f, 0)),
                layout.AnchorToWorld(map, Vector3Int.zero));
            grid.transform.SetPositionAndRotation(new Vector3(3, -4, 1), Quaternion.Euler(20, 30, 40));
            grid.transform.localScale = new Vector3(2, .75f, 1.5f);
            var cell = new Vector3Int(-1, 2, 0);
            Assert.AreEqual(cell, layout.WorldToCell(layout.AnchorToWorld(map, cell)));
        }

        [Test]
        public void AllAxesMatchNativeRectangleWithGaps([Values] GridLayout.CellSwizzle axes)
        {
            grid.cellSwizzle = axes;
            grid.cellSize = new Vector3(1, .5f, 2);
            grid.cellGap = new Vector3(.25f, -.125f, .5f);
            map.tileAnchor = new Vector3(.25f, .75f, .5f);
            var cell = new Vector3Int(-1, 2, -2);
            Assert.AreEqual(grid.CellToLocal(cell), layout.CellToLocal(cell));
            Assert.AreEqual(grid.GetCellCenterLocal(cell), layout.GetCellCenterLocal(cell));
            Assert.AreEqual(grid.GetCellCenterWorld(cell), layout.GetCellCenterWorld(cell));
            Assert.AreEqual(map.GetCellCenterWorld(cell), layout.AnchorToWorld(map, cell));
            foreach (float x in new[] { -.12f, 1f, 1.249f, 1.25f })
            {
                var p = Grid.Swizzle(axes, new Vector3(x, .4f, -3));
                Assert.AreEqual(grid.LocalToCell(p), layout.LocalToCell(p));
                Assert.AreEqual(grid.LocalToCellInterpolated(p), layout.LocalToCellInterpolated(p));
            }
        }

        [Test]
        public void ObliqueRoundTripsAcrossLayers([Values] GridLayout.CellSwizzle axes)
        {
            grid.cellSwizzle = axes;
            grid.cellGap = new Vector3(.25f, -.125f, .5f);
            Assert.True(layout.TrySetSkew(new Vector2(.25f, -.125f)));
            var c = new Vector3Int(-1, 2, -2);
            Assert.AreEqual(Grid.Swizzle(axes, new Vector3(-.75f, .875f, -3)), layout.CellToLocal(c));
            var f = (Vector3)c + new Vector3(.125f, .75f, .5f);
            var p = layout.CellToLocalInterpolated(f);
            Assert.Less(Vector3.Distance(f, layout.LocalToCellInterpolated(p)), 1e-5f);
            Assert.AreEqual(c, layout.LocalToCell(p));
            map.tileAnchor = new Vector3(.25f, .75f, .5f);
            var anchor = layout.AnchorToWorld(map, c);
            Assert.Less(Vector3.Distance(Grid.Swizzle(axes, new Vector3(-.25f, 1.225f, -2.5f)), anchor), 1e-5f);
            Assert.AreEqual(c, layout.WorldToCell(layout.GetCellCenterWorld(c)));
        }

        [Test]
        public void DecimalSkewKeepsIntegerBoundaries()
        {
            Assert.True(layout.TrySetSkew(new Vector2(.2f, .1f)));
            foreach (var c in new[] { new Vector3Int(1, 2, 0), new Vector3Int(-3, 0, -1) })
            {
                Assert.AreEqual(c, layout.LocalToCell(layout.CellToLocal(c)));
                Assert.AreEqual(c, layout.WorldToCell(layout.CellToWorld(c)));
                var inside = (Vector3)c + Vector3.up * .5f;
                Assert.AreEqual(c + Vector3Int.left, layout.WorldToCell(layout.CellToWorld(inside - Vector3.right * .0001f)));
                Assert.AreEqual(c, layout.WorldToCell(layout.CellToWorld(inside + Vector3.right * .0001f)));
            }
        }

        [Test]
        public void InvalidNativeResizeKeepsPreviousBasis()
        {
            Assert.True(layout.TrySetSkew(new Vector2(.5f, .5f)));
            var c = new Vector3Int(1, 1, 0);
            var center = layout.GetCellCenterLocal(c);
            var anchor = layout.AnchorToWorld(map, c);
            grid.cellSize = new Vector3(.5f, .5f, 1);
            Assert.AreEqual(c, layout.LocalToCell(center));
            Assert.AreEqual(center, layout.GetCellCenterLocal(c));
            Assert.AreEqual(anchor, layout.AnchorToWorld(map, c));
            grid.cellSize = new Vector3(2, 1, 1);
            Assert.AreEqual(new Vector3(2.5f, 1.5f, 0), layout.CellToLocal(c));
        }

        [Test]
        public void HiddenGridCanPrecomputeProjectedCoordinates()
        {
            layout.TrySetSkew(new Vector2(.25f, 0));
            var expected = layout.CellToLocal(Vector3Int.up);
            grid.gameObject.SetActive(false);
            Assert.AreEqual(expected, layout.CellToLocal(Vector3Int.up));
            Assert.AreEqual(Vector3Int.up, layout.LocalToCell(expected));
            layout.enabled = false;
            Assert.AreEqual(grid.CellToLocal(Vector3Int.up), layout.CellToLocal(Vector3Int.up));
        }

        [Test]
        public void FlatGridHasOneLayer()
        {
            grid.cellSize = new Vector3(1, .5f, 0);
            Assert.True(layout.TrySetSkew(new Vector2(.25f, 0)));
            Assert.AreEqual(Vector3Int.zero, layout.LocalToCell(new Vector3(.625f, .25f, -1)));
        }

        [Test]
        public void InvalidSkewKeepsLastProjection()
        {
            Assert.True(layout.TrySetSkew(new Vector2(.25f, 0)));
            Assert.False(layout.TrySetSkew(new Vector2(1, .5f)));
            Assert.AreEqual(new Vector3(.25f, .5f, 0), layout.CellToWorld(Vector3.up));
        }
    }
}
