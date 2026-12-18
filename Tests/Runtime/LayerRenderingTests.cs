using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Tests.PlayMode
{
    public class LayerRenderingTests
    {
        private ObliqueGrid grid;
        private Tilemap map;
        private TilemapRenderer source;
        private Tile tile;
        private Sprite sprite;
        private readonly Vector3Int cell = new Vector3Int(-33, 4, 2);

        [SetUp]
        public void SetUp()
        {
            var root = new GameObject("Grid", typeof(Grid), typeof(ObliqueGrid));
            grid = root.GetComponent<ObliqueGrid>();
            grid.TrySetSkew(new Vector2(.25f, .125f));
            var layer = new GameObject("Layer");
            layer.transform.SetParent(root.transform, false);
            map = layer.AddComponent<Tilemap>();
            source = layer.AddComponent<TilemapRenderer>();
            tile = ScriptableObject.CreateInstance<Tile>();
            sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f, 1);
            tile.sprite = sprite;
            tile.flags = TileFlags.None;
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(grid.gameObject);
            Object.Destroy(tile);
            Object.Destroy(sprite);
        }

        private MeshFilter[] Views => map.GetComponentsInChildren<MeshFilter>()
            .Where(v => v.GetComponent<Renderer>().enabled).ToArray();

        [UnityTest]
        public IEnumerator NegativeChunkTracksNativeChangesAndRestoresSource()
        {
            map.SetTile(cell, tile);
            yield return null;
            Assert.True(source.forceRenderingOff);
            Assert.AreEqual(1, Views.Length);
            var view = Views[0];
            Assert.Less(Vector3.Distance(grid.AnchorToWorld(map, cell), view.GetComponent<Renderer>().bounds.center), .001f);
            map.SetColor(cell, Color.red);
            var matrix = Matrix4x4.TRS(Vector3.right, Quaternion.identity, new Vector3(-2, 1, 1));
            map.SetTransformMatrix(cell, matrix);
            yield return null;
            Assert.AreEqual(Color.red, Views[0].sharedMesh.colors[0]);
            Assert.AreEqual(2, Views[0].sharedMesh.bounds.size.x, .001);
            Assert.AreEqual(matrix, map.GetTransformMatrix(cell));
            map.ClearAllTiles();
            yield return null;
            Assert.AreEqual(0, Views.Length);
            grid.enabled = false;
            Assert.False(source.forceRenderingOff);
        }

        [UnityTest]
        public IEnumerator MatrixOnlyChangeRefreshesOneChunk()
        {
            map.SetTile(cell, tile);
            map.SetTile(Vector3Int.zero, tile);
            yield return null;
            var other = Views.Single(v => v.sharedMesh.bounds.center.x > 0);
            map.SetTransformMatrix(cell, Matrix4x4.Scale(new Vector3(3, 1, 1)));
            yield return null;
            Assert.True(Views.Any(v => Mathf.Abs(v.sharedMesh.bounds.size.x - 3) < .001f));
            Assert.Contains(other, Views);
        }

        [UnityTest]
        public IEnumerator GroupsByChunkAndLayerAndHonorsIndividual()
        {
            map.SetTiles(new[] { cell, cell + Vector3Int.left, cell + Vector3Int.right, cell + Vector3Int.forward },
                new TileBase[] { tile, tile, tile, tile });
            yield return null;
            Assert.AreEqual(3, Views.Length);
            source.mode = TilemapRenderer.Mode.Individual;
            yield return null;
            var sprites = map.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled).ToArray();
            Assert.AreEqual(4, sprites.Length);
            grid.TrySetSkew(new Vector2(-.25f, 0));
            yield return null;
            Assert.True(sprites.Any(v => Vector3.Distance(v.bounds.center, grid.AnchorToWorld(map, cell)) < .001f));
        }

        [UnityTest]
        public IEnumerator ReparentingToNewGridReleasesOldRendererOwnership()
        {
            map.SetTile(cell, tile);
            yield return null;
            var second = new GameObject("New grid", typeof(Grid), typeof(ObliqueGrid)).GetComponent<ObliqueGrid>();
            try
            {
                map.transform.SetParent(second.transform, false);
                second.RefreshRendering();
                grid.RefreshRendering();
                second.RefreshRendering();
                Assert.AreEqual(1, Views.Length);
                second.enabled = false;
                Assert.False(source.forceRenderingOff);
            }
            finally
            {
                Object.Destroy(second.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator AttachedObjectKeepsIdentityAndPoseAcrossProjectionChanges()
        {
            var template = new GameObject("Tile child");
            try
            {
                tile.gameObject = template;
                map.SetTile(cell, tile);
                yield return null;
                var instance = map.GetInstantiatedObject(cell);
                Assert.IsNotNull(instance);
                source.enabled = false;
                grid.RefreshRendering();
                Assert.Less(Vector3.Distance(grid.AnchorToWorld(map, cell), instance.transform.position), .001f);
                var scale = new Vector3(2, 3, 1);
                instance.transform.localScale = scale;
                instance.transform.localRotation = Quaternion.Euler(0, 0, 30);
                grid.TrySetSkew(new Vector2(-.25f, 0));
                yield return null;
                Assert.AreSame(instance, map.GetInstantiatedObject(cell));
                Assert.Less(Vector3.Distance(grid.AnchorToWorld(map, cell), instance.transform.position), .001f);
                Assert.AreEqual(scale, instance.transform.localScale);
                Assert.AreEqual(30, instance.transform.localEulerAngles.z, .01f);
                grid.enabled = false;
                Assert.Less(Vector3.Distance(map.GetCellCenterWorld(cell), instance.transform.position), .001f);
                map.SetTile(cell, null);
                yield return null;
                Assert.False(map.GetInstantiatedObject(cell));
            }
            finally
            {
                Object.Destroy(template);
            }
        }

        [UnityTest]
        public IEnumerator RectangleMovementSurvivesReturningToOblique()
        {
            var go = new GameObject("Moved");
            go.transform.SetParent(map.transform, false);
            var placed = go.AddComponent<ObliquePlacement>();
            placed.Place(Vector3Int.zero, map.tileAnchor, Vector3.zero);
            grid.enabled = false;
            yield return null;
            var destination = new Vector3Int(-2, 3, 1);
            var delta = new Vector3(.125f, -.125f, 0);
            go.transform.localPosition = map.GetCellCenterLocal(destination) + delta;
            grid.enabled = true;
            yield return null;
            Assert.AreEqual(destination, placed.Cell);
            Assert.AreEqual(grid.AnchorToLocal(map, destination) + delta, go.transform.localPosition);
            grid.enabled = false;
            yield return null;
            Assert.AreEqual(map.GetCellCenterLocal(destination) + delta, go.transform.localPosition);
        }

        [UnityTest]
        public IEnumerator PlacementStopsDrivingAfterLayoutIsDisabled()
        {
            var go = new GameObject("Object");
            go.transform.SetParent(map.transform);
            var placed = go.AddComponent<ObliquePlacement>();
            placed.Place(cell, map.tileAnchor, Vector3.zero);
            grid.enabled = false;
            yield return null;
            Assert.AreEqual(map.GetCellCenterLocal(cell), go.transform.localPosition);
            go.transform.localPosition = Vector3.one;
            yield return null;
            Assert.AreEqual(Vector3.one, go.transform.localPosition);
        }

        [UnityTest]
        public IEnumerator RoundTripBetweenGridsInSameFrameRestoresRenderer()
        {
            map.SetTile(cell, tile);
            yield return null;
            var second = new GameObject("B", typeof(Grid), typeof(ObliqueGrid)).GetComponent<ObliqueGrid>();
            try
            {
                map.transform.SetParent(second.transform, false);
                second.RefreshRendering();
                map.transform.SetParent(grid.transform, false);
                grid.RefreshRendering();
                second.RefreshRendering();
                Assert.True(source.forceRenderingOff);
                Assert.AreEqual(1, Views.Length);
            }
            finally { Object.Destroy(second.gameObject); }
        }

        [UnityTest]
        public IEnumerator NestedGridOwnsItsLayer()
        {
            var other = new GameObject("Nested", typeof(Grid));
            other.transform.SetParent(grid.transform, false);
            map.transform.SetParent(other.transform, false);
            map.SetTile(cell, tile);
            yield return null;
            Assert.False(source.forceRenderingOff);
        }

        [UnityTest]
        public IEnumerator AttachedObjectsDoNotRequireRenderer()
        {
            Object.Destroy(source);
            yield return null;
            var template = new GameObject("Object only");
            try
            {
                tile.sprite = null;
                tile.gameObject = template;
                map.SetTile(cell, tile);
                yield return null;
                yield return null;
                var instance = map.GetInstantiatedObject(cell);
                Assert.IsNotNull(instance);
                Assert.AreEqual(grid.AnchorToWorld(map, cell), instance.transform.position);
                grid.TrySetSkew(new Vector2(-.25f, 0));
                yield return null;
                Assert.AreEqual(grid.AnchorToWorld(map, cell), instance.transform.position);
                var added = map.gameObject.AddComponent<TilemapRenderer>();
                yield return null;
                Assert.True(added.forceRenderingOff);
                Assert.AreEqual(grid.AnchorToWorld(map, cell), instance.transform.position);
                Object.Destroy(added);
                yield return null;
                yield return null;
                Assert.AreEqual(grid.AnchorToWorld(map, cell), instance.transform.position);
                grid.enabled = false;
                Assert.AreEqual(map.GetCellCenterWorld(cell), instance.transform.position);
            }
            finally { Object.Destroy(template); }
        }

        [UnityTest]
        public IEnumerator GeometryCacheFollowsLiveBlocks()
        {
            var second = ScriptableObject.CreateInstance<Tile>();
            second.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero, 1);
            try
            {
                map.SetTile(cell, tile);
                map.SetTile(Vector3Int.zero, tile);
                yield return null;
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var layers = (IDictionary)typeof(ObliqueGrid).GetField("layers", flags).GetValue(grid);
                var layer = layers[map];
                var cache = (IDictionary)layer.GetType().GetField("geometry", flags).GetValue(layer);
                map.SetTile(cell, second);
                yield return null;
                Assert.AreEqual(2, cache.Count);
                map.SetTile(Vector3Int.zero, null);
                yield return null;
                Assert.AreEqual(1, cache.Count);
                map.ClearAllTiles();
                yield return null;
                Assert.AreEqual(0, cache.Count);
            }
            finally
            {
                Object.Destroy(second.sprite);
                Object.Destroy(second);
            }
        }

        [UnityTest]
        public IEnumerator IndividualSortsFromFootAndKeepsVisibleCrown()
        {
            source.mode = TilemapRenderer.Mode.Individual;
            var tree = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(.5f, 0), .25f);
            try
            {
                tile.sprite = tree;
                map.SetTile(cell, tile);
                yield return null;
                var renderer = map.GetComponentsInChildren<SpriteRenderer>().Single(r => r.enabled);
                Assert.AreEqual(SpriteSortPoint.Pivot, renderer.spriteSortPoint);
                var foot = grid.AnchorToWorld(map, cell);
                Assert.AreEqual(foot, renderer.transform.position);
                Assert.True(renderer.bounds.Contains(foot + Vector3.up * 3));
            }
            finally { Object.Destroy(tree); }
        }

        [UnityTest]
        public IEnumerator ShrinkingMixedBlockReleasesUnusedGeometrySlots()
        {
            source.chunkSize = new Vector3Int(2, 2, 1);
            var other = ScriptableObject.CreateInstance<Tile>();
            other.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero, 1);
            try
            {
                var cells = new[] { Vector3Int.zero, Vector3Int.right, Vector3Int.up, new Vector3Int(1, 1, 0) };
                map.SetTiles(cells, new TileBase[] { tile, other, tile, other });
                yield return null;
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var layers = (IDictionary)typeof(ObliqueGrid).GetField("layers", flags).GetValue(grid);
                var layer = layers[map];
                var mixed = (IDictionary)layer.GetType().GetField("mixed", flags).GetValue(layer);
                Assert.True(mixed.Contains(Vector3Int.zero));
                map.SetTiles(new[] { cells[2], cells[3] }, new TileBase[2]);
                yield return null;
                var snapshot = (System.Array)mixed[Vector3Int.zero];
                Assert.IsNotNull(snapshot);
                for (int i = 2; i < snapshot.Length; i++)
                {
                    var slot = snapshot.GetValue(i);
                    Assert.IsNull(slot.GetType().GetField("Item2").GetValue(slot));
                }
            }
            finally
            {
                Object.Destroy(other.sprite);
                Object.Destroy(other);
            }
        }
    }
}
