using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Editor
{
    // 保留当前工具和 Palette，按目标网格接管 Scene 的绘制事件。
    [InitializeOnLoad]
    internal static partial class ObliquePaintTool
    {
        private static readonly ObliqueStroke gesture = new();
        private static readonly ObliquePreview preview = new();
        internal static System.Func<GridBrush, Vector3Int, IEnumerable<TileChangeData>> PreviewItems = DefaultItems;
        internal static System.Func<GridBrush, Tilemap, Vector3Int, bool> PaintOverride;
        internal static System.Func<TileBase, Sprite> PreviewSprite;
        private static bool IsDrawing(System.Type type) => type == typeof(PaintTool) || type == typeof(EraseTool);

        static ObliquePaintTool()
        {
            SceneView.beforeSceneGui += scene => Handle(scene, true);
            SceneView.duringSceneGui += scene => { if (Event.current.type == EventType.Repaint) Handle(scene); };
            AssemblyReloadEvents.beforeAssemblyReload += preview.Dispose;
            GridPaintingState.scenePaintTargetChanged += _ => Clear();
            ToolManager.activeToolChanged += Clear;
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.playModeStateChanged += _ => Clear();
        }

        internal static bool CanHandle(GameObject target) =>
            target && target.TryGetComponent<Tilemap>(out var map) && map.layoutGrid
            && map.layoutGrid.GetComponent<ObliqueGrid>() is { IsOblique: true };

        internal static BoundsInt Footprint(Vector3Int cell, Vector3Int size, Vector3Int pivot) =>
            new BoundsInt(cell - pivot, size);

        internal static bool CanMove(BoundsInt selection, Vector3Int cell) => selection.Contains(cell);

        internal static BoundsInt Region(Vector3Int a, Vector3Int b)
        {
            var min = Vector3Int.Min(a, b);
            return new BoundsInt(min, Vector3Int.Max(a, b) - min + Vector3Int.one);
        }

        internal static bool IsPointerInput(Event e) => IsPointerInput(e.type, e.button, e.modifiers);

        internal static bool IsPointerInput(EventType type, int button, EventModifiers modifiers) =>
            button == 0 && (modifiers & EventModifiers.Alt) == 0 &&
            (type == EventType.MouseDown || type == EventType.MouseDrag || type == EventType.MouseUp);

        internal static System.Type ResolveTool(System.Type type, bool controlPressed)
        {
            if (!controlPressed)
                return type;
            if (type == typeof(MoveTool))
                return typeof(SelectTool);
            return IsDrawing(type) || type == typeof(BoxTool) || type == typeof(FillTool) || type == typeof(SelectTool)
                ? typeof(PickingTool) : type;
        }

        internal static bool ShowSprite(EventType type, bool erase) =>
            !erase && (type == EventType.Repaint || type == EventType.MouseMove);

        internal static bool ShowHover(bool ownsPointer, Vector2 point, Vector2 viewport) =>
            ownsPointer && new Rect(Vector2.zero, viewport).Contains(point);

        internal static bool HandlePointerOutsideScene(SceneView scene, ObliqueGrid grid, GameObject target, System.Type type)
        {
            // 离开 Scene 后仍会收到 Repaint，不能把窗口外的坐标当成填充起点。
            var viewport = scene.camera.pixelRect.size / EditorGUIUtility.pixelsPerPoint;
            if (ShowHover(EditorWindow.mouseOverWindow == scene, Event.current.mousePosition, viewport))
                return false;
            if ((type == typeof(SelectTool) || type == typeof(MoveTool)) && GridSelection.target == target)
                Draw(scene, grid, target.transform, GridSelection.position, false);
            return true;
        }

        internal static IEnumerable<Vector3Int> StrokeCells(Vector3Int start, Vector3Int end)
        {
            var delta = end - start;
            int count = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            if (count == 0)
                yield return end;
            for (int i = 1; i <= count; i++)
                yield return Vector3Int.RoundToInt(Vector3.Lerp(start, end, (float)i / count));
        }

        private static void Clear()
        {
            dragging = false;
            dragItems = null;
            gesture.End();
        }

        internal static bool HandlesBrush(System.Type type, GridBrushBase brush) =>
            (brush is GridBrush || brush is IObliqueBrush) &&
            (IsDrawing(type) || type == typeof(BoxTool) || type == typeof(FillTool) ||
             type == typeof(PickingTool) || type == typeof(SelectTool) || type == typeof(MoveTool));

        internal static BoundsInt SelectionBounds(System.Type type, BoundsInt selection, BoundsInt hover,
            bool active, Vector3Int delta)
        {
            if (type == typeof(SelectTool) && !active)
                return selection;
            if (type == typeof(MoveTool))
                return new BoundsInt(selection.min + (active ? delta : Vector3Int.zero), selection.size);
            return hover;
        }

        private static void Handle(SceneView scene, bool before = false)
        {
            var e = Event.current;
            if (before && e.type == EventType.Repaint && dragging)
            {
                ObliqueScenePass.Suspend();
                return;
            }
            if (!EditorApplication.isPlayingOrWillChangePlaymode && HandleDrop(scene, e))
                return;
            var type = gesture.CurrentTool;
            bool drawing = IsDrawing(type);
            var target = GridPaintingState.scenePaintTarget;
            var brush = GridPaintingState.gridBrush;
            if (ObliqueStroke.ShouldCancel(e) || !CanHandle(target) || !HandlesBrush(type, brush))
            {
                Clear();
                return;
            }

            var grid = target.GetComponentInParent<ObliqueGrid>();
            var map = target.GetComponent<Tilemap>();
            bool fill = type == typeof(FillTool);
            bool erase = fill ? brush is GridBrush bucket && bucket.cellCount > 0 && !bucket.cells[0].tile
                : type == typeof(EraseTool) || e.shift;
            if (!gesture.TryPick(scene, before, grid, target, out var cell))
                return;

            if (e.type == EventType.MouseMove || e.type == EventType.Repaint)
            {
                var bounds = Region(!gesture.Active ? cell : gesture.Start, cell);
                if (drawing)
                {
                    if (brush is IObliqueBrush custom)
                        bounds = custom.GetFootprint(cell);
                    else if (brush is GridBrush standard)
                        bounds = Footprint(cell, standard.size, standard.pivot);
                }
                if (GridSelection.target == target)
                    bounds = SelectionBounds(type, GridSelection.position, bounds, gesture.Active, cell - gesture.Start);
                if (e.type == EventType.Repaint)
                    Draw(scene, grid, target.transform, bounds, erase);
                bool show = ShowSprite(e.type, erase && !fill) && (!drawing || !gesture.Active);
                if (show && e.type == EventType.Repaint)
                {
                    var area = type == typeof(FillTool) ? FillBounds(map, cell) : bounds;
                    if (Large(area))
                        Handles.Label(target.transform.TransformPoint(grid.CellToLocal(cell)), "局部预览，落笔使用完整范围");
                    ShowPreview(scene, map, grid, PreviewFor(type, map, brush, cell, bounds), fill && erase);
                }
                if (e.type == EventType.MouseMove)
                {
                    scene.Repaint();
                    e.Use();
                }
                return;
            }
            if (!gesture.Capture(target, cell))
                return;
            if (e.type == EventType.MouseDown && type != typeof(PickingTool) && type != typeof(SelectTool))
                Undo.RegisterCompleteObjectUndo(map, "Oblique 绘制");
            if (drawing && gesture.Previous != cell)
            {
                foreach (var next in StrokeCells(gesture.Previous ?? cell, cell))
                {
                    if (erase)
                        brush.Erase(map, target, next);
                    else if (!(brush is GridBrush standard) || PaintOverride?.Invoke(standard, map, next) != true)
                        brush.Paint(map, target, next);
                }
                gesture.Previous = cell;
            }
            if (e.type == EventType.MouseUp)
            {
                var region = Region(gesture.Start, cell);
                if (type == typeof(BoxTool))
                {
                    if (erase)
                        brush.BoxErase(map, target, region);
                    else
                        brush.BoxFill(map, target, region);
                }
                else if (type == typeof(FillTool))
                    brush.FloodFill(map, target, cell);
                else if (type == typeof(PickingTool))
                    brush.Pick(map, target, region, gesture.Start - region.min);
                else
                    gesture.CommitSelection(target, cell, MoveTiles);
                Clear();
            }
            grid.RefreshRendering();
            scene.Repaint();
            e.Use();
        }

        private static bool MoveTiles(Transform target, BoundsInt from, Vector3Int delta)
        {
            MoveSelection(target.GetComponent<Tilemap>(), from, new BoundsInt(from.min + delta, from.size));
            return true;
        }

        internal static void MoveSelection(Tilemap map, BoundsInt from, BoundsInt to)
        {
            var delta = to.min - from.min;
            if (delta == Vector3Int.zero)
                return;

            // 先读取整个选区再写入。活动画笔的 MoveEnd 可能调用随机 Paint。
            var moves = new List<TileChangeData>();
            var flags = new List<TileFlags>();
            var cleared = new List<Vector3Int>();
            foreach (var item in MovedItems(map, from, delta))
            {
                var cell = item.position - delta;
                moves.Add(item);
                flags.Add(map.GetTileFlags(cell));
                cleared.Add(cell);
            }
            if (moves.Count == 0)
                return;
            map.SetTiles(cleared.ToArray(), new TileBase[cleared.Count]);
            map.SetTiles(moves.ToArray(), true);
            for (int i = 0; i < moves.Count; i++)
                map.SetTileFlags(moves[i].position, flags[i]);
        }

        internal static void Draw(SceneView scene, ObliqueGrid grid, Transform target, BoundsInt bounds, bool erase)
        {
            Vector3 World(Vector3Int cell) => target.TransformPoint(grid.CellToLocal(cell));
            var p = bounds.min;
            var dx = Vector3Int.right * bounds.size.x;
            var dy = Vector3Int.up * bounds.size.y;
            Handles.DrawSolidRectangleWithOutline(new[] { World(p), World(p + dx),
                World(p + dx + dy), World(p + dy) },
                new Color(1, 1, 1, .12f), erase ? Color.red : Color.yellow);
        }

        internal static IEnumerable<TileChangeData> DefaultItems(GridBrush brush, Vector3Int position)
        {
            var bounds = Footprint(position, brush.size, brush.pivot);
            foreach (var cell in bounds.allPositionsWithin)
            {
                var item = brush.cells[brush.GetCellIndex(cell - bounds.min)];
                yield return new TileChangeData(cell, item.tile, item.color, item.matrix);
            }
        }

        internal static IEnumerable<TileChangeData> MovedItems(Tilemap map, BoundsInt from, Vector3Int delta)
        {
            foreach (var cell in from.allPositionsWithin)
            {
                var tile = map.GetTile(cell);
                if (tile)
                    yield return new TileChangeData(cell + delta, tile, map.GetColor(cell), map.GetTransformMatrix(cell));
            }
        }

        internal static IEnumerable<TileChangeData> PreviewFor(System.Type type, Tilemap map,
            GridBrushBase brush, Vector3Int cell, BoundsInt bounds)
        {
            if (type == typeof(MoveTool) && GridSelection.target == map.gameObject)
            {
                var delta = bounds.min - GridSelection.position.min;
                return MovedItems(map, Window(GridSelection.position, cell - delta), delta);
            }
            if (type == typeof(SelectTool) || type == typeof(PickingTool) || type == typeof(MoveTool))
                return null;
            if (brush is IObliqueBrush custom)
                return custom.GetPreview(map, cell);
            var standard = (GridBrush)brush;
            if (type == typeof(BoxTool))
                return BoxItems(standard, bounds, cell);
            if (type == typeof(FillTool))
                return FillItems(map, standard, cell);
            if (Large(bounds) && standard.GetType() == typeof(GridBrush))
                return BoxItems(standard, bounds, cell);
            return PreviewItems(standard, cell);
        }

        private static bool Large(BoundsInt bounds) =>
            (double)bounds.size.x * bounds.size.y * bounds.size.z > 128 * 128;

        // 在枚举之前约束工作范围，保留原点以便正确重复笔刷图案。
        private static BoundsInt Window(BoundsInt bounds, Vector3Int cell)
        {
            if (!Large(bounds))
                return bounds;
            var window = new BoundsInt(cell.x - 64, cell.y - 64, cell.z, 128, 128, 1);
            window.ClampToBounds(bounds);
            return window;
        }

        private static IEnumerable<TileChangeData> BoxItems(GridBrush brush, BoundsInt bounds, Vector3Int cell)
        {
            foreach (var pos in Window(bounds, cell).allPositionsWithin)
            {
                var relative = pos - bounds.min;
                var item = brush.cells[brush.GetCellIndexWrapAround(relative.x, relative.y, relative.z)];
                if (item.tile)
                    yield return new TileChangeData(pos, item.tile, item.color, item.matrix);
            }
        }

        private static BoundsInt FillBounds(Tilemap map, Vector3Int cell)
        {
            // 原生 FloodFill 会先将起点纳入地图范围。预览只扩展局部副本。
            var bounds = map.cellBounds;
            bounds.SetMinMax(Vector3Int.Min(bounds.min, cell), Vector3Int.Max(bounds.max, cell + Vector3Int.one));
            return bounds;
        }

        private static IEnumerable<TileChangeData> FillItems(Tilemap map, GridBrush brush, Vector3Int cell)
        {
            if (brush.cellCount == 0)
                yield break;
            var bounds = Window(FillBounds(map, cell), cell);
            var source = map.GetTile(cell);
            var tile = brush.cells[0].tile;
            if (!tile && !source)
                yield break;
            if (tile == source)
            {
                yield return new TileChangeData(cell, tile, map.GetColor(cell), map.GetTransformMatrix(cell));
                yield break;
            }
            // FloodFill 只接收 Tile 引用，预览取替换瓦片自身的默认属性。
            var replacement = tile as Tile;
            var tint = replacement ? replacement.color : Color.white;
            var transform = replacement ? replacement.transform : Matrix4x4.identity;
            if (source)
            {
                using var data = new SerializedObject(brush);
                var contiguous = data.FindProperty("m_FloodFillContiguousOnly");
                if (contiguous != null && !contiguous.boolValue)
                {
                    // GridBrush 对非空源格调用 SwapTile，包含当前 Tilemap 的其他层。
                    foreach (var pos in bounds.allPositionsWithin)
                        if (map.GetTile(pos) == source)
                            yield return new TileChangeData(pos, tile, tint, transform);
                    yield break;
                }
            }
            var queue = new Queue<Vector3Int>();
            var visited = new HashSet<Vector3Int>();
            queue.Enqueue(cell);
            while (queue.Count > 0)
            {
                var next = queue.Dequeue();
                if (!bounds.Contains(next) || !visited.Add(next) || map.GetTile(next) != source)
                    continue;
                yield return new TileChangeData(next, tile, tint, transform);
                queue.Enqueue(next + Vector3Int.left);
                queue.Enqueue(next + Vector3Int.right);
                queue.Enqueue(next + Vector3Int.up);
                queue.Enqueue(next + Vector3Int.down);
            }
        }

        private static void ShowPreview(SceneView scene, Tilemap map, ObliqueGrid grid, IEnumerable<TileChangeData> items, bool erase = false)
        {
            if (items == null)
                return;
            preview.Begin(scene.camera);
            var world = map.transform.localToWorldMatrix;
            var orientation = map.orientationMatrix;
            var color = map.color * new Color(1, 1, 1, .6f);
            foreach (var item in items)
            {
                if (erase && !item.tile)
                {
                    var c = item.position;
                    preview.AppendErase(world.MultiplyPoint3x4(grid.CellToLocal(c)),
                        world.MultiplyPoint3x4(grid.CellToLocal(c + Vector3Int.right)),
                        world.MultiplyPoint3x4(grid.CellToLocal(c + Vector3Int.right + Vector3Int.up)),
                        world.MultiplyPoint3x4(grid.CellToLocal(c + Vector3Int.up)));
                    continue;
                }
                var sprite = item.tile is Tile tile ? tile.sprite : PreviewSprite?.Invoke(item.tile);
                if (sprite)
                    preview.Append(sprite, world * Matrix4x4.Translate(grid.AnchorToLocal(map, item.position)) *
                        orientation * item.transform, color * item.color);
            }
            preview.End();
        }
    }
}
