using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Editor
{
    internal static partial class ObliquePaintTool
    {
        private static bool dragging;
        private static TileChangeData[] dragItems;
        private static Tilemap dragTarget;

        private static IEnumerable<TileChangeData> DroppedItems(Vector3Int origin, TileBase[] tiles)
        {
            // 与内置矩形调色板保持相同的多资产排列。
            int width = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(tiles.Length)));
            for (int i = 0; i < tiles.Length; i++)
            {
                var cell = origin + new Vector3Int(i % width, -(i / width), 0);
                yield return new TileChangeData(cell, tiles[i], Color.white, Matrix4x4.identity);
            }
        }

        internal static bool DropTiles(ObliqueGrid grid, Tilemap map, Ray ray, int z, TileBase[] tiles)
        {
            if (tiles.Length == 0 || !ObliqueScenePicking.TryPick(grid, map.transform, ray, z, out var cell))
                return false;
            Undo.RegisterCompleteObjectUndo(map, "拖入斜投影瓦片");
            map.SetTiles(DroppedItems(cell, tiles).ToArray(), false);
            grid.RefreshRendering();
            return true;
        }

        private static bool HandleDrop(SceneView scene, Event e)
        {
            if (dragging && (e.type == EventType.DragExited || e.type == EventType.MouseLeaveWindow ||
                (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)))
                Clear();
            if (e.type != EventType.DragUpdated && e.type != EventType.DragPerform)
            {
                if (dragging && dragTarget && dragItems != null && e.type == EventType.Repaint)
                    ShowPreview(scene, dragTarget, dragTarget.GetComponentInParent<ObliqueGrid>(), dragItems);
                return dragging && (e.type == EventType.Layout || e.type == EventType.Repaint);
            }

            var selected = Selection.activeGameObject;
            var owner = selected ? selected.GetComponentInParent<Grid>() : null;
            if (!owner || !owner.TryGetComponent<ObliqueGrid>(out var grid) || !grid.IsOblique)
                return false;
            var tiles = DragAndDrop.objectReferences.OfType<TileBase>().ToArray();
            if (tiles.Length == 0)
                return false;

            // 根节点本身没有明确目标时要求先选定图层，防止误写当前 Palette 的其他目标。
            var map = selected.GetComponentInParent<Tilemap>();
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            int z = GridPaintingState.lastSceneViewGridPosition.z;
            if (!map || map.layoutGrid != owner || !map.GetComponent<TilemapRenderer>() ||
                !ObliqueScenePicking.TryPick(grid, map.transform, ray, z, out var cell))
            {
                Clear();
                DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
            }
            else if (e.type == EventType.DragUpdated)
            {
                dragging = true;
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                dragTarget = map;
                dragItems = DroppedItems(cell, tiles).ToArray();
            }
            else
            {
                if (DropTiles(grid, map, ray, z, tiles))
                    DragAndDrop.AcceptDrag();
                Clear();
            }
            scene.Repaint();
            e.Use();
            return true;
        }
    }
}
