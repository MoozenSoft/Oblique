using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;
using Moozensoft.Oblique.Editor.Extras;
using Moozensoft.Oblique.Editor;

namespace Moozensoft.Oblique.Extras.Tests.EditMode
{
    public class BrushCompatibilityTests
    {
        private Tilemap map;
        private Tile tile;
        private ObliqueGrid grid;
        private readonly Vector3Int cell = new Vector3Int(-3, 2, 0);

        [SetUp]
        public void SetUp()
        {
            grid = new GameObject("Grid", typeof(Grid), typeof(ObliqueGrid)).GetComponent<ObliqueGrid>();
            grid.TrySetSkew(new Vector2(.25f, 0));
            var go = new GameObject("Layer");
            go.transform.SetParent(grid.transform, false);
            map = go.AddComponent<Tilemap>();
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.flags = TileFlags.None;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(grid.gameObject);
            Object.DestroyImmediate(tile);
        }

        [Test]
        public void RandomBrushMovePreservesSourceAndOverlap()
        {
            var random = ScriptableObject.CreateInstance<RandomBrush>();
            var other = ScriptableObject.CreateInstance<Tile>();
            try
            {
                random.Init(Vector3Int.one);
                random.randomTileChangeDataSets = new[] { new RandomBrush.RandomTileChangeDataSet
                {
                    randomTileChangeData = new[] { new TileChangeData(Vector3Int.zero, other, Color.red, Matrix4x4.identity) }
                }};
                var matrix = Matrix4x4.Scale(new Vector3(-1, 2, 1));
                map.SetTile(cell, tile);
                map.SetColor(cell, Color.green);
                map.SetTransformMatrix(cell, matrix);
                map.SetTile(cell + Vector3Int.right * 2, tile);
                var from = new BoundsInt(cell, new Vector3Int(3, 1, 1));
                var to = new BoundsInt(cell + Vector3Int.right, from.size);
                map.SetTileFlags(cell, TileFlags.LockAll);
                Undo.RegisterCompleteObjectUndo(map, "移动回归");
                ObliquePaintTool.MoveSelection(map, from, to);
                Assert.False(map.HasTile(cell));
                Assert.AreSame(tile, map.GetTile(to.min));
                Assert.AreEqual(Color.green, map.GetColor(to.min));
                Assert.AreEqual(matrix, map.GetTransformMatrix(to.min));
                Assert.AreEqual(TileFlags.LockAll, map.GetTileFlags(to.min));
                Assert.False(map.HasTile(to.min + Vector3Int.right));
                Assert.AreSame(tile, map.GetTile(to.min + Vector3Int.right * 2));
                Assert.AreSame(other, random.randomTileChangeDataSets[0].randomTileChangeData[0].tile);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.AreSame(tile, map.GetTile(cell));
                Assert.False(map.HasTile(to.min));
                Undo.PerformRedo();
                Assert.AreSame(tile, map.GetTile(to.min));
            }
            finally
            {
                Object.DestroyImmediate(random);
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void LinePreviewAndStrokeVisitSameCells()
        {
            var brush = ScriptableObject.CreateInstance<LineBrush>();
            try
            {
                brush.Init(Vector3Int.one);
                brush.SetTile(Vector3Int.zero, tile);
                brush.Paint(map, map.gameObject, cell);
                var end = cell + new Vector3Int(5, 2, 0);
                var preview = ExtrasBrushes.Preview(brush, end).ToArray();
                Assert.AreEqual(6, preview.Length);
                brush.Paint(map, map.gameObject, end);
                foreach (var item in preview)
                    Assert.AreSame(item.tile, map.GetTile(item.position));
            }
            finally { Object.DestroyImmediate(brush); }
        }

        [Test]
        public void RandomPreviewMatchesWrittenTileAndColor()
        {
            var brush = ScriptableObject.CreateInstance<RandomBrush>();
            var other = ScriptableObject.CreateInstance<Tile>();
            other.flags = TileFlags.None;
            try
            {
                brush.Init(Vector3Int.one);
                brush.randomTileChangeDataSets = new[] { tile, other }.Select(t =>
                    new RandomBrush.RandomTileChangeDataSet { randomTileChangeData = new[] {
                        new TileChangeData(Vector3Int.zero, t, t == tile ? Color.red : Color.green, Matrix4x4.identity) } }).ToArray();
                var expected = ExtrasBrushes.Preview(brush, cell).Single();
                Assert.True(ExtrasBrushes.TryPaint(brush, map, cell));
                Assert.AreSame(expected.tile, map.GetTile(cell));
                Assert.AreEqual(expected.color, map.GetColor(cell));
            }
            finally
            {
                Object.DestroyImmediate(brush);
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void ObjectPreviewUsesChildSpriteWithoutInstantiatingPrefab()
        {
            var root = new GameObject("Template");
            var child = new GameObject("Art", typeof(SpriteRenderer));
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = Vector3.right;
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
            child.GetComponent<SpriteRenderer>().sprite = sprite;
            try
            {
                using var preview = new ObliquePreview();
                Assert.True(ObjectBrushTool.AppendObject(preview, root, Matrix4x4.identity));
                Assert.AreEqual(sprite.vertices.Length, preview.VertexCount);
                Assert.AreEqual(1, root.transform.childCount);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(sprite);
            }
        }

        [Test]
        public void ObjectBrushPlacesOnceAndErasesOnlyItsOwnObject()
        {
            var brush = ScriptableObject.CreateInstance<GameObjectBrush>();
            var template = new GameObject("Template");
            var existing = new GameObject("Existing");
            existing.transform.SetParent(map.transform);
            try
            {
                brush.Init(Vector3Int.one);
                brush.SetGameObject(Vector3Int.zero, template);
                var parent = map.transform;
                ObjectBrushTool.Apply(brush, grid, parent, cell, false);
                ObjectBrushTool.Apply(brush, grid, parent, cell, false);
                Assert.AreEqual(2, parent.childCount);
                var placed = parent.GetChild(1);
                Assert.Less(Vector3.Distance(grid.AnchorToWorld(map, cell), placed.position), .001f);
                existing.transform.position = map.GetCellCenterWorld(cell);
                var region = new BoundsInt(cell, new Vector3Int(2, 1, 1));
                ObjectBrushTool.ApplyBox(brush, grid, parent, region, false);
                Assert.AreEqual(3, parent.childCount);
                Assert.True(ObjectBrushTool.Move(parent, region, Vector3Int.right));
                Assert.AreEqual(cell + Vector3Int.right, placed.GetComponent<ObliquePlacement>().Cell);
                Assert.AreEqual(map.GetCellCenterWorld(cell), existing.transform.position);
                Assert.False(ObjectBrushTool.Move(parent, new BoundsInt(cell + Vector3Int.right, Vector3Int.one), Vector3Int.right));
                Assert.True(ObjectBrushTool.Move(parent, new BoundsInt(region.min + Vector3Int.right, region.size), Vector3Int.left));
                ObjectBrushTool.Pick(brush, parent, region, Vector3Int.zero);
                Assert.AreEqual(region.size, brush.size);
                Assert.True(brush.cells[0].gameObject);
                ObjectBrushTool.ApplyBox(brush, grid, parent, region, true);
                Assert.AreEqual(1, parent.childCount);
                Assert.True(existing);
            }
            finally
            {
                brush.Reset();
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(brush);
            }
        }

        [Test]
        public void SelectedRectangleObjectCanBeAdoptedWithoutTouchingOtherChildren()
        {
            var brush = ScriptableObject.CreateInstance<GameObjectBrush>();
            var template = new GameObject("Legacy");
            var other = new GameObject("Other");
            try
            {
                grid.enabled = false;
                brush.Init(Vector3Int.one);
                brush.SetGameObject(Vector3Int.zero, template);
                brush.SetScale(Vector3Int.zero, Vector3.one);
                brush.SetOrientation(Vector3Int.zero, Quaternion.identity);
                brush.Paint(map, map.gameObject, cell);
                var legacy = map.transform.GetChild(0);
                var before = legacy.localPosition;
                other.transform.SetParent(map.transform, false);
                other.transform.localPosition = before;
                grid.enabled = true;
                Assert.True(ObjectBrushTool.Adopt(legacy, brush.m_Anchor));
                Assert.AreEqual(cell, legacy.GetComponent<ObliquePlacement>().Cell);
                Assert.AreEqual(grid.AnchorToWorld(map, cell), legacy.position);
                Assert.False(ObjectBrushTool.Adopt(other.transform, brush.m_Anchor));
                Assert.False(other.GetComponent<ObliquePlacement>());
                ObjectBrushTool.Apply(brush, grid, map.transform, cell, false);
                Assert.AreEqual(2, map.transform.childCount);
                ObjectBrushTool.Pick(brush, map.transform, new BoundsInt(cell, Vector3Int.one), Vector3Int.zero);
                Assert.True(brush.cells[0].gameObject);
                ObjectBrushTool.Apply(brush, grid, map.transform, cell, true);
                Assert.False(legacy);
                Assert.AreEqual(before, other.transform.localPosition);
            }
            finally
            {
                brush.Reset();
                if (template) Object.DestroyImmediate(template);
                Object.DestroyImmediate(brush);
            }
        }
    }
}
