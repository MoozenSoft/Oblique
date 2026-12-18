using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Tilemaps;
using UnityEngine;

namespace Moozensoft.Oblique.Editor
{
    [InitializeOnLoad]
    internal static class ObliqueGridDisplay
    {
        static ObliqueGridDisplay()
        {
            SceneView.beforeSceneGui += BeforeScene;
        }

        internal static Transform Target(GameObject selected, out ObliqueGrid owner)
        {
            owner = null;
            if (!selected || EditorUtility.IsPersistent(selected))
                return null;
            var layout = selected.GetComponentInParent<GridLayout>();
            var grid = layout ? layout.GetComponentInParent<Grid>() : null;
            if (!grid || !grid.TryGetComponent(out owner) || !owner.IsOblique)
                return null;
            return layout.transform;
        }

        private static bool Painting => typeof(TilemapEditorTool).IsAssignableFrom(ToolManager.activeToolType);

        private static void BeforeScene(SceneView scene)
        {
            // 画笔工具自行判断是否接管预览，普通选中时只替换网格回调。
            if (Event.current.type == EventType.Repaint && !Painting && !EditorApplication.isPlayingOrWillChangePlaymode
                && Target(Selection.activeGameObject, out _))
                ObliqueScenePass.Suspend(gridOnly: true);
        }

        internal static void DrawScene(SceneView scene)
        {
            if (!scene.drawGizmos || !GizmoUtility.TryGetGizmoInfo(typeof(Grid), out var info) || !info.gizmoEnabled)
                return;
            bool painting = Painting;
            var target = Target(painting ? GridPaintingState.scenePaintTarget : Selection.activeGameObject, out var grid);
            if (!target)
                return;
            int z = painting ? GridPaintingState.lastSceneViewGridPosition.z : 0;
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            for (int i = 0; i < 4; i++)
            {
                var ray = scene.camera.ViewportPointToRay(new Vector3(i % 2, i / 2, 0));
                if (!ObliqueScenePicking.TryPick(grid, target, ray, z, out var corner))
                    return;
                min = Vector2Int.Min(min, (Vector2Int)corner);
                max = Vector2Int.Max(max, (Vector2Int)corner);
            }

            Vector3 World(Vector2Int cell) => target.TransformPoint(grid.CellToLocal(new Vector3Int(cell.x, cell.y, z)));
            using (new Handles.DrawingScope(new Color(.65f, .82f, 1, .32f)))
                foreach (var line in Lines(new RectInt(min, max - min + Vector2Int.one)))
                    Handles.DrawLine(World(line.from), World(line.to));
        }

        internal static RectInt PaletteBounds(Rect rect, Vector2 origin, float scale, ObliqueProjection projection)
        {
            var min = Vector2.positiveInfinity;
            var max = Vector2.negativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                var pixel = new Vector2(i % 2 == 0 ? rect.xMin : rect.xMax, i < 2 ? rect.yMin : rect.yMax);
                var cell = projection.Unproject(new Vector2(pixel.x - origin.x, origin.y - pixel.y) / scale);
                min = Vector2.Min(min, cell);
                max = Vector2.Max(max, cell);
            }
            var start = Vector2Int.FloorToInt(min);
            return new RectInt(start, Vector2Int.CeilToInt(max) - start);
        }

        // 行列端点与拾取共用同一坐标系。极远缩放时按原点对齐抽稀，避免网格突然消失。
        internal static IEnumerable<(Vector2Int from, Vector2Int to)> Lines(RectInt bounds)
        {
            if (bounds.width <= 0 || bounds.height <= 0)
                yield break;
            long step = 1;
            while (step * 512 < Mathf.Max(bounds.width, bounds.height))
                step *= 2;
            for (long x = bounds.xMin / step * step; x <= bounds.xMax; x += step)
                yield return (new Vector2Int((int)x, bounds.yMin), new Vector2Int((int)x, bounds.yMax));
            for (long y = bounds.yMin / step * step; y <= bounds.yMax; y += step)
                yield return (new Vector2Int(bounds.xMin, (int)y), new Vector2Int(bounds.xMax, (int)y));
        }
    }
}
