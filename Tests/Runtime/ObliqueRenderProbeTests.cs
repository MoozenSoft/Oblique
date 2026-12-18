using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Tests.PlayMode
{
    public class ObliqueRenderProbeTests
    {
        [Test]
        public void NativeRenderingPreservesTileData()
        {
            var root = new GameObject("Grid", typeof(Grid), typeof(ObliqueGrid));
            var layer = new GameObject("Layer");
            layer.transform.SetParent(root.transform, false);
            var map = layer.AddComponent<Tilemap>();
            layer.AddComponent<TilemapRenderer>();
            var tile = ScriptableObject.CreateInstance<Tile>();
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
            try
            {
                tile.sprite = sprite;
                tile.flags = TileFlags.LockTransform;
                tile.transform = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90));
                tile.color = Color.green;
                var cell = Vector3Int.left;
                map.SetTile(cell, tile);
                var probe = root.GetComponent<ObliqueGrid>();
                root.GetComponent<ObliqueGrid>().TrySetSkew(new Vector2(.25f, .125f));
                probe.RefreshRendering();
                probe.enabled = false;
                Assert.AreSame(tile, map.GetTile(cell));
                Assert.AreEqual(tile.flags, map.GetTileFlags(cell));
                Assert.AreEqual(tile.transform, map.GetTransformMatrix(cell));
                Assert.AreEqual(tile.color, map.GetColor(cell));
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(tile);
                Object.Destroy(sprite);
            }
        }

        [Test]
        public void DerivedViewTracksPaintAndErase()
        {
            var root = new GameObject("Grid", typeof(Grid), typeof(ObliqueGrid));
            var layer = new GameObject("Ground");
            layer.transform.SetParent(root.transform, false);
            var map = layer.AddComponent<Tilemap>();
            var renderer = layer.AddComponent<TilemapRenderer>();
            var tile = ScriptableObject.CreateInstance<Tile>();
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
            try
            {
                tile.sprite = sprite;
                var probe = root.GetComponent<ObliqueGrid>();
                map.SetTile(Vector3Int.zero, tile);
                probe.RefreshRendering();
                Assert.True(renderer.forceRenderingOff);
                var view = layer.GetComponentInChildren<MeshRenderer>();
                Assert.True(view.enabled);
                var layout = root.GetComponent<ObliqueGrid>();
                layout.enabled = false;
                probe.RefreshRendering();
                Assert.False(renderer.forceRenderingOff);
                Assert.False(view.enabled);
                layout.enabled = true;
                probe.RefreshRendering();
                Assert.True(renderer.forceRenderingOff);
                Assert.True(layer.GetComponentsInChildren<MeshRenderer>().Any(v => v.enabled));
                Assert.AreEqual(Matrix4x4.identity, map.GetTransformMatrix(Vector3Int.zero));
                map.ClearAllTiles();
                probe.RefreshRendering();
                Assert.False(layer.GetComponentsInChildren<MeshRenderer>().Any(v => v.enabled));
                probe.enabled = false;
                Assert.False(renderer.forceRenderingOff);
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(tile);
                Object.Destroy(sprite);
            }
        }
    }
}
