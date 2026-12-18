using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UIElements;
using Moozensoft.Oblique.Editor;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class FinishingTests
    {
        private sealed class UnsupportedBrush : GridBrushBase { }

        [Test]
        public void UnknownBrushAndToolRetainNativeDrawing()
        {
            var unknown = ScriptableObject.CreateInstance<UnsupportedBrush>();
            var standard = ScriptableObject.CreateInstance<GridBrush>();
            try
            {
                Assert.False(ObliquePaintTool.HandlesBrush(typeof(PaintTool), unknown));
                Assert.False(ObliquePaintTool.HandlesBrush(typeof(FinishingTests), standard));
                Assert.True(ObliquePaintTool.HandlesBrush(typeof(PaintTool), standard));
            }
            finally
            {
                Object.DestroyImmediate(unknown);
                Object.DestroyImmediate(standard);
            }
        }

        [Test]
        public void SelectionRemainsVisibleAfterDrag()
        {
            var selection = new BoundsInt(1, 2, 3, 3, 3, 1);
            var hover = new BoundsInt(7, 8, 3, 1, 1, 1);
            Assert.AreEqual(selection, ObliquePaintTool.SelectionBounds(typeof(SelectTool), selection, hover, false, Vector3Int.zero));
            Assert.AreEqual(hover, ObliquePaintTool.SelectionBounds(typeof(SelectTool), selection, hover, true, Vector3Int.zero));
        }

        [Test]
        public void ScenePassRestoresNativeCallbacksAndRejectsOtherVersions()
        {
            Assert.False(ObliqueScenePass.Supports("6000.5.0f1"));
            Assert.True(ObliqueScenePass.Supports("6000.6.12f1"));
            var before = ObliqueScenePass.NativeCount();
            Assert.GreaterOrEqual(before, 1);
            try
            {
                ObliqueScenePass.Suspend();
                Assert.AreEqual(0, ObliqueScenePass.NativeCount());
            }
            finally { ObliqueScenePass.Restore(); }
            Assert.AreEqual(before, ObliqueScenePass.NativeCount());
        }

        [Test]
        public void EveryClipboardGetsOneProjectionAndSwitchingBackRemovesIt()
        {
            var window = ScriptableObject.CreateInstance<ClipboardWindow>();
            try
            {
                window.ShowUtility();
                var root = window.rootVisualElement;
                root.Add(new TilePaletteClipboardElement());
                root.Add(new TilePaletteClipboardElement());
                ObliquePalette.UpdateClipboards(root, true);
                ObliquePalette.UpdateClipboards(root, true);
                Assert.AreEqual(2, root.Query(className: "oblique-clipboard").ToList().Count);
                ObliquePalette.UpdateClipboards(root, false);
                Assert.AreEqual(0, root.Query(className: "oblique-clipboard").ToList().Count);
            }
            finally { window.Close(); }
        }

        private sealed class ClipboardWindow : EditorWindow { }

        [Test]
        public void PreviewBuildsAllSpritesWithoutCreatingSceneObjects()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1);
            var before = Object.FindObjectsByType<SpriteRenderer>().Length;
            try
            {
                using var batch = new ObliquePreview();
                for (int i = 0; i < 1024; i++)
                    batch.Append(sprite, Matrix4x4.Translate(i * Vector3.right), Color.green);
                Assert.AreEqual(1024 * sprite.vertices.Length, batch.VertexCount);
                Assert.AreEqual(before, Object.FindObjectsByType<SpriteRenderer>().Length);
            }
            finally { Object.DestroyImmediate(sprite); }
        }

        [Test]
        public void HugeBrushPreviewsAreBoundedAroundThePointer()
        {
            var brush = ScriptableObject.CreateInstance<GridBrush>();
            var go = new GameObject("Layer", typeof(Tilemap));
            var tile = ScriptableObject.CreateInstance<Tile>();
            try
            {
                brush.Init(Vector3Int.one);
                brush.SetTile(Vector3Int.zero, tile);
                var map = go.GetComponent<Tilemap>();
                map.SetTile(Vector3Int.zero, tile);
                map.SetTile(new Vector3Int(4095, 4095, 0), tile);
                var cell = new Vector3Int(2000, 2000, 0);
                foreach (var tool in new[] { typeof(BoxTool), typeof(FillTool) })
                {
                    var preview = ObliquePaintTool.PreviewFor(tool, map, brush, cell, map.cellBounds)
                        .Take(16385).Select(item => item.position).ToList();
                    Assert.Contains(cell, preview);
                    Assert.That(preview.Count, Is.InRange(1024, 16384));
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(tile);
                Object.DestroyImmediate(brush);
            }
        }

        [Test]
        public void NonContiguousFillMatchesNativeSwapIncludingOtherLayers()
        {
            var go = new GameObject("Layer", typeof(Tilemap));
            var source = ScriptableObject.CreateInstance<Tile>();
            var replacement = ScriptableObject.CreateInstance<Tile>();
            var brush = ScriptableObject.CreateInstance<GridBrush>();
            try
            {
                brush.Init(Vector3Int.one);
                replacement.flags = TileFlags.LockAll;
                replacement.color = Color.green;
                replacement.transform = Matrix4x4.Scale(new Vector3(-1, 1, 1));
                brush.SetTile(Vector3Int.zero, replacement);
                using var so = new SerializedObject(brush);
                so.FindProperty("m_FloodFillContiguousOnly").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                var map = go.GetComponent<Tilemap>();
                var cells = new[] { Vector3Int.zero, new Vector3Int(-20, 7, -2), new Vector3Int(100, 1, 0) };
                foreach (var pos in cells)
                    map.SetTile(pos, source);
                var preview = ObliquePaintTool.PreviewFor(typeof(FillTool), map, brush, Vector3Int.zero, map.cellBounds).ToArray();
                CollectionAssert.AreEquivalent(cells, preview.Select(item => item.position));
                brush.FloodFill(map, go, Vector3Int.zero);
                foreach (var item in preview)
                {
                    Assert.AreSame(map.GetTile(item.position), item.tile);
                    Assert.AreEqual(map.GetTransformMatrix(item.position), item.transform);
                    Assert.AreEqual(map.GetColor(item.position), item.color);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(brush);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(replacement);
            }
        }
    }
}
