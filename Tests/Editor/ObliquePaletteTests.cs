using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEditor.Tilemaps;
using UnityEngine.UIElements;
using Moozensoft.Oblique.Editor;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class ObliquePaletteTests
    {
        private sealed class TestWindow : UnityEditor.EditorWindow { }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void AllTargetPopupButtonsAreGuarded(int button)
        {
            var window = ScriptableObject.CreateInstance<TestWindow>();
            try
            {
                window.ShowUtility();
                var root = window.rootVisualElement;
                var popup = new TilePaletteActiveTargetsPopup();
                root.Add(popup);
                int intercepted = 0;
                ObliquePalette.GuardTargetMenu(root, element => { intercepted++; return true; });
                using var evt = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = button });
                evt.target = popup;
                popup.SendEvent(evt);
                Assert.AreEqual(1, intercepted);
            }
            finally
            {
                window.Close();
            }
        }

        [TestCase(0, 0, true)]
        [TestCase(0, 1, false)]
        [TestCase(1, 1, true)]
        [TestCase(2, 0, false)]
        public void PrefabTargetRespectsEditMode(int preference, int choice, bool prefab)
        {
            Assert.AreEqual(prefab, ObliquePalette.UsePrefabMode(preference, () => choice));
        }

        [Test]
        public void PalettePrefabStageRendersAtProjectedAnchor()
        {
            var path = BasicSampleTests.SampleRoot + "/Palettes/Basic.prefab";
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.True(ObliquePalette.TryRead(asset, out var palette, out var size, out var projection));
            var center = projection.ProjectAnchor(Vector2.zero, size, palette.tileAnchor);
            var stage = PrefabStageUtility.OpenPrefab(path);
            try
            {
                var root = stage.prefabContentsRoot;
                root.GetComponent<ObliqueGrid>().RefreshRendering();
                var map = root.GetComponentInChildren<Tilemap>();
                Assert.True(map.GetComponent<TilemapRenderer>().forceRenderingOff);
                var meshes = map.GetComponentsInChildren<MeshFilter>();
                foreach (var vertex in palette.GetSprite(Vector3Int.zero).vertices)
                {
                    var expected = center + vertex;
                    Assert.True(System.Array.Exists(meshes, mesh => System.Array.Exists(mesh.sharedMesh.vertices,
                        v => (Vector2)map.transform.InverseTransformPoint(mesh.transform.TransformPoint(v)) == expected)));
                }
                Assert.False(stage.scene.isDirty);
            }
            finally { StageUtility.GoToMainStage(); }
        }

        [Test]
        public void InternalPalettePreviewKeepsNativeRenderer()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    BasicSampleTests.SampleRoot + "/Palettes/Basic.prefab");
                var root = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(asset, scene);
                root.GetComponent<ObliqueGrid>().RefreshRendering();
                Assert.False(root.GetComponentInChildren<TilemapRenderer>().forceRenderingOff);
                Assert.IsEmpty(root.GetComponentsInChildren<MeshFilter>());
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void PalettePrefabResolvesGridWithoutSceneInstance()
        {
            var root = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                BasicSampleTests.SampleRoot + "/Palettes/Basic.prefab");
            Assert.True(ObliquePalette.TryRead(root, out var map, out var size, out var projection));
            Assert.AreEqual(new Vector3(1, .5f, 1), size);
            Assert.AreEqual(new Vector2(.625f, .25f), projection.ProjectAnchor(Vector2.zero, size, map.tileAnchor));
            Assert.AreEqual("Ground", map.GetSprite(Vector3Int.zero).name);
        }

        [Test]
        public void ProjectedPalettePicksBothSidesOfEdge()
        {
            ObliqueProjection.TryCreate(new Vector2(1, .5f), new Vector2(.25f, 0), out var projection);
            Assert.AreEqual(Vector3Int.left, ObliquePalette.PickCell(projection, new Vector2(7, -16), 64));
            Assert.AreEqual(Vector3Int.zero, ObliquePalette.PickCell(projection, new Vector2(9, -16), 64));
        }

        [Test]
        public void PaletteAnchorUsesActualSizeWithGap()
        {
            var size = new Vector3(1, .5f, 1);
            var gap = new Vector3(.25f, -.125f, 0);
            ObliqueProjection.TryCreate(size + gap, new Vector2(.25f, -.125f), out var projection);
            var anchor = projection.ProjectAnchor(new Vector2(-1, 2), size, new Vector2(.25f, .75f));
            Assert.Less(Vector2.Distance(new Vector2(-.25f, 1.225f), anchor), 1e-5f);
        }

        [Test]
        public void DefaultPaletteCommandGuardsSharedGridAndSupportsCancel()
        {
            var palette = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                BasicSampleTests.SampleRoot + "/Palettes/Basic.prefab");
            var existing = new GameObject("Shared", typeof(Grid), typeof(ObliqueGrid)).GetComponent<Grid>();
            existing.cellSize = Vector3.one;
            existing.cellGap = new Vector3(.1f, .2f, 0);
            existing.cellSwizzle = GridLayout.CellSwizzle.XZY;
            Tilemap added = null;
            try
            {
                Assert.True(ObliquePalette.GuardRequired(palette, existing));
                Assert.IsNull(ObliquePalette.CreateFromPalette(palette, existing, () => 1));
                Assert.AreEqual(0, existing.transform.childCount);
                var retained = ObliquePalette.CreateFromPalette(palette, existing, () => 0);
                Assert.AreSame(existing, retained.layoutGrid);
                Assert.AreEqual(Vector3.one, existing.cellSize);
                Assert.AreEqual(new Vector3(.1f, .2f, 0), existing.cellGap);
                Assert.AreEqual(GridLayout.CellSwizzle.XZY, existing.cellSwizzle);
                added = ObliquePalette.CreateFromPalette(palette, existing, () => 2);
                Assert.AreNotSame(existing, added.layoutGrid);
                Assert.AreEqual(new Vector2(.25f, 0), added.layoutGrid.GetComponent<ObliqueGrid>().Skew);
                Assert.AreEqual(new Vector3(1, .5f, 1), added.layoutGrid.cellSize);
            }
            finally
            {
                if (added && added.layoutGrid != existing)
                    Object.DestroyImmediate(added.layoutGrid.gameObject);
                Object.DestroyImmediate(existing.gameObject);
            }
        }

        [Test]
        public void CreatingLayerPreservesExistingGridAndCopiesAnchor()
        {
            var original = new GameObject("Existing", typeof(Grid)).GetComponent<Grid>();
            var palette = new GameObject("Palette", typeof(Grid), typeof(ObliqueGrid));
            var child = new GameObject("Source");
            child.transform.SetParent(palette.transform);
            var source = child.AddComponent<Tilemap>();
            source.tileAnchor = new Vector3(.25f, .75f, 0);
            palette.GetComponent<Grid>().cellSize = new Vector3(2, 1, 1);
            palette.GetComponent<ObliqueGrid>().TrySetSkew(Vector2.right);
            Tilemap copy = null;
            try
            {
                var before = original.cellSize;
                var retained = ObliquePalette.CreateLayer(palette, original);
                Assert.AreEqual(before, original.cellSize);
                Assert.IsNull(original.GetComponent<ObliqueGrid>());
                Assert.AreEqual(source.tileAnchor, retained.tileAnchor);
                copy = ObliquePalette.CreateLayer(palette, null);
                Assert.AreEqual(palette.GetComponent<Grid>().cellSize, copy.layoutGrid.cellSize);
                Assert.AreEqual(Vector2.right, copy.layoutGrid.GetComponent<ObliqueGrid>().Skew);
            }
            finally
            {
                Object.DestroyImmediate(original.gameObject);
                Object.DestroyImmediate(palette);
                if (copy)
                    Object.DestroyImmediate(copy.layoutGrid.gameObject);
            }
        }
    }
}
