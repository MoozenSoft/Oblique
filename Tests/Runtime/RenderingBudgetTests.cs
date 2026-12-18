using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Tests.PlayMode
{
    public class RenderingBudgetTests
    {
        private ObliqueGrid grid;
        private Tilemap map;
        private TilemapRenderer renderer;
        private Tile tile;
        private Sprite sprite;

        [SetUp]
        public void Prepare()
        {
            grid = new GameObject("Grid", typeof(Grid), typeof(ObliqueGrid)).GetComponent<ObliqueGrid>();
            grid.TrySetSkew(new Vector2(.25f, 0));
            var layer = new GameObject("Layer");
            layer.transform.SetParent(grid.transform, false);
            map = layer.AddComponent<Tilemap>();
            renderer = layer.AddComponent<TilemapRenderer>();
            tile = ScriptableObject.CreateInstance<Tile>();
            sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1);
            tile.sprite = sprite;
            tile.flags = TileFlags.None;
        }

        [TearDown]
        public void Clean()
        {
            Object.Destroy(grid.gameObject);
            Object.Destroy(tile);
            Object.Destroy(sprite);
        }

        [Test]
        public void MaskRetainsShearAndMirroring()
        {
            map.SetTile(Vector3Int.zero, tile);
            renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            var matrix = Matrix4x4.Scale(new Vector3(-1, 2, 1));
            matrix.m01 = .5f;
            map.SetTransformMatrix(Vector3Int.zero, matrix);
            grid.RefreshRendering();
            var view = map.GetComponentInChildren<SpriteRenderer>();
            foreach (var axis in new[] { Vector3.right, Vector3.up })
                Assert.Less(Vector3.Distance(matrix.MultiplyVector(axis), view.transform.TransformVector(axis)), 1e-5f);
        }

        [Test]
        public void SourceRenderingLayerMaskPropagatesToExistingChunks()
        {
            map.SetTile(Vector3Int.zero, tile);
            map.SetTile(Vector3Int.left, tile);
            grid.RefreshRendering();
            renderer.renderingLayerMask = 4;
            grid.RefreshRendering();
            var children = map.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            Assert.AreEqual(2, children.Length);
            Assert.True(children.All(r => r.renderingLayerMask == 4));
        }

        [Test]
        public void SameSpriteCanChangeGeometryAtRuntime()
        {
            map.SetTile(Vector3Int.zero, tile);
            grid.RefreshRendering();
            var mesh = map.GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.AreEqual(4, mesh.vertexCount);
            sprite.OverrideGeometry(new[] { Vector2.zero, Vector2.up, Vector2.right }, new ushort[] { 0, 1, 2 });
            map.RefreshTile(Vector3Int.zero);
            grid.RefreshRendering();
            Assert.AreEqual(3, mesh.vertexCount);
            sprite.OverrideGeometry(new[] { Vector2.zero, Vector2.up, Vector2.right * .5f }, new ushort[] { 0, 1, 2 });
            map.RefreshTile(Vector3Int.zero);
            grid.RefreshRendering();
            Assert.AreEqual(.5f, mesh.bounds.size.x, .001);
        }

        [Test]
        public void EditingOneCellDoesNotAllocateGeometryPerTile()
        {
            map.SetTilesBlock(new BoundsInt(0, 0, 0, 16, 16, 1), Enumerable.Repeat<TileBase>(tile, 256).ToArray());
            grid.RefreshRendering();
            map.SetColor(Vector3Int.zero, Color.green);
            grid.RefreshRendering();
            map.SetColor(Vector3Int.zero, Color.red);
            long start = System.GC.GetAllocatedBytesForCurrentThread();
            grid.RefreshRendering();
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - start;
            Assert.Less(allocated, 8192, "单个已预热块的刷新分配");
            Assert.AreEqual(Color.red, map.GetComponentInChildren<MeshFilter>().sharedMesh.colors[0]);
        }

        [Test]
        public void MixedSpritesReprojectAndInvalidateOnConcurrentEdit()
        {
            var second = ScriptableObject.CreateInstance<Tile>();
            var texture = new Texture2D(2, 2);
            var marker = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * .5f, 1);
            second.sprite = marker;
            try
            {
                var tiles = Enumerable.Range(0, 1024).Select(i => i / 32 == 8 ? second : tile).ToArray();
                map.SetTilesBlock(new BoundsInt(0, 0, 0, 32, 32, 1), tiles);
                grid.RefreshRendering();
                var runs = map.GetComponentsInChildren<MeshFilter>();
                Assert.AreEqual(3, runs.Length);
                var old = runs.Select(f => f.sharedMesh).ToArray();
                grid.TrySetSkew(new Vector2(-.25f, 0));
                grid.RefreshRendering();
                var row = old.Single(m => m.vertexCount == 32 * marker.vertices.Length);
                Assert.AreEqual(grid.AnchorToLocal(map, new Vector3Int(0, 8, 0)).x + 15.5f, row.bounds.center.x, .001f);
                map.SetTile(new Vector3Int(0, 8, 0), null);
                grid.TrySetSkew(new Vector2(.25f, 0));
                grid.RefreshRendering();
                Assert.AreEqual(31 * marker.vertices.Length, row.vertexCount);
            }
            finally
            {
                Object.Destroy(marker);
                Object.Destroy(texture);
                Object.Destroy(second);
            }
        }

        [Test]
        public void DenseBlockEditsPreserveHolesAndInvalidateOnTransform()
        {
            var bounds = new BoundsInt(-32, 0, 0, 32, 32, 1);
            map.SetTilesBlock(bounds, Enumerable.Repeat<TileBase>(tile, 1024).ToArray());
            grid.RefreshRendering();
            var mesh = map.GetComponentInChildren<MeshFilter>().sharedMesh;
            int original = mesh.vertexCount;
            map.SetTile(Vector3Int.left, null);
            grid.RefreshRendering();
            Assert.AreEqual(original - sprite.vertices.Length, mesh.vertexCount);
            grid.TrySetSkew(new Vector2(-.5f, 0));
            grid.RefreshRendering();
            Assert.AreEqual(original - sprite.vertices.Length, mesh.vertexCount);
            Assert.Less(mesh.bounds.min.x, -47f);
            map.SetTile(Vector3Int.left, tile);
            map.SetTransformMatrix(Vector3Int.left, Matrix4x4.Translate(50 * Vector3.right));
            grid.RefreshRendering();
            Assert.AreEqual(original, mesh.vertexCount);
            Assert.Greater(mesh.bounds.max.x, 48);
        }

        [Test]
        public void OverlapFollowsNativeChunkAndRowOrder()
        {
            renderer.sortOrder = TilemapRenderer.SortOrder.BottomLeft;
            var upper = new Vector3Int(15, 1, 0);
            var lower = new Vector3Int(16, 0, 0);
            map.SetTile(upper, tile);
            map.SetTile(lower, tile);
            map.SetColor(upper, new Color(1, 0, 0, .6f));
            map.SetColor(lower, new Color(0, 1, 0, .6f));
            grid.RefreshRendering();
            Assert.Greater(renderer.chunkSize.x, 16);
            var mesh = map.GetComponentsInChildren<MeshFilter>().Single().sharedMesh;
            Assert.AreEqual(1f, mesh.colors[0].g);
            Assert.AreEqual(1f, mesh.colors[mesh.vertexCount - 1].r);
        }

        [Test]
        public void MaskOrderDoesNotCollapseAtMaximumLayerOrder()
        {
            renderer.sortingOrder = short.MaxValue;
            renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            map.SetTile(Vector3Int.zero, tile);
            map.SetTile(Vector3Int.right, tile);
            grid.RefreshRendering();
            Assert.AreEqual(2, map.GetComponentsInChildren<SpriteRenderer>().Select(v => v.sortingOrder).Distinct().Count());
        }

        [Test]
        public void GlobalSkewReusesExistingMesh()
        {
            map.SetTile(Vector3Int.up, tile);
            grid.RefreshRendering();
            var mesh = map.GetComponentInChildren<MeshFilter>().sharedMesh;
            grid.TrySetSkew(new Vector2(-.25f, 0));
            grid.RefreshRendering();
            var active = map.GetComponentsInChildren<MeshFilter>().Single(f => f.GetComponent<Renderer>().enabled);
            Assert.AreSame(mesh, active.sharedMesh);
            Assert.AreEqual(.125f, mesh.bounds.center.x, .001f);
        }

        [UnityTest]
        public IEnumerator MaskChangesAndUnbindingRestoreNativeState()
        {
            renderer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            renderer.sortingOrder = 17;
            map.SetTile(Vector3Int.zero, tile);
            yield return null;
            var view = map.GetComponentInChildren<SpriteRenderer>();
            Assert.IsNotNull(view);
            Assert.AreEqual(renderer.maskInteraction, view.maskInteraction);
            Assert.AreEqual(17, view.sortingOrder);
            renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            yield return null;
            Assert.AreEqual(renderer.maskInteraction, map.GetComponentsInChildren<SpriteRenderer>().Single(v => v.enabled).maskInteraction);
            grid.enabled = false;
            Assert.False(renderer.forceRenderingOff);
            Assert.False(map.GetComponentsInChildren<SpriteRenderer>().Any(v => v.enabled));
        }
    }
}
