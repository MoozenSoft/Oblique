using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class BasicSampleTests
    {
        internal static string SampleRoot
        {
            get
            {
                const string source = "Packages/com.moozensoft.oblique/Samples/Basic";
                if (AssetDatabase.IsValidFolder(source))
                    return source;
                var sample = UnityEditor.PackageManager.UI.Sample.FindByPackage("com.moozensoft.oblique", null)
                    .Single(item => item.displayName == "Basic");
                Assert.True(sample.isImported, "请先在 Package Manager 导入 Basic 样例");
                return FileUtil.GetProjectRelativePath(sample.importPath.Replace('\\', '/'));
            }
        }

        [Test]
        public void SavedSceneKeepsTilesAndProjectionWithoutPreviewMeshes()
        {
            var palette = AssetDatabase.LoadAssetAtPath<GameObject>(SampleRoot + "/Palettes/Basic.prefab");
            var tile = palette.GetComponentInChildren<Tilemap>().GetTile(Vector3Int.zero);
            var path = AssetDatabase.GenerateUniqueAssetPath("Assets/ObliqueRoundTrip.unity");
            Assert.True(AssetDatabase.CopyAsset(SampleRoot + "/Basic.unity", path));
            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                var grid = scene.GetRootGameObjects().Single(o => o.GetComponent<ObliqueGrid>()).GetComponent<ObliqueGrid>();
                var skew = new Vector2(.25f, -.125f);
                Assert.True(grid.TrySetSkew(skew));
                var cell = new Vector3Int(-2, 3, 0);
                var map = grid.transform.Find("Ground").GetComponent<Tilemap>();
                map.SetTile(cell, tile);
                grid.RefreshRendering();
                var anchor = grid.AnchorToWorld(map, cell);
                Assert.True(EditorSceneManager.SaveScene(scene, path));
                Assert.True(EditorSceneManager.CloseScene(scene, true));
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                grid = scene.GetRootGameObjects().Single(o => o.GetComponent<ObliqueGrid>()).GetComponent<ObliqueGrid>();
                map = grid.transform.Find("Ground").GetComponent<Tilemap>();
                Assert.AreEqual(skew, grid.Skew);
                Assert.AreSame(tile, map.GetTile(cell));
                Assert.AreEqual(anchor, grid.AnchorToWorld(map, cell));
                Assert.AreEqual(cell, grid.WorldToCell(anchor));
                grid.enabled = false;
                Assert.IsEmpty(map.GetComponentsInChildren<MeshFilter>(true));
                Assert.False(map.GetComponent<TilemapRenderer>().forceRenderingOff);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.DeleteAsset(path);
            }
        }

        [Test]
        public void BasicSampleHasNineCellsAndLocalAssets()
        {
            var root = SampleRoot;
            var path = root + "/Basic.unity";
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(path));
            Assert.False(AssetDatabase.GetDependencies(path).Any(p => p.StartsWith("Assets/") && !p.StartsWith(root + "/")));
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var layout = scene.GetRootGameObjects().Single(o => o.GetComponent<ObliqueGrid>()).GetComponent<ObliqueGrid>();
                var map = layout.transform.Find("Ground").GetComponent<Tilemap>();
                var markers = layout.transform.Find("Marker").GetComponent<Tilemap>();
                Assert.True(markers.HasTile(Vector3Int.right));
                Assert.False(markers.HasTile(Vector3Int.zero), "样例中心应留空以供画笔验证");
                Assert.False(markers.HasTile(Vector3Int.left));
                Assert.AreEqual(new Vector3(.5f, .5f, 0), map.tileAnchor);
                for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    var cell = new Vector3Int(i, j, 0);
                    var sprite = map.GetSprite(cell);
                    Assert.AreEqual(new Vector2(80, 32), sprite.rect.size);
                    Assert.AreEqual(64, sprite.pixelsPerUnit);
                    Assert.AreEqual(Matrix4x4.identity, map.GetTransformMatrix(cell));
                    Assert.AreEqual(cell, layout.WorldToCell(layout.AnchorToWorld(map, cell)));
                }
            }
            finally
            {
                if (opened)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
