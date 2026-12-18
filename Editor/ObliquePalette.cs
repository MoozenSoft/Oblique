using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UIElements;

namespace Moozensoft.Oblique.Editor
{
    [InitializeOnLoad]
    internal static class ObliquePalette
    {
        private static double nextCheck;

        static ObliquePalette()
        {
            GridPaintingState.paletteChanged += _ =>
            {
                foreach (SceneView scene in SceneView.sceneViews)
                    UpdateClipboards(SceneRoot(scene), false);
                foreach (var window in Resources.FindObjectsOfTypeAll<GridPaintPaletteWindow>())
                    UpdateClipboards(window.rootVisualElement, false);
                nextCheck = 0;
                EditorApplication.delayCall += Attach;
            };
            EditorWindow.windowFocusChanged += AttachCreationPopup;
            EditorApplication.update += Attach;
        }

        // Unity 6.6 的 Isometric 优先级为 7，下一项 New Tile Set 为 8。
        [MenuItem("Assets/Create/2D/Tile Palette/Oblique", false, 7)]
        private static void Create()
        {
            string path = EditorUtility.SaveFilePanelInProject("创建斜投影调色板", "Oblique", "prefab", "选择新调色板的位置");
            if (string.IsNullOrEmpty(path))
                return;
            var settings = ObliquePalettePopup.Defaults(Selection.activeGameObject);
            var palette = GridPaletteUtility.CreateNewPalette(Path.GetDirectoryName(path).Replace('\\', '/'),
                Path.GetFileNameWithoutExtension(path), GridLayout.CellLayout.Rectangle, GridPalette.CellSizing.Manual,
                settings.size, settings.swizzle);
            Configure(palette, settings.gap, settings.skew);
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");
            SelectPalette(palette);
        }

        internal static void Configure(GameObject palette, Vector3 gap, Vector2 skew)
        {
            using var scope = new PrefabUtility.EditPrefabContentsScope(AssetDatabase.GetAssetPath(palette));
            var root = scope.prefabContentsRoot;
            root.GetComponent<Grid>().cellGap = gap;
            root.AddComponent<ObliqueGrid>().TrySetSkew(skew);
        }

        private static void SelectPalette(GameObject palette)
        {
            string path = AssetDatabase.GetAssetPath(palette);
            EditorApplication.delayCall += () =>
            {
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (GridPaintingState.palettes.Contains(saved))
                    GridPaintingState.palette = saved;
                EditorGUIUtility.PingObject(saved);
            };
        }

        [MenuItem("GameObject/2D Object/Tilemap/Oblique", false, 12)]
        private static void FromPalette()
        {
            var palette = GridPaintingState.palette;
            if (!palette || !palette.TryGetComponent<ObliqueGrid>(out var projection) || !projection.enabled)
            {
                EditorUtility.DisplayDialog("Oblique", "请先在 Tile Palette 选择斜投影调色板。", "确定");
                return;
            }

            CreateAndSelect(palette, SelectedGrid());
        }

        private static Grid SelectedGrid()
        {
            var selected = Selection.activeGameObject;
            return selected && !EditorUtility.IsPersistent(selected) ? selected.GetComponentInParent<Grid>() : null;
        }

        internal static bool GuardRequired(GameObject palette, Grid grid) =>
            palette && (palette.GetComponent<ObliqueGrid>() is { enabled: true } ||
                        grid && grid.GetComponent<ObliqueGrid>() is { enabled: true });

        private static void CreateAndSelect(GameObject palette, Grid grid)
        {
            if (!palette)
                return;
            var map = CreateFromPalette(palette, grid, () => EditorUtility.DisplayDialogComplex(
                "网格参数不同", "现有网格及其子图层的配置会保留。", "沿用现有网格", "取消", "新建网格"));
            if (!map)
                return;
            Selection.activeGameObject = map.gameObject;
            GridPaintingState.scenePaintTarget = map.gameObject;
        }

        internal static Tilemap CreateFromPalette(GameObject palette, Grid grid, System.Func<int> choose)
        {
            var source = palette.GetComponent<Grid>();
            if (!source || !palette.GetComponentInChildren<Tilemap>())
                return null;
            var projection = palette.GetComponent<ObliqueGrid>();
            bool projected = projection && projection.enabled;
            var layout = grid ? grid.GetComponent<ObliqueGrid>() : null;
            if (grid && (projected != (layout && layout.enabled) || grid.cellLayout != source.cellLayout ||
                !grid.cellSize.Equals(source.cellSize) || !grid.cellGap.Equals(source.cellGap) ||
                grid.cellSwizzle != source.cellSwizzle || (projected && !layout.Skew.Equals(projection.Skew))))
            {
                switch (choose())
                {
                    case 0: break;
                    case 2: grid = null; break;
                    default: return null;
                }
            }
            return CreateLayer(palette, grid);
        }

