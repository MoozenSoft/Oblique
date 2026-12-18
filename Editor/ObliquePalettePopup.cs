using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.UIElements;

namespace Moozensoft.Oblique.Editor
{
    // Unity 6.6 的新建窗口直接绘制 CellLayout 枚举。只替换该窗口的表单，保留原生调色板列表。
    internal sealed class ObliquePalettePopup : VisualElement
    {
        private static readonly System.Type PopupType = typeof(GridBrush).Assembly.GetType("UnityEditor.Tilemaps.GridPaletteAddPopup");
        private static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();
        // 与原生窗口使用同一名称校验。若 Unity 更改内部签名，保留原生表单。
        private static readonly System.Func<string, bool> ValidAssetPath = FindNameValidator();
        private const int Oblique = 4;
        private static readonly Vector3 RectangleSize = new(1, 1, 0);
        private static bool warned;
        private readonly TextField paletteName = new("Name") { value = "New Palette" };
        private readonly DropdownField layoutField = new("Grid", new List<string>
            { "Rectangle", "Hexagon", "Isometric", "Isometric Z as Y", "Oblique" }, 0) { name = "oblique-grid-layout" };
        private readonly DropdownField hex = new("Hexagon Type", new List<string> { "Point Top", "Flat Top" }, 0) { name = "hexagon-type" };
        private readonly EnumField sizing = new("Cell Size", default(GridPalette.CellSizing));
        private readonly Vector3Field size = new(" ") { value = RectangleSize };
        private readonly Vector2Field skew = new("Skew");
        private readonly EnumField sort = new("Sort Mode", TransparencySortMode.Default);
        private readonly Vector3Field axis = new("Sort Axis") { value = Vector3.forward };
        private readonly Button create = new() { text = "Create", name = "create-palette" };
        private readonly (Vector3 size, Vector3 gap, GridLayout.CellSwizzle swizzle, Vector2 skew) defaults;

        private (int layout, GridPalette.CellSizing sizing, Vector3 size, TransparencySortMode sort, Vector3 axis) nativeState;
        private (Vector3 size, TransparencySortMode sort, Vector3 axis) obliqueState;

        internal delegate GameObject PaletteCreator(string title, GridLayout.CellLayout layout, GridPalette.CellSizing sizing,
            Vector3 size, GridLayout.CellSwizzle swizzle, TransparencySortMode sort, Vector3 axis);

        internal PaletteCreator CreateAsset { get; set; } = GridPaletteUtility.CreateNewPaletteAtCurrentFolder;

        private static System.Func<string, bool> FindNameValidator()
        {
            var paths = typeof(EditorWindow).Assembly.GetType("UnityEditor.Utils.Paths");
            var method = paths?.GetMethod("IsValidAssetPath", new[] { typeof(string) });
            if (method == null || !method.IsStatic || method.ReturnType != typeof(bool))
                return null;
            return (System.Func<string, bool>)System.Delegate.CreateDelegate(typeof(System.Func<string, bool>), method, false);
        }

        internal static void Attach(EditorWindow window)
        {
            if (!window || window.GetType() != PopupType || !Application.unityVersion.StartsWith("6000.6.", System.StringComparison.Ordinal))
                return;
            var root = window.rootVisualElement;
            if (root.panel == null || root.childCount != 0)
                return;
            var native = root.panel.visualTree.Q<IMGUIContainer>();
            // 同一会话重开时容器名会带编号，只接管当前窗口的同级 IMGUI 容器。
            if (native == null || native.parent != root.parent || ValidAssetPath == null)
            {
                if (!warned)
                    Debug.LogWarning("无法扩展新建调色板窗口。请改用 Assets → Create → 2D → Tile Palette → Oblique。");
                warned = true;
                return;
            }

            var form = new ObliquePalettePopup(window, Selection.activeGameObject);
            root.Add(form);
            native.style.display = DisplayStyle.None;
        }

        internal static (Vector3 size, Vector3 gap, GridLayout.CellSwizzle swizzle, Vector2 skew) Defaults(GameObject selected)
        {
            var template = selected ? selected.GetComponentInParent<ObliqueGrid>() : null;
            if (template && template.IsOblique)
            {
                var grid = template.GetComponent<Grid>();
                if (ObliqueGrid.IsValid(grid.cellSize, grid.cellGap, template.Skew))
                    return (grid.cellSize, grid.cellGap, grid.cellSwizzle, template.Skew);
            }
            return (new Vector3(1, .5f, 1), Vector3.zero, GridLayout.CellSwizzle.XYZ, new Vector2(.25f, 0));
        }

