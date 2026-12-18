using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.UIElements;
using Moozensoft.Oblique.Editor;

namespace Moozensoft.Oblique.Tests.EditMode
{
    public class PaletteCreationTests
    {
        [Test]
        public void CreateNewTilePaletteListsObliqueAfterNativeLayouts()
        {
            var type = typeof(GridBrush).Assembly.GetType("UnityEditor.Tilemaps.GridPaletteAddPopup");
            Assert.NotNull(type);
            var popup = (EditorWindow)ScriptableObject.CreateInstance(type);
            try
            {
                popup.ShowAsDropDown(new Rect(200, 200, 200, 22), new Vector2(312, 185));
                var grid = popup.rootVisualElement.Q<DropdownField>("oblique-grid-layout");
                Assert.NotNull(grid);
                ObliquePalettePopup.Attach(popup);
                Assert.AreEqual(1, popup.rootVisualElement.Query<ObliquePalettePopup>().ToList().Count);
                CollectionAssert.AreEqual(new[] { "Rectangle", "Hexagon", "Isometric", "Isometric Z as Y", "Oblique" }, grid.choices);
                grid.index = 4;
                Assert.AreEqual(DisplayStyle.Flex, popup.rootVisualElement.Q<Vector2Field>().style.display.value);
                var repaint = typeof(EditorWindow).GetMethod("RepaintImmediately",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.NotNull(repaint);
                repaint.Invoke(popup, null);
                Assert.AreEqual(DisplayStyle.None, popup.rootVisualElement.panel.visualTree.Q<IMGUIContainer>().resolvedStyle.display);
                Assert.Greater(grid.worldBound.height, 0);
                var button = popup.rootVisualElement.Q<Button>("create-palette");
                Assert.LessOrEqual(button.worldBound.yMax, popup.rootVisualElement.worldBound.yMax + 1);
                Assert.GreaterOrEqual(button.worldBound.height, 16);
            }
            finally { if (popup) popup.Close(); }
        }

        [TestCase(0, GridLayout.CellLayout.Rectangle, false)]
        [TestCase(1, GridLayout.CellLayout.Hexagon, false)]
        [TestCase(1, GridLayout.CellLayout.Hexagon, true)]
        [TestCase(2, GridLayout.CellLayout.Isometric, false)]
        [TestCase(3, GridLayout.CellLayout.IsometricZAsY, false)]
        [TestCase(4, GridLayout.CellLayout.Rectangle, false)]
        public void CreatingPalettePreservesTheSelectedLayout(int index, GridLayout.CellLayout expected, bool flatTop)
        {
            var type = typeof(GridBrush).Assembly.GetType("UnityEditor.Tilemaps.GridPaletteAddPopup");
            var window = (EditorWindow)ScriptableObject.CreateInstance(type);
            var selected = Selection.objects;
            var previousPalette = GridPaintingState.palette;
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/ObliqueNewPalette.prefab");
            try
            {
                Selection.activeGameObject = null;
                window.ShowAsDropDown(new Rect(200, 200, 200, 22), new Vector2(312, 185));
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                Assert.NotNull(form);
                form.Q<TextField>().value = System.IO.Path.GetFileNameWithoutExtension(path);
                form.Q<DropdownField>("oblique-grid-layout").index = index;
                if (flatTop)
                    form.Q<DropdownField>("hexagon-type").index = 1;
                if (index == 4)
                {
                    Assert.AreEqual(new Vector2(.25f, 0), form.Q<Vector2Field>().value);
                    form.Q<Vector2Field>().value = new Vector2(-.25f, .1f);
                }
                Assert.AreEqual(nameof(GridPaletteUtility.CreateNewPaletteAtCurrentFolder), form.CreateAsset.Method.Name);
                form.CreateAsset = (title, layout, sizing, size, swizzle, sort, axis) =>
                {
                    Assert.False(window, "应先关闭窗口，再打开保存目录选择器");
                    return GridPaletteUtility.CreateNewPalette("Assets", title, layout, sizing, size, swizzle, sort, axis);
                };
                Click(form.Q<Button>("create-palette"));
                Assert.AreEqual(path, AssetDatabase.GetAssetPath(GridPaintingState.palette));
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var grid = prefab.GetComponent<Grid>();
                Assert.AreEqual(expected, grid.cellLayout);
                Assert.AreEqual(flatTop ? GridLayout.CellSwizzle.YXZ : GridLayout.CellSwizzle.XYZ, grid.cellSwizzle);
                Assert.AreEqual(index == 4, prefab.TryGetComponent<ObliqueGrid>(out var projection));
                var settings = AssetDatabase.LoadAllAssetsAtPath(path).OfType<GridPalette>().Single();
                Assert.AreEqual(index == 0 ? default(GridPalette.CellSizing) : GridPalette.CellSizing.Manual, settings.cellSizing);
                if (index == 3)
                {
                    Assert.AreEqual(TransparencySortMode.CustomAxis, settings.transparencySortMode);
                    Assert.AreEqual(new Vector3(0, 1, -.26f), settings.transparencySortAxis);
                }
                if (index != 4)
                    return;
                Assert.AreEqual(new Vector2(-.25f, .1f), projection.Skew);
                Assert.AreEqual(new Vector3(1, .5f, 1), grid.cellSize);
                Assert.True(ObliquePalette.TryRead(prefab, out _, out _, out var basis));
                Assert.AreEqual(Vector2Int.up, basis.Pick(basis.Project(new Vector2(.5f, 1.5f))));
            }
            finally
            {
                if (window) window.Close();
                if (previousPalette)
                    GridPaintingState.palette = previousPalette;
                Selection.objects = selected;
                AssetDatabase.DeleteAsset(path);
            }
        }

        [Test]
        public void ObliqueUsesTemplateAndRejectsInvalidSettings()
        {
            var type = typeof(GridBrush).Assembly.GetType("UnityEditor.Tilemaps.GridPaletteAddPopup");
            var window = (EditorWindow)ScriptableObject.CreateInstance(type);
            var selected = Selection.objects;
            var root = new GameObject("Grid", typeof(Grid), typeof(ObliqueGrid));
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/ObliqueTemplatePalette.prefab");
            try
            {
                var grid = root.GetComponent<Grid>();
                grid.cellSize = new Vector3(2, 1, 1);
                grid.cellGap = new Vector3(.5f, 0, 0);
                grid.cellSwizzle = GridLayout.CellSwizzle.XZY;
                Assert.True(root.GetComponent<ObliqueGrid>().TrySetSkew(new Vector2(-.5f, .25f)));
                Selection.activeGameObject = root;
                window.ShowAsDropDown(new Rect(200, 200, 200, 22), new Vector2(312, 185));
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                Assert.NotNull(form);
                var field = form.Q<DropdownField>("oblique-grid-layout");
                field.index = 4;
                Assert.AreEqual(grid.cellSize, form.Q<Vector3Field>().value);
                Assert.AreEqual(new Vector2(-.5f, .25f), form.Q<Vector2Field>().value);
                Assert.False(form.Q<EnumField>().enabledSelf);
                form.Q<Vector2Field>().value = new Vector2(5, 2);
                Assert.False(form.Q<Button>("create-palette").enabledSelf);
                form.CreateAsset = (title, layout, sizing, size, swizzle, sort, axis) =>
                    GridPaletteUtility.CreateNewPalette("Assets", title, layout, sizing, size, swizzle, sort, axis);
                Assert.IsNull(form.Save());
                form.Q<Vector2Field>().value = new Vector2(-.5f, .25f);
                form.Q<TextField>().value = "bad/name";
                Assert.False(form.Q<Button>("create-palette").enabledSelf);
                form.Q<TextField>().value = System.IO.Path.GetFileNameWithoutExtension(path);
                var saved = form.Save();
                var copied = saved.GetComponent<Grid>();
                Assert.AreEqual(grid.cellGap, copied.cellGap);
                Assert.AreEqual(grid.cellSwizzle, copied.cellSwizzle);
                Assert.AreEqual(grid.cellSize, copied.cellSize);
                field.index = 0;
                Assert.True(form.Q<EnumField>().enabledSelf);
                Assert.True(form.Q<Button>("create-palette").enabledSelf);
            }
            finally
            {
                if (window) window.Close();
                Selection.objects = selected;
                Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset(path);
            }
        }

        private static EditorWindow OpenPopup()
        {
            var type = typeof(GridBrush).Assembly.GetType("UnityEditor.Tilemaps.GridPaletteAddPopup");
            var window = (EditorWindow)ScriptableObject.CreateInstance(type);
            window.ShowAsDropDown(new Rect(200, 200, 200, 22), new Vector2(312, 185));
            return window;
        }

        [TestCase(GridLayout.CellLayout.Hexagon)]
        [TestCase(GridLayout.CellLayout.Isometric)]
        [TestCase(GridLayout.CellLayout.IsometricZAsY)]
        public void RectangleUsesSquareCellsWhenReselected(GridLayout.CellLayout previous)
        {
            var window = OpenPopup();
            try
            {
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                var grid = form.Q<DropdownField>("oblique-grid-layout");
                var size = form.Q<Vector3Field>();
                Assert.AreEqual(new Vector3(1, 1, 0), size.value);
                Assert.AreEqual(default(GridPalette.CellSizing), form.Q<EnumField>().value);
                grid.index = (int)previous;
                Assert.AreEqual(previous == GridLayout.CellLayout.Hexagon
                    ? new Vector3(.8659766f, 1, 0) : new Vector3(1, .5f, 1), size.value);
                grid.index = (int)GridLayout.CellLayout.Rectangle;
                Assert.AreEqual(new Vector3(1, 1, 0), size.value);
                Assert.AreEqual(GridPalette.CellSizing.Manual, form.Q<EnumField>().value);
                size.value = new Vector3(2, 3, 0);
                grid.index = 4;
                grid.index = (int)GridLayout.CellLayout.Rectangle;
                Assert.AreEqual(new Vector3(2, 3, 0), size.value);
            }
            finally { if (window) window.Close(); }
        }

        [Test]
        public void NativeLayoutsRetainSortingExceptWhenEnteringIsometricZAsY()
        {
            var window = OpenPopup();
            try
            {
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                var grid = form.Q<DropdownField>("oblique-grid-layout");
                var sort = form.Query<EnumField>().ToList().Last();
                var axis = form.Query<Vector3Field>().ToList().Last();
                var custom = new Vector3(1, .25f, 0);
                sort.value = TransparencySortMode.CustomAxis;
                axis.value = custom;
                grid.index = (int)GridLayout.CellLayout.Hexagon;
                Assert.AreEqual(TransparencySortMode.CustomAxis, sort.value);
                Assert.AreEqual(custom, axis.value);
                grid.index = (int)GridLayout.CellLayout.IsometricZAsY;
                Assert.AreEqual(new Vector3(0, 1, -.26f), axis.value);
                grid.index = (int)GridLayout.CellLayout.Isometric;
                Assert.AreEqual(TransparencySortMode.CustomAxis, sort.value);
                Assert.AreEqual(new Vector3(0, 1, -.26f), axis.value);
            }
            finally { if (window) window.Close(); }
        }

        [Test]
        public void NativeSizeClampsEachNegativeComponent()
        {
            var window = OpenPopup();
            try
            {
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                form.Q<EnumField>().value = GridPalette.CellSizing.Manual;
                var size = form.Q<Vector3Field>();
                size.value = new Vector3(-3, 2, -1);
                Assert.AreEqual(new Vector3(0, 2, 0), size.value);
                Assert.True(form.Q<Button>("create-palette").enabledSelf);
                form.Q<DropdownField>("oblique-grid-layout").index = 4;
                size.value = new Vector3(-1, 1, 1);
                Assert.False(form.Q<Button>("create-palette").enabledSelf);
            }
            finally { if (window) window.Close(); }
        }

        [Test]
        public void ObliqueAndNativeFieldsStayIndependent()
        {
            var window = OpenPopup();
            try
            {
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                var grid = form.Q<DropdownField>("oblique-grid-layout");
                var size = form.Q<Vector3Field>();
                var axis = form.Query<Vector3Field>().ToList().Last();
                var sort = form.Query<EnumField>().ToList().Last();
                var sizing = form.Q<EnumField>();
                grid.index = (int)GridLayout.CellLayout.Hexagon;
                form.Q<DropdownField>("hexagon-type").index = 1;
                size.value = new Vector3(3, 4, 5);
                sizing.value = GridPalette.CellSizing.Automatic;
                sort.value = TransparencySortMode.CustomAxis;
                axis.value = Vector3.right;
                grid.index = 4;
                size.value = new Vector3(2, 1, 1);
                form.Q<Vector2Field>().value = new Vector2(.125f, 0);
                grid.index = (int)GridLayout.CellLayout.Hexagon;
                Assert.AreEqual(new Vector3(3, 4, 5), size.value);
                Assert.AreEqual(GridPalette.CellSizing.Automatic, sizing.value);
                Assert.AreEqual(1, form.Q<DropdownField>("hexagon-type").index);
                Assert.AreEqual(TransparencySortMode.CustomAxis, sort.value);
                Assert.AreEqual(Vector3.right, axis.value);
                grid.index = 4;
                Assert.AreEqual(new Vector3(2, 1, 1), size.value);
                Assert.AreEqual(new Vector2(.125f, 0), form.Q<Vector2Field>().value);
                grid.index = (int)GridLayout.CellLayout.Rectangle;
                Assert.AreEqual(new Vector3(1, 1, 0), size.value);
                Assert.AreEqual(Vector3.right, axis.value);
            }
            finally { if (window) window.Close(); }
        }

        [Test]
        public void NativeNameValidationMatchesUnity()
        {
            var window = OpenPopup();
            try
            {
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                var validate = typeof(EditorWindow).Assembly.GetType("UnityEditor.Utils.Paths")
                    .GetMethod("IsValidAssetPath", new[] { typeof(string) });
                foreach (var title in new[] { ".hidden", "New Palette", "bad?name", "  ", "folder/name" })
                {
                    form.Q<TextField>().value = title;
                    Assert.AreEqual(validate.Invoke(null, new object[] { title }), form.Q<Button>("create-palette").enabledSelf, title);
                }
            }
            finally { if (window) window.Close(); }
        }

        private static void Click(Button button)
        {
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = button;
            button.SendEvent(evt);
        }

        [TestCase(0)]
        [TestCase(4)]
        public void CancellingFolderPickerLeavesPaletteUnchanged(int layoutIndex)
        {
            var previous = GridPaintingState.palette;
            var window = OpenPopup();
            try
            {
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                form.Q<DropdownField>("oblique-grid-layout").index = layoutIndex;
                var requested = false;
                form.CreateAsset = (title, layout, sizing, size, swizzle, sort, axis) =>
                {
                    requested = true;
                    return null;
                };
                Click(form.Q<Button>("create-palette"));
                Assert.True(requested);
                Assert.False(window);
                Assert.AreSame(previous, GridPaintingState.palette);
            }
            finally { if (window) window.Close(); }
        }

        [Test]
        public void CancelClosesPopupWithoutChangingPalette()
        {
            var previous = GridPaintingState.palette;
            var window = OpenPopup();
            try
            {
                var form = window.rootVisualElement.Q<ObliquePalettePopup>();
                form.Q<DropdownField>("oblique-grid-layout").index = 4;
                Click(form.Q<Button>());
                Assert.False(window);
                Assert.AreSame(previous, GridPaintingState.palette);
            }
            finally { if (window) window.Close(); }
        }
    }
}