        internal static Tilemap CreateLayer(GameObject palette, Grid grid)
        {
            var source = palette.GetComponent<Grid>();
            var layer = palette.GetComponentInChildren<Tilemap>();
            if (!grid)
            {
                grid = new GameObject("Grid", typeof(Grid)).GetComponent<Grid>();
                grid.cellSize = source.cellSize;
                grid.cellGap = source.cellGap;
                grid.cellSwizzle = source.cellSwizzle;
                grid.cellLayout = source.cellLayout;
                if (palette.TryGetComponent<ObliqueGrid>(out var projection) && projection.enabled)
                    grid.gameObject.AddComponent<ObliqueGrid>().TrySetSkew(projection.Skew);
                Undo.RegisterCreatedObjectUndo(grid.gameObject, "创建斜投影网格");
            }

            var go = new GameObject("Tilemap");
            go.transform.SetParent(grid.transform, false);
            var map = go.AddComponent<Tilemap>();
            map.tileAnchor = layer.tileAnchor;
            map.orientation = layer.orientation;
            if (layer.orientation == Tilemap.Orientation.Custom)
                map.orientationMatrix = layer.orientationMatrix;
            map.color = layer.color;
            map.animationFrameRate = layer.animationFrameRate;
            var renderer = go.AddComponent<TilemapRenderer>();
            if (layer.TryGetComponent<TilemapRenderer>(out var original))
            {
                renderer.mode = original.mode;
                renderer.sortOrder = original.sortOrder;
                renderer.maskInteraction = original.maskInteraction;
                renderer.sortingLayerID = original.sortingLayerID;
                renderer.sortingOrder = original.sortingOrder;
                renderer.sharedMaterial = original.sharedMaterial;
            }
            Undo.RegisterCreatedObjectUndo(go, "添加 Tilemap");
            return map;
        }

        internal static Vector3Int PickCell(ObliqueProjection projection, Vector2 delta, float scale) =>
            (Vector3Int)projection.Pick(new Vector2(delta.x, -delta.y) / scale);

        // Prefab 资产尚未挂到场景网格，Tilemap.layoutGrid 在这里可能为空。
        internal static bool TryRead(GameObject root, out Tilemap map, out Vector3 size, out ObliqueProjection projection)
        {
            map = null;
            size = default;
            projection = default;
            if (!root || !root.TryGetComponent<ObliqueGrid>(out var layout) || !layout.enabled ||
                !root.TryGetComponent<Grid>(out var grid))
                return false;
            map = root.GetComponentInChildren<Tilemap>();
            size = grid.cellSize;
            return map && ObliqueProjection.TryCreate(size + grid.cellGap, layout.Skew, out projection);
        }

        // 原生 From Tile Palette 会把 Rectangle 的尺寸写到已选中的共享 Grid。
        // 在目标菜单展开前分流，避免依赖 Unity 内部方法或先写后撤销。
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, object> Guarded = new();

