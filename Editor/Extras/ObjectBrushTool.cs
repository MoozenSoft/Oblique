using System.Collections.Generic;
using Moozensoft.Oblique.Editor;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Editor.Extras
{
    [InitializeOnLoad]
    internal static class ObjectBrushTool
    {
        private static readonly ObliqueStroke gesture = new();
        private static readonly ObliquePreview preview = new();

        static ObjectBrushTool()
        {
            SceneView.beforeSceneGui += scene => Handle(scene, true);
            SceneView.duringSceneGui += scene => { if (Event.current.type == EventType.Repaint) Handle(scene); };
            AssemblyReloadEvents.beforeAssemblyReload += preview.Dispose;
            GridPaintingState.scenePaintTargetChanged += _ => Finish();
            ToolManager.activeToolChanged += Finish;
            AssemblyReloadEvents.beforeAssemblyReload += Finish;
            EditorApplication.playModeStateChanged += _ => Finish();
        }

        private static void Finish() => gesture.End();

        private static ObliquePlacement Find(Transform parent, Vector3Int cell)
        {
            foreach (Transform child in parent)
                if (child.TryGetComponent<ObliquePlacement>(out var placed) && placed.Cell == cell)
                    return placed;
            return null;
        }

        [MenuItem("Tools/Oblique/Adopt Selected Rectangle Objects")]
        private static void AdoptSelected()
        {
            var anchor = GridPaintingState.gridBrush is GameObjectBrush brush
                ? brush.m_Anchor : new Vector3(.5f, .5f, 0);
            foreach (var item in Selection.transforms)
                if (!Adopt(item, anchor))
                    Debug.LogWarning("无法接管该物件。请检查父网格、已有标记或目标格占用情况。", item);
        }

        // 原生物件没有来源标记，只有用户明确选择的物件才允许迁移。
        internal static bool Adopt(Transform item, Vector3 anchor)
        {
            if (!item || !item.parent || EditorUtility.IsPersistent(item) ||
                item.GetComponent<GridLayout>() || item.GetComponent<ObliquePlacement>() ||
                (item.gameObject.hideFlags & HideFlags.DontSave) != 0)
                return false;
            var parent = item.parent;
            var grid = parent.GetComponentInParent<Grid>();
            var map = parent.GetComponent<Tilemap>();
            if (!grid || (parent != grid.transform && !map) ||
                !grid.TryGetComponent<ObliqueGrid>(out var layout) || !layout.IsOblique)
                return false;

            var pivot = Grid.Swizzle(grid.cellSwizzle, Vector3.Scale(grid.cellSize, anchor));
            var local = item.localPosition - pivot;
            var cell = Vector3Int.RoundToInt(grid.LocalToCellInterpolated(local));
            if (Find(parent, cell) || (map && map.GetInstantiatedObject(cell) == item.gameObject))
                return false;
            var offset = Quaternion.Inverse(item.localRotation) * (local - grid.CellToLocal(cell));
            Undo.RegisterCompleteObjectUndo(item, "接管矩形网格物件");
            var placement = Undo.AddComponent<ObliquePlacement>(item.gameObject);
            placement.Place(cell, anchor, offset);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            PrefabUtility.RecordPrefabInstancePropertyModifications(placement);
            return true;
        }

        internal static void Apply(GameObjectBrush brush, ObliqueGrid layout, Transform parent, Vector3Int position, bool erase)
        {
            if (!layout.IsOblique)
                return;
            var footprint = ObliquePaintTool.Footprint(position, brush.size, brush.pivot);
            ApplyBox(brush, layout, parent, footprint, erase);
        }

        internal static void ApplyBox(GameObjectBrush brush, ObliqueGrid layout, Transform parent, BoundsInt footprint, bool erase)
        {
            if (!layout.IsOblique)
                return;
            foreach (var cell in footprint.allPositionsWithin)
            {
                var existing = Find(parent, cell);
                if (erase)
                {
                    if (existing)
                        Undo.DestroyObjectImmediate(existing.gameObject);
                    continue;
                }
                var relative = cell - footprint.min;
                var index = new Vector3Int(relative.x % brush.size.x, relative.y % brush.size.y, relative.z % brush.size.z);
                var item = brush.cells[brush.GetCellIndex(index)];
                if (existing || !item.gameObject)
                    continue;
                bool prefab = PrefabUtility.IsPartOfPrefabAsset(item.gameObject);
                var go = prefab ? (GameObject)PrefabUtility.InstantiatePrefab(item.gameObject, parent)
                    : Object.Instantiate(item.gameObject, parent);
                go.hideFlags = HideFlags.None;
                go.name = item.gameObject.name;
                go.transform.localScale = item.scale;
                go.transform.localRotation = item.orientation;
                if (!go.TryGetComponent<ObliquePlacement>(out var placed))
                    placed = go.AddComponent<ObliquePlacement>();
                placed.Place(cell, brush.m_Anchor, item.offset);
                go.SetActive(true);
                Undo.RegisterCreatedObjectUndo(go, "绘制斜投影物件");
            }
        }

        internal static void Pick(GameObjectBrush brush, Transform parent, BoundsInt region, Vector3Int pivot)
        {
            brush.Reset();
            brush.Init(region.size, pivot);
            foreach (var cell in region.allPositionsWithin)
            {
                var instance = Find(parent, cell);
                if (!instance)
                    continue;
                var key = cell - region.min;
                var prefab = PrefabUtility.GetCorrespondingObjectFromSource(instance.gameObject);
                if (!prefab)
                {
                    prefab = Object.Instantiate(instance.gameObject);
                    prefab.hideFlags = HideFlags.HideAndDontSave;
                    prefab.SetActive(false);
                }
                brush.SetGameObject(key, prefab);
                brush.SetScale(key, instance.transform.localScale);
                brush.SetOrientation(key, instance.transform.localRotation);
                brush.SetOffset(key, instance.Offset);
            }
        }

        internal static bool Move(Transform parent, BoundsInt region, Vector3Int delta)
        {
            var selected = new List<ObliquePlacement>();
            foreach (Transform child in parent)
            {
                if (!child.TryGetComponent<ObliquePlacement>(out var item) || !region.Contains(item.Cell))
                    continue;
                var destination = item.Cell + delta;
                if (!region.Contains(destination) && Find(parent, destination))
                    return false;
                selected.Add(item);
            }
            foreach (var item in selected)
            {
                Undo.RecordObjects(new Object[] { item, item.transform }, "移动斜投影物件");
                item.Place(item.Cell + delta, item.Anchor, item.Offset);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
                PrefabUtility.RecordPrefabInstancePropertyModifications(item.transform);
            }
            return selected.Count > 0;
        }

        internal static bool AppendObject(ObliquePreview batch, GameObject template, Matrix4x4 matrix)
        {
            // 只读取精灵层级，预览不实例化脚本、动画控制器或粒子。
            bool drawn = false;
            foreach (var renderer in template.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!renderer.enabled || !renderer.sprite)
                    continue;
                var relative = template.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var flip = Matrix4x4.Scale(new Vector3(renderer.flipX ? -1 : 1, renderer.flipY ? -1 : 1, 1));
                batch.Append(renderer.sprite, matrix * relative * flip, renderer.color * new Color(1, 1, 1, .6f));
                drawn = true;
            }
            return drawn;
        }

        private static void Handle(SceneView scene, bool before = false)
        {
            var target = GridPaintingState.scenePaintTarget;
            var e = Event.current;
            var type = gesture.CurrentTool;
            if (!target || ObliqueStroke.ShouldCancel(e) ||
                !(GridPaintingState.gridBrush is GameObjectBrush brush) ||
                !(target.GetComponentInParent<Grid>() is Grid owner) ||
                !owner.TryGetComponent<ObliqueGrid>(out var layout) || !layout.IsOblique)
            {
                Finish();
                return;
            }
            bool select = type == typeof(SelectTool);
            bool move = type == typeof(MoveTool);
            if (!select && !move && type != typeof(PaintTool) && type != typeof(EraseTool) &&
                type != typeof(PickingTool) && type != typeof(BoxTool))
                return;
            var parent = target.transform;
            if (!gesture.TryPick(scene, before, layout, target, out var cell))
                return;
            bool erase = type == typeof(EraseTool) || e.shift;
            if (e.type == EventType.Repaint)
            {
                var bounds = (select || type == typeof(PickingTool) || type == typeof(BoxTool)) && gesture.Active
                    ? ObliquePaintTool.Region(gesture.Start, cell)
                    : ObliquePaintTool.Footprint(cell, brush.size, brush.pivot);
                if (GridSelection.target == target)
                    bounds = ObliquePaintTool.SelectionBounds(type, GridSelection.position, bounds, gesture.Active, cell - gesture.Start);
                ObliquePaintTool.Draw(scene, layout, parent, bounds, erase);
                if (!erase && type == typeof(PaintTool))
                {
                    preview.Begin(scene.camera);
                    foreach (var pos in bounds.allPositionsWithin)
                    {
                        var item = brush.cells[brush.GetCellIndex(pos - bounds.min)];
                        if (!item.gameObject)
                            continue;
                        var point = layout.AnchorToLocal(pos, brush.m_Anchor) + item.orientation * item.offset;
                        var matrix = parent.localToWorldMatrix * Matrix4x4.TRS(point, item.orientation, item.scale);
                        if (!AppendObject(preview, item.gameObject, matrix))
                            Handles.Label(parent.TransformPoint(point), item.gameObject.name);
                    }
                    preview.End();
                }
            }
            if (e.type == EventType.MouseMove)
                scene.Repaint();
            if (!gesture.Capture(target, cell))
                return;
            if (select || move)
            {
                if (e.type == EventType.MouseUp)
                    gesture.CommitSelection(target, cell, Move);
            }
            else if (type == typeof(BoxTool))
            {
                if (e.type == EventType.MouseUp)
                    ApplyBox(brush, layout, parent, ObliquePaintTool.Region(gesture.Start, cell), erase);
            }
            else if (type == typeof(PickingTool))
            {
                if (e.type == EventType.MouseUp)
                {
                    var region = ObliquePaintTool.Region(gesture.Start, cell);
                    Pick(brush, parent, region, gesture.Start - region.min);
                }
            }
            else if (gesture.Previous != cell)
            {
                foreach (var next in ObliquePaintTool.StrokeCells(gesture.Previous ?? cell, cell))
                    Apply(brush, layout, parent, next, erase);
                gesture.Previous = cell;
            }
            if (e.type == EventType.MouseUp)
                Finish();
            e.Use();
        }
    }
}
