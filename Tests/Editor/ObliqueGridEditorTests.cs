using Moozensoft.Oblique.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class ObliqueGridEditorTests
    {
        private Grid grid;

        [SetUp]
        public void SetUp()
        {
            grid = new GameObject("Layout", typeof(Grid)).GetComponent<Grid>();
            grid.cellSize = new Vector3(1, .5f, 1);
            Undo.IncrementCurrentGroup();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(grid.gameObject);
        }

        [Test]
        public void MissingProjectionAfterReloadRebuildsFromSerializedSettings()
        {
            var layout = grid.gameObject.AddComponent<ObliqueGrid>();
            Assert.True(layout.TrySetSkew(new Vector2(.25f, 0)));
            var origin = Vector3Int.zero;
            var center = layout.GetCellCenterLocal(origin);
            // 模拟 Unity 热重载只恢复普通字段，丢失只读值类型缓存。
            typeof(ObliqueGrid).GetField("projection", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).SetValue(layout, default(ObliqueProjection));
            Assert.AreEqual(center, layout.GetCellCenterLocal(origin));
            Assert.AreEqual(origin, layout.LocalToCell(center));
        }

        [Test]
        public void UnityResolvesGridInspector()
        {
            var editor = UnityEditor.Editor.CreateEditor(grid);
            try
            {
                Assert.IsInstanceOf<ObliqueGridEditor>(editor);
                // 枚举完整列表以触发批处理环境的初始化，不要求用户打开显示开关。
                Assert.True(System.Array.Exists(GizmoUtility.GetGizmoInfo(),
                    info => info.name == nameof(Grid) && info.hasGizmo), "Gizmos 列表缺少 Grid");
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void LayoutSwitchRestoresSkewAndSupportsUndo()
        {
            ObliqueGridEditor.SetLayout(grid, GridLayout.CellLayout.Rectangle, true);
            var layout = grid.GetComponent<ObliqueGrid>();
            Assert.True(layout.IsOblique);
            Assert.True(layout.TrySetSkew(new Vector2(.2f, .1f)));
            Undo.IncrementCurrentGroup();
            ObliqueGridEditor.SetLayout(grid, GridLayout.CellLayout.Rectangle, false);
            Assert.False(layout.IsOblique);
            Assert.AreEqual(grid.CellToLocal(Vector3Int.up), layout.CellToLocal(Vector3Int.up));
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Assert.True(layout.IsOblique);
            Undo.PerformRedo();
            Assert.False(layout.IsOblique);
            ObliqueGridEditor.SetLayout(grid, GridLayout.CellLayout.Rectangle, true);
            Assert.AreEqual(new Vector2(.2f, .1f), layout.Skew);
            Assert.AreEqual(1, grid.GetComponents<ObliqueGrid>().Length);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ImmediateRoundTripPreservesObjectMove(bool active)
        {
            ObliqueGridEditor.SetLayout(grid, GridLayout.CellLayout.Rectangle, true);
            var layout = grid.GetComponent<ObliqueGrid>();
            layout.TrySetSkew(new Vector2(.25f, 0));
            var go = new GameObject("Placement");
            go.transform.SetParent(grid.transform, false);
            var placed = go.AddComponent<ObliquePlacement>();
            placed.Place(Vector3Int.zero, Vector3.zero, Vector3.zero);
            go.SetActive(active);
            ObliqueGridEditor.SetLayout(grid, GridLayout.CellLayout.Rectangle, false);
            go.transform.localPosition = grid.CellToLocal(Vector3Int.up);
            ObliqueGridEditor.SetLayout(grid, GridLayout.CellLayout.Rectangle, true);
            go.SetActive(true);
            Assert.AreEqual(Vector3Int.up, placed.Cell);
            Assert.AreEqual(new Vector3(.25f, .5f, 0), go.transform.localPosition);
        }

        [Test]
        public void FootprintUsesSignedProjectionAndExcludesCellGap()
        {
            var footprint = ObliqueGridEditor.ProjectedSize(new Vector3(1, .5f, 1),
                new Vector3(.25f, 0, 0), new Vector2(-.25f, .125f));
            Assert.AreEqual(new Vector2(1.25f, .6f), footprint);
        }

        [Test]
        public void InvalidLayoutLeavesGridUnchanged()
        {
            ObliqueGridEditor.SetLayout(grid, GridLayout.CellLayout.Rectangle, true);
            var layout = grid.GetComponent<ObliqueGrid>();
            var original = layout.Skew;
            Assert.False(ObliqueGridEditor.Apply(grid, grid.cellSize, -grid.cellSize, Vector2.zero));
            Assert.False(ObliqueGridEditor.Apply(grid, grid.cellSize, Vector3.zero, new Vector2(1, .5f)));
            Assert.AreEqual(Vector3.zero, grid.cellGap);
            Assert.AreEqual(original, layout.Skew);
        }
    }
}
