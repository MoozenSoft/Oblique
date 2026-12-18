using System.Collections.Generic;
using System.Linq;
using Moozensoft.Oblique.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class BrushPreviewTests
    {
        private sealed class CustomBrush : GridBrushBase, IObliqueBrush
        {
            public BoundsInt GetFootprint(Vector3Int cell) => new BoundsInt(cell, Vector3Int.one);
            public IEnumerable<TileChangeData> GetPreview(Tilemap map, Vector3Int cell)
            {
                yield return new TileChangeData(cell, map.GetTile(cell), Color.blue, Matrix4x4.identity);
            }
        }

        [Test]
        public void CustomBrushSuppliesLogicalPreview()
        {
            var brush = ScriptableObject.CreateInstance<CustomBrush>();
            var target = new GameObject("Layer", typeof(Tilemap));
            try
            {
                var result = ObliquePaintTool.PreviewFor(typeof(PaintTool), target.GetComponent<Tilemap>(),
                    brush, Vector3Int.left, brush.GetFootprint(Vector3Int.left)).Single();
                Assert.AreEqual(Vector3Int.left, result.position);
                Assert.AreEqual(Color.blue, result.color);
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(brush);
            }
        }

        [TestCase(2, -2, 0)]
        [TestCase(0, 0, 1)]
        [TestCase(1, 0, 0)]
        public void FillPreviewMatchesNativeExpansionAndKeepsCursorOnSameTile(int x, int y, int z)
        {
            var target = new GameObject("Layer", typeof(Tilemap));
            var brush = ScriptableObject.CreateInstance<GridBrush>();
            var tile = ScriptableObject.CreateInstance<Tile>();
            try
            {
                var map = target.GetComponent<Tilemap>();
                map.SetTile(Vector3Int.right, tile);
                var before = map.cellBounds;
                var cell = new Vector3Int(x, y, z);
                brush.Init(Vector3Int.one);
                brush.SetTile(Vector3Int.zero, tile);
                var items = ObliquePaintTool.PreviewFor(typeof(FillTool), map, brush, cell, before).ToArray();
                Assert.True(items.Any(item => item.position == cell && item.tile == tile));
                Assert.AreEqual(before, map.cellBounds);
                Assert.AreEqual(cell == Vector3Int.right, map.HasTile(cell));
                if (cell == Vector3Int.right)
                {
                    Assert.AreEqual(1, items.Length);
                    return;
                }
                brush.FloodFill(map, target, cell);
                var painted = new List<Vector3Int>();
                foreach (var pos in map.cellBounds.allPositionsWithin)
                    if (pos != Vector3Int.right && map.HasTile(pos))
                        painted.Add(pos);
                CollectionAssert.AreEquivalent(painted, items.Select(item => item.position));
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(brush);
                Object.DestroyImmediate(tile);
            }
        }

        [Test]
        public void FillPreviewStopsAtOtherTile()
        {
            var target = new GameObject("Layer", typeof(Tilemap));
            var brush = ScriptableObject.CreateInstance<GridBrush>();
            var source = ScriptableObject.CreateInstance<Tile>();
            var replacement = ScriptableObject.CreateInstance<Tile>();
            try
            {
                var map = target.GetComponent<Tilemap>();
                map.SetTile(Vector3Int.zero, source);
                map.SetTile(Vector3Int.left, source);
                map.SetTile(Vector3Int.right * 2, source);
                brush.Init(Vector3Int.one);
                brush.SetTile(Vector3Int.zero, replacement);
                var preview = ObliquePaintTool.PreviewFor(typeof(FillTool), map, brush, Vector3Int.zero, map.cellBounds);
                CollectionAssert.AreEquivalent(new[] { Vector3Int.zero, Vector3Int.left }, preview.Select(item => item.position));
                Assert.AreSame(source, map.GetTile(Vector3Int.zero));
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(brush);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(replacement);
            }
        }

        [Test]
        public void BoxRepeatsBrushAndMoveCopiesCellAppearance()
        {
            var brush = ScriptableObject.CreateInstance<GridBrush>();
            var tile = ScriptableObject.CreateInstance<Tile>();
            var target = new GameObject("Layer", typeof(Tilemap));
            try
            {
                var map = target.GetComponent<Tilemap>();
                brush.Init(Vector3Int.one);
                brush.SetTile(Vector3Int.zero, tile);
                var bounds = new BoundsInt(Vector3Int.left, new Vector3Int(2, 1, 1));
                var box = ObliquePaintTool.PreviewFor(typeof(BoxTool), map, brush, Vector3Int.zero, bounds).ToArray();
                Assert.AreEqual(2, box.Length);
                Assert.AreSame(tile, box[1].tile);
                tile.flags = TileFlags.None;
                map.SetTile(Vector3Int.zero, tile);
                map.SetColor(Vector3Int.zero, Color.green);
                var m = Matrix4x4.Scale(new Vector3(-1, 1, 1));
                map.SetTransformMatrix(Vector3Int.zero, m);
                var item = ObliquePaintTool.MovedItems(map, bounds, Vector3Int.up).Single();
                Assert.AreEqual(Vector3Int.up, item.position);
                Assert.AreEqual(Color.green, item.color);
                Assert.AreEqual(m, item.transform);
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(brush);
                Object.DestroyImmediate(tile);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FloodPreviewMatchesLockedTileAndEmptyBrush(bool erase)
        {
            var go = new GameObject("Layer", typeof(Tilemap));
            var brush = ScriptableObject.CreateInstance<GridBrush>();
            var source = ScriptableObject.CreateInstance<Tile>();
            var tile = ScriptableObject.CreateInstance<Tile>();
            try
            {
                var map = go.GetComponent<Tilemap>();
                map.SetTile(Vector3Int.zero, source);
                map.SetTile(Vector3Int.right, source);
                tile.flags = TileFlags.LockAll;
                tile.color = Color.red;
                tile.transform = Matrix4x4.Scale(new Vector3(-1, 1, 1));
                brush.Init(Vector3Int.one);
                brush.SetTile(Vector3Int.zero, erase ? null : tile);
                var items = ObliquePaintTool.PreviewFor(typeof(FillTool), map, brush, Vector3Int.zero, map.cellBounds).ToArray();
                CollectionAssert.AreEquivalent(new[] { Vector3Int.zero, Vector3Int.right }, items.Select(i => i.position));
                Assert.AreSame(source, map.GetTile(Vector3Int.zero));
                brush.FloodFill(map, go, Vector3Int.zero);
                foreach (var item in items)
                {
                    Assert.AreSame(map.GetTile(item.position), item.tile);
                    if (erase) continue;
                    Assert.AreEqual(map.GetColor(item.position), item.color);
                    Assert.AreEqual(map.GetTransformMatrix(item.position), item.transform);
                }
                if (erase)
                    Assert.IsEmpty(ObliquePaintTool.PreviewFor(typeof(FillTool), map, brush, Vector3Int.zero, map.cellBounds));
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(brush);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(tile);
            }
        }
    }
}