        internal static void GuardTargetMenu(VisualElement root, System.Func<VisualElement, bool> show = null)
        {
            if (Guarded.TryGetValue(root, out _))
                return;
            Guarded.Add(root, new object());
            show ??= ShowTargetMenu;
            root.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (show(evt.target as VisualElement))
                    evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationSubmitEvent>(evt =>
            {
                if (show(evt.target as VisualElement))
                    evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
        }

        internal static bool UsePrefabMode(int preference, System.Func<int> choose) =>
            preference == 1 || (preference != 2 && choose() == 0);

        private static void SelectTarget(GameObject target)
        {
            if (!target)
                return;
            if (PrefabUtility.IsPartOfRegularPrefab(target) &&
                UsePrefabMode(EditorPrefs.GetInt("TilePalette.TargetEditMode", 0),
                    () => EditorUtility.DisplayDialog("编辑 Tilemap", "选择此预制体的编辑位置。", "Prefab 模式", "场景实例") ? 0 : 1))
            {
                var source = PrefabUtility.GetCorrespondingObjectFromSource(target);
                if (!source)
                    return;
                // 同名图层按兄弟索引定位，找不到时不得改写场景中的实例。
                var indices = new System.Collections.Generic.Stack<int>();
                for (var node = source.transform; node.parent; node = node.parent)
                    indices.Push(node.GetSiblingIndex());
                var stage = PrefabStageUtility.OpenPrefab(AssetDatabase.GetAssetPath(source));
                if (stage == null)
                    return;
                var current = stage.prefabContentsRoot.transform;
                foreach (int index in indices)
                {
                    if (index >= current.childCount)
                        return;
                    current = current.GetChild(index);
                }
                target = current.gameObject;
            }
            GridPaintingState.scenePaintTarget = target;
        }

        private static bool ShowTargetMenu(VisualElement element)
        {
            var popup = element as TilePaletteActiveTargetsPopup ??
                element?.GetFirstAncestorOfType<TilePaletteActiveTargetsPopup>();
            if (popup == null)
                return false;
            var palette = GridPaintingState.palette;
            var grid = SelectedGrid();
            if (!GuardRequired(palette, grid))
                return false;

            var menu = new GenericMenu { allowDuplicateNames = true };
            if (GridPaintingState.validTargets != null)
                foreach (var target in GridPaintingState.validTargets)
                    if (target)
                        menu.AddItem(new GUIContent(target.name), target == GridPaintingState.scenePaintTarget,
                            () => SelectTarget(target));
            menu.AddSeparator("");
            const string create = "Create New Tilemap/";
            foreach (var name in new[] { "Rectangular", "Hexagonal Point Top", "Hexagonal Flat Top", "Isometric", "Isometric Z as Y" })
                menu.AddItem(new GUIContent(create + name), false,
                    () => EditorApplication.ExecuteMenuItem("GameObject/2D Object/Tilemap/" + name));
            menu.AddItem(new GUIContent(create + "Oblique"), false, () => CreateAndSelect(palette, grid));
            menu.DropDown(popup.worldBound);
            return true;
        }

        // Overlay 与 SceneView 的内容根节点是同一面板下的兄弟节点。
        private static VisualElement SceneRoot(SceneView scene) =>
            scene.rootVisualElement.panel?.visualTree ?? scene.rootVisualElement;

        private static void AttachCreationPopup() => ObliquePalettePopup.Attach(EditorWindow.focusedWindow);

        private static void Attach()
        {
            // 弹窗获得焦点时 UI 面板可能尚未创建，在下一次编辑器更新时重试。
            AttachCreationPopup();
            if (EditorApplication.timeSinceStartup < nextCheck)
                return;
            nextCheck = EditorApplication.timeSinceStartup + .5;
            var palette = GridPaintingState.palette;
            bool active = palette && palette.TryGetComponent<ObliqueGrid>(out var layout) && layout.enabled;
            foreach (SceneView scene in SceneView.sceneViews)
                UpdateClipboards(SceneRoot(scene), active);
            if (EditorWindow.HasOpenInstances<GridPaintPaletteWindow>())
                foreach (var window in Resources.FindObjectsOfTypeAll<GridPaintPaletteWindow>())
                    UpdateClipboards(window.rootVisualElement, active);
        }

        internal static void UpdateClipboards(VisualElement root, bool active)
        {
            GuardTargetMenu(root);
            foreach (var clipboard in root.Query<TilePaletteClipboardElement>().ToList())
            {
                var view = clipboard.Q<ProjectionView>();
                if (active && view == null)
                    clipboard.Add(new ProjectionView(clipboard));
                if (!active)
                    view?.RemoveFromHierarchy();
            }
        }

        // 锁定时用投影平面显示和取样。解锁后交还原生素材编辑器。
        private sealed class ProjectionView : VisualElement
        {
            private Vector2 pan;
            private float scale = 64;
            private Vector3Int start, end;
            private bool showGrid = true;
            private Vector2 Origin => contentRect.center + pan;

            public ProjectionView(TilePaletteClipboardElement parent)
            {
                AddToClassList("oblique-clipboard");
                style.position = Position.Absolute;
                style.left = style.right = style.top = style.bottom = 0;
                style.overflow = Overflow.Hidden;
                style.backgroundColor = new Color(.16f, .17f, .18f);
                generateVisualContent += Draw;
                RegisterCallback<PointerDownEvent>(Down);
                RegisterCallback<PointerMoveEvent>(Move);
                RegisterCallback<PointerUpEvent>(Up);
                RegisterCallback<WheelEvent>(e =>
                {
                    float old = scale;
                    scale = Mathf.Clamp(scale * Mathf.Pow(1.1f, -e.delta.y), 4, 512);
                    pan += ((Vector2)e.localMousePosition - Origin) * (1 - scale / old);
                    MarkDirtyRepaint();
                    e.StopPropagation();
                });
                var toggle = parent.GetFirstAncestorOfType<TilePaletteElement>()?
                    .Q<UnityEditor.Toolbars.EditorToolbarToggle>("Tile Palette Grid");
                schedule.Execute(() =>
                {
                    style.display = parent.clipboardUnlocked ? DisplayStyle.None : DisplayStyle.Flex;
                    if (toggle != null && showGrid != toggle.value)
                    {
                        showGrid = toggle.value;
                        MarkDirtyRepaint();
                    }
                }).Every(100);
            }

            private void Down(PointerDownEvent e)
            {
                if (!TryRead(GridPaintingState.palette, out _, out _, out var p))
                    return;
                this.CapturePointer(e.pointerId);
                if (e.button == 0)
                    start = end = PickCell(p, (Vector2)e.localPosition - Origin, scale);
                e.StopPropagation();
            }

            private void Move(PointerMoveEvent e)
            {
                if (!TryRead(GridPaintingState.palette, out _, out _, out var p))
                    return;
                if ((e.pressedButtons & 4) != 0)
                    pan += (Vector2)e.deltaPosition;
                end = PickCell(p, (Vector2)e.localPosition - Origin, scale);
                if ((e.pressedButtons & 1) == 0)
                    start = end;
                MarkDirtyRepaint();
                e.StopPropagation();
            }

            private void Up(PointerUpEvent e)
            {
                this.ReleasePointer(e.pointerId);
                e.StopPropagation();
                if (e.button != 0 || !TryRead(GridPaintingState.palette, out var map, out _, out var p))
                    return;
                end = PickCell(p, (Vector2)e.localPosition - Origin, scale);
                var bounds = ObliquePaintTool.Region(start, end);
                GridPaintingState.gridBrush.Pick(map, map.gameObject, bounds, start - bounds.min);
                SceneView.RepaintAll();
                MarkDirtyRepaint();
            }

            private Vector2 Pixel(Vector2 point) => Origin + new Vector2(point.x, -point.y) * scale;

            private void Draw(MeshGenerationContext context)
            {
                if (!TryRead(GridPaintingState.palette, out var map, out var size, out var p))
                    return;
                var painter = context.painter2D;
                if (showGrid)
                {
                    painter.strokeColor = new Color(.65f, .82f, 1, .32f);
                    painter.lineWidth = 1;
                    painter.BeginPath();
                    var range = ObliqueGridDisplay.PaletteBounds(contentRect, Origin, scale, p);
                    foreach (var line in ObliqueGridDisplay.Lines(range))
                    {
                        painter.MoveTo(Pixel(p.Project(line.from)));
                        painter.LineTo(Pixel(p.Project(line.to)));
                    }
                    painter.Stroke();
                }
                foreach (var c in map.cellBounds.allPositionsWithin)
                {
                    var sprite = map.GetSprite(c);
                    if (!sprite || c.z != 0)
                        continue;
                    var center = Pixel(p.ProjectAnchor((Vector2Int)c, size, map.tileAnchor));
                    var verts = sprite.vertices;
                    var uv = sprite.uv;
                    var indices = sprite.triangles;
                    var mesh = context.Allocate(verts.Length, indices.Length, sprite.texture);
                    var tint = (Color32)(map.color * map.GetColor(c));
                    var matrix = map.GetTransformMatrix(c);
                    for (int i = 0; i < verts.Length; i++)
                    {
                        var v = matrix.MultiplyPoint3x4(verts[i]);
                        var xy = center + new Vector2(v.x, -v.y) * scale;
                        // 顶点位置已转换到面板的向下 Y 轴，保留 Sprite 原始 UV。
                        mesh.SetNextVertex(new Vertex { position = new Vector3(xy.x, xy.y, Vertex.nearZ),
                            tint = tint, uv = uv[i] });
                    }
                    bool mirrored = matrix.determinant < 0;
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        mesh.SetNextIndex(indices[i]);
                        mesh.SetNextIndex(indices[i + (mirrored ? 2 : 1)]);
                        mesh.SetNextIndex(indices[i + (mirrored ? 1 : 2)]);
                    }
                }

                var b = ObliquePaintTool.Region(start, end);
                painter.strokeColor = Color.yellow;
                painter.lineWidth = 2;
                painter.BeginPath();
                painter.MoveTo(Pixel(p.Project(new Vector2(b.xMin, b.yMin))));
                painter.LineTo(Pixel(p.Project(new Vector2(b.xMax, b.yMin))));
                painter.LineTo(Pixel(p.Project(new Vector2(b.xMax, b.yMax))));
                painter.LineTo(Pixel(p.Project(new Vector2(b.xMin, b.yMax))));
                painter.ClosePath();
                painter.Stroke();
            }
        }
    }
}
