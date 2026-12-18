using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine.Tilemaps;
using Moozensoft.Oblique.Editor;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class ObliqueScenePickingTests
    {
        private ObliqueGrid layout;
        private Grid grid;

        [SetUp]
        public void SetUp()
        {
            grid = new GameObject("Grid", typeof(Grid)).GetComponent<Grid>();
            grid.cellSize = new Vector3(1, .5f, 1);
            layout = grid.gameObject.AddComponent<ObliqueGrid>();
            layout.TrySetSkew(new Vector2(.25f, 0));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(grid.gameObject);

        [TestCase(GridLayout.CellSwizzle.XYZ)]
        [TestCase(GridLayout.CellSwizzle.XZY)]
        public void PicksBothSidesOfSlantedEdge(GridLayout.CellSwizzle axes)
        {
            grid.cellSwizzle = axes;
            foreach (int x in new[] { 7, 9 })
            {
                var hit = Grid.Swizzle(axes, new Vector3(x / 64f, .25f, 0));
                var normal = Grid.Swizzle(axes, Vector3.forward);
                foreach (var direction in new[] { normal, normal + Vector3.right })
                {
                    Assert.True(ObliqueScenePicking.TryPick(layout, new Ray(hit - direction, direction), out var cell));
                    Assert.AreEqual(x == 7 ? Vector3Int.left : Vector3Int.zero, cell);
                }
            }
        }

        [Test]
        public void ObliqueRayPicksRequestedLayer([Values] GridLayout.CellSwizzle axes)
        {
            grid.cellSwizzle = axes;
            var hit = layout.CellToWorld(new Vector3(-.5f, 1.5f, -2));
            var direction = Grid.Swizzle(axes, new Vector3(.5f, .25f, 1));
            Assert.True(ObliqueScenePicking.TryPick(layout, new Ray(hit - direction, direction), -2, out var cell));
            Assert.AreEqual(new Vector3Int(-1, 1, -2), cell);
        }

        [Test]
        public void OffsetLayerUsesItsOwnPlane()
        {
            var layer = new GameObject("Layer").transform;
            layer.SetParent(grid.transform);
            layer.localPosition = new Vector3(1, 0, 2);
            var ray = new Ray(new Vector3(1.625f, .25f, -1), Vector3.forward);
            Assert.True(ObliqueScenePicking.TryPick(layout, layer, ray, 0, out var result));
            Assert.AreEqual(Vector3Int.zero, result);
        }

        [Test]
        public void MoveStartsOnlyInsideSelection()
        {
            var area = new BoundsInt(-17, 0, 0, 2, 1, 1);
            Assert.False(ObliquePaintTool.CanMove(area, new Vector3Int(-18, 0, 0)));
            Assert.True(ObliquePaintTool.CanMove(area, new Vector3Int(-17, 0, 0)));
        }

        [Test]
        public void ParallelRayDoesNotPaint()
        {
            Assert.False(ObliqueScenePicking.TryPick(layout, new Ray(Vector3.forward, Vector3.right), out _));
            Assert.False(ObliqueScenePicking.TryPick(layout, new Ray(Vector3.forward, Vector3.forward), out _));
        }

        [Test]
        public void BrushFootprintUsesPivotOutsideSample()
        {
            var rect = ObliquePaintTool.Footprint(new Vector3Int(-22, 9, 3), new Vector3Int(2, 3, 1), Vector3Int.right);
            Assert.AreEqual(new Vector3Int(-23, 9, 3), rect.min);
            Assert.AreEqual(new Vector3Int(-21, 12, 4), rect.max);
            Assert.True(ObliquePaintTool.IsPointerInput(EventType.MouseDown, 0, EventModifiers.None));
            Assert.False(ObliquePaintTool.IsPointerInput(EventType.MouseDown, 1, EventModifiers.None));
            Assert.True(ObliquePaintTool.IsPointerInput(EventType.MouseDown, 0, EventModifiers.Control));
            Assert.AreEqual(typeof(PickingTool), ObliquePaintTool.ResolveTool(typeof(PaintTool), true));
            Assert.AreEqual(typeof(SelectTool), ObliquePaintTool.ResolveTool(typeof(MoveTool), true));
            Assert.AreEqual(typeof(PaintTool), ObliquePaintTool.ResolveTool(typeof(PaintTool), false));
        }

        [TestCase(GridLayout.CellSwizzle.XYZ)]
        [TestCase(GridLayout.CellSwizzle.XZY)]
        public void AssetDropUsesProjectedLayerAndUndo(GridLayout.CellSwizzle axes)
        {
            grid.cellSwizzle = axes;
            var go = new GameObject("Layer");
            go.transform.SetParent(grid.transform, false);
            go.transform.localPosition = new Vector3(3, 2, -1);
            var map = go.AddComponent<Tilemap>();
            var tile = ScriptableObject.CreateInstance<Tile>();
            try
            {
                var hit = go.transform.TransformPoint(Grid.Swizzle(axes, new Vector3(7f / 64, .25f, 2)));
                var normal = Grid.Swizzle(axes, Vector3.forward);
                var ray = new Ray(hit - normal, normal);
                Undo.IncrementCurrentGroup();
                Assert.True(ObliquePaintTool.DropTiles(layout, map, ray, 2, new TileBase[] { tile }));
                var cell = new Vector3Int(-1, 0, 2);
                Assert.AreSame(tile, map.GetTile(cell));
                Assert.False(map.HasTile(Vector3Int.zero));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.False(map.HasTile(cell));
                Undo.PerformRedo();
                Assert.AreSame(tile, map.GetTile(cell));
            }
            finally
            {
                Object.DestroyImmediate(tile);
            }
        }

        [Test]
        public void ReverseDragIncludesBothEndCells()
        {
            var rect = ObliquePaintTool.Region(new Vector3Int(19, -3, 2), new Vector3Int(15, -8, 2));
            Assert.AreEqual(new Vector3Int(15, -8, 2), rect.min);
            Assert.AreEqual(new Vector3Int(5, 6, 1), rect.size);
        }

        [Test]
        public void DragAcrossThreeCellsFillsTheMiddle()
        {
            CollectionAssert.AreEqual(new[] { Vector3Int.zero, Vector3Int.right },
                ObliquePaintTool.StrokeCells(Vector3Int.left, Vector3Int.right));
        }

        [Test]
        public void HoverPreviewRequiresThePointerInsideThisSceneCamera()
        {
            var size = new Vector2(1304, 610);
            Assert.True(ObliquePaintTool.ShowHover(true, new Vector2(346, 324), size));
            Assert.False(ObliquePaintTool.ShowHover(false, new Vector2(346, 324), size));
            Assert.False(ObliquePaintTool.ShowHover(true, new Vector2(346, 1180), size));
            Assert.False(ObliquePaintTool.ShowHover(true, new Vector2(-1, 0), size));
            Assert.False(ObliquePaintTool.ShowHover(true, new Vector2(1304, 0), size));
        }

        [Test]
        public void ShiftHidesPaintPreviewOnRepaint()
        {
            Assert.False(ObliquePaintTool.ShowSprite(EventType.Repaint, true));
            Assert.True(ObliquePaintTool.ShowSprite(EventType.Repaint, false));
        }

        [Test]
        public void SwitchingTargetStopsInterception()
        {
            var layer = new GameObject("Layer", typeof(UnityEngine.Tilemaps.Tilemap));
            try
            {
                layer.transform.SetParent(grid.transform);
                Assert.True(ObliquePaintTool.CanHandle(layer));
                layer.transform.SetParent(null);
                Assert.False(ObliquePaintTool.CanHandle(layer));
            }
            finally
            {
                Object.DestroyImmediate(layer);
            }
        }
    }
}