        private ObliquePalettePopup(EditorWindow window, GameObject selected)
        {
            defaults = Defaults(selected);
            obliqueState = (defaults.size, TransparencySortMode.Default, Vector3.forward);
            skew.SetValueWithoutNotify(defaults.skew);
            style.flexGrow = 1;
            style.paddingLeft = style.paddingRight = 4;
            style.paddingTop = style.paddingBottom = 2;
            var header = new Label("Create New Palette");
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.height = 16;
            Add(header);
            // 原生弹窗固定为 312×185，缩放显示器上默认边距会挤掉底部按钮。
            foreach (var field in new VisualElement[] { paletteName, layoutField, hex, sizing, size, skew, sort, axis })
            {
                field.style.marginTop = 0;
                field.style.marginBottom = 1;
                Add(field);
            }
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.flexShrink = 0;
            buttons.style.marginTop = StyleKeyword.Auto;
            var cancel = new Button(window.Close) { text = "Cancel" };
            cancel.style.flexGrow = create.style.flexGrow = 1;
            buttons.Add(cancel);
            buttons.Add(create);
            Add(buttons);

            layoutField.RegisterValueChangedCallback(evt => ChangeLayout(layoutField.choices.IndexOf(evt.previousValue)));
            sizing.RegisterValueChangedCallback(_ => Refresh());
            sort.RegisterValueChangedCallback(_ => Refresh());
            size.RegisterValueChangedCallback(evt =>
            {
                if (layoutField.index != Oblique)
                    size.SetValueWithoutNotify(Vector3.Max(evt.newValue, Vector3.zero));
                Refresh();
            });
            skew.RegisterValueChangedCallback(_ => Refresh());
            paletteName.RegisterValueChangedCallback(_ => Refresh());
            create.clicked += () =>
            {
                if (!Valid())
                    return;
                // 先关闭下拉窗口，避免与原生目录选择器重叠。
                window.Close();
                var asset = Save();
                if (asset)
                    GridPaintingState.palette = asset;
            };
            RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape)
                    window.Close();
            });
            Refresh();
        }

        private void ChangeLayout(int previous)
        {
            if (layoutField.index == Oblique)
            {
                nativeState = (previous, (GridPalette.CellSizing)sizing.value, size.value, (TransparencySortMode)sort.value, axis.value);
                sizing.SetValueWithoutNotify(GridPalette.CellSizing.Manual);
                size.SetValueWithoutNotify(obliqueState.size);
                sort.SetValueWithoutNotify(obliqueState.sort);
                axis.SetValueWithoutNotify(obliqueState.axis);
            }
            else
            {
                if (previous == Oblique)
                {
                    obliqueState = (size.value, (TransparencySortMode)sort.value, axis.value);
                    previous = nativeState.layout;
                    sizing.SetValueWithoutNotify(nativeState.sizing);
                    size.SetValueWithoutNotify(nativeState.size);
                    sort.SetValueWithoutNotify(nativeState.sort);
                    axis.SetValueWithoutNotify(nativeState.axis);
                }
                if (previous != layoutField.index)
                    ApplyNativeDefaults((GridLayout.CellLayout)layoutField.index);
            }
            Refresh();
        }

        // Rectangle 首次打开和重新选择时使用相同尺寸，避免沿用六边形宽度。
        private void ApplyNativeDefaults(GridLayout.CellLayout layout)
        {
            sizing.SetValueWithoutNotify(GridPalette.CellSizing.Manual);
            size.SetValueWithoutNotify(layout switch
            {
                GridLayout.CellLayout.Rectangle => RectangleSize,
                GridLayout.CellLayout.Hexagon => new Vector3(.8659766f, 1, 0),
                _ => new Vector3(1, .5f, 1)
            });
            if (layout == GridLayout.CellLayout.IsometricZAsY)
            {
                sort.SetValueWithoutNotify(TransparencySortMode.CustomAxis);
                axis.SetValueWithoutNotify(new Vector3(0, 1, -.26f));
            }
        }

        private bool Valid()
        {
            if (layoutField.index != Oblique)
                return ValidAssetPath(paletteName.value);
            var title = paletteName.value.Trim();
            return ValidAssetPath(title) && !title.EndsWith(".") && title.IndexOfAny(InvalidNameChars) < 0 &&
                !title.Contains('\\') && ObliqueGrid.IsValid(size.value, defaults.gap, skew.value);
        }

        private void Refresh()
        {
            bool projected = layoutField.index == Oblique;
            hex.style.display = layoutField.index == (int)GridLayout.CellLayout.Hexagon ? DisplayStyle.Flex : DisplayStyle.None;
            skew.style.display = projected ? DisplayStyle.Flex : DisplayStyle.None;
            sizing.SetEnabled(!projected);
            size.SetEnabled(projected || sizing.value.Equals(GridPalette.CellSizing.Manual));
            axis.SetEnabled(sort.value.Equals(TransparencySortMode.CustomAxis));
            create.SetEnabled(Valid());
            create.tooltip = create.enabledSelf ? "" : projected ? "请检查名称、格尺寸和剪切量，投影不能退化或翻转。" : "请检查调色板名称。";
        }

        internal GameObject Save()
        {
            if (!Valid())
                return null;
            bool projected = layoutField.index == Oblique;
            var native = projected ? GridLayout.CellLayout.Rectangle : (GridLayout.CellLayout)layoutField.index;
            var swizzle = projected ? defaults.swizzle : native == GridLayout.CellLayout.Hexagon && hex.index == 1
                ? GridLayout.CellSwizzle.YXZ : GridLayout.CellSwizzle.XYZ;
            var mode = projected ? GridPalette.CellSizing.Manual : (GridPalette.CellSizing)sizing.value;
            var title = projected ? paletteName.value.Trim() : paletteName.value;
            var asset = CreateAsset(title, native, mode, size.value, swizzle, (TransparencySortMode)sort.value, axis.value);
            if (asset && projected)
                ObliquePalette.Configure(asset, defaults.gap, skew.value);
            return asset;
        }
    }
}
