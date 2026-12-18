using System;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Tilemaps;
using UnityEngine;

namespace Moozensoft.Oblique.Editor
{
    // 两类画笔分别持有手势，使用同一套鼠标捕获与撤销规则。
    internal sealed class ObliqueStroke
    {
        private int group = -1;
        private int control;
        public bool Active => group >= 0;
        public bool Blocked => GUIUtility.hotControl != 0 && (!Active || GUIUtility.hotControl != control);
        public Type Tool { get; private set; }
        public Vector3Int Start { get; private set; }
        public Vector3Int? Previous { get; set; }

        public Type CurrentTool => Active ? Tool : ObliquePaintTool.ResolveTool(ToolManager.activeToolType, Event.current.control);

        public static bool ShouldCancel(Event e) => EditorApplication.isPlayingOrWillChangePlaymode ||
            e.alt || e.type == EventType.MouseLeaveWindow ||
            (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape);

        public bool TryPick(SceneView scene, bool before, ObliqueGrid grid, GameObject target, out Vector3Int cell)
        {
            var e = Event.current;
            int z = GridPaintingState.lastSceneViewGridPosition.z;
            if (!ObliqueScenePicking.TryPick(grid, target.transform, HandleUtility.GUIPointToWorldRay(e.mousePosition), z, out cell))
            {
                End();
                if (ObliquePaintTool.IsPointerInput(e))
                    e.Use();
                return false;
            }
            if (e.type != EventType.Repaint)
                return true;
            if (!before)
                return !ObliquePaintTool.HandlePointerOutsideScene(scene, grid, target, CurrentTool);
            ObliqueScenePass.Suspend();
            return false;
        }

        public bool Capture(GameObject target, Vector3Int cell)
        {
            var e = Event.current;
            if (!ObliquePaintTool.IsPointerInput(e) || Blocked)
                return false;
            if (e.type != EventType.MouseDown)
                return Active;
            var tool = CurrentTool;
            if (tool == typeof(MoveTool) &&
                (GridSelection.target != target || !ObliquePaintTool.CanMove(GridSelection.position, cell)))
            {
                e.Use();
                return false;
            }
            Begin(tool, cell);
            return true;
        }

        public void CommitSelection(GameObject target, Vector3Int cell, Func<Transform, BoundsInt, Vector3Int, bool> move)
        {
            if (Tool == typeof(SelectTool))
                GridSelection.Select(target, ObliquePaintTool.Region(Start, cell));
            else if (Tool == typeof(MoveTool) && GridSelection.target == target && cell != Start)
            {
                var from = GridSelection.position;
                var delta = cell - Start;
                if (move(target.transform, from, delta))
                    GridSelection.position = new BoundsInt(from.min + delta, from.size);
            }
        }

        public void Begin(Type tool, Vector3Int cell)
        {
            End();
            control = GUIUtility.GetControlID(FocusType.Passive);
            GUIUtility.hotControl = control;
            Tool = tool;
            Start = cell;
            Undo.IncrementCurrentGroup();
            group = Undo.GetCurrentGroup();
        }

        public void End()
        {
            if (!Active)
                return;
            Undo.CollapseUndoOperations(group);
            if (GUIUtility.hotControl == control)
                GUIUtility.hotControl = 0;
            Previous = null;
            Tool = null;
            group = -1;
        }
    }
}
