using UnityEditor;
using UnityEngine;

namespace Moozensoft.Oblique.Editor
{
    [CustomEditor(typeof(Grid)), CanEditMultipleObjects]
    internal sealed class ObliqueGridEditor : UnityEditor.Editor
    {
        private static readonly string[] Names = { "Rectangle", "Hexagon", "Isometric", "Isometric Z as Y", "Oblique" };
        private const int Oblique = 4;
        private string error;

        // 保留 Unity 6.6 的 Grid Gizmo 注册，Oblique 的网格由 ObliqueGridDisplay 绘制。
        private void OnSceneGUI() { }

        public override void OnInspectorGUI()
        {
            if (targets.Length != 1)
            {
                foreach (Grid selectedGrid in targets)
                {
                    if (!selectedGrid.TryGetComponent<ObliqueGrid>(out var projection) || !projection.enabled)
                        continue;
                    EditorGUILayout.HelpBox("所选网格包含 Oblique，请单独选择以校验布局参数。", MessageType.Info);
                    using (new EditorGUI.DisabledScope(true))
                        DrawDefaultInspector();
                    return;
                }
                DrawDefaultInspector();
                return;
            }

            var grid = (Grid)target;
            var layout = grid.GetComponent<ObliqueGrid>();
            bool enabled = layout && layout.enabled && grid.cellLayout == GridLayout.CellLayout.Rectangle;
            serializedObject.Update();
            if (enabled)
            {
                EditorGUI.BeginChangeCheck();
                var size = EditorGUILayout.Vector3Field("Cell Size", grid.cellSize);
                var gap = EditorGUILayout.Vector3Field("Cell Gap", grid.cellGap);
                var skew = new Vector2(EditorGUILayout.FloatField("Skew X", layout.Skew.x),
                    EditorGUILayout.FloatField("Skew Y", layout.Skew.y));
                if (EditorGUI.EndChangeCheck())
                    error = Apply(grid, size, gap, skew) ? null : "格宽、高和步长必须为正，剪切不能使格子翻转或接近退化。已保留原值。";
            }
            else
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_CellSize"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_CellGap"));
            }

            int current = enabled ? Oblique : (int)grid.cellLayout;
            int selected = EditorGUILayout.Popup("Cell Layout", current, Names);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_CellSwizzle"));
            serializedObject.ApplyModifiedProperties();
            if (selected != current)
            {
                bool oblique = selected == Oblique;
                var native = oblique ? GridLayout.CellLayout.Rectangle : (GridLayout.CellLayout)selected;
                error = SetLayout(grid, native, oblique) ? null : "当前尺寸、间隙与剪切不兼容，请先调整网格。";
            }

            if (error != null)
                EditorGUILayout.HelpBox(error, MessageType.Warning);
            if (enabled && !layout.Skew.Equals(Vector2.zero) && ObliqueGrid.IsValid(grid.cellSize, grid.cellGap, layout.Skew))
            {
                var size = ProjectedSize(grid.cellSize, grid.cellGap, layout.Skew);
                EditorGUILayout.HelpBox($"地面轮廓外框约为 {size.x:0.###} × {size.y:0.###} 局部单位。请核对地砖方向和轮廓，尺寸或倾斜不符会产生接缝。", MessageType.Info);
            }
            if (enabled && grid.GetComponentInChildren<UnityEngine.Tilemaps.TilemapCollider2D>())
                EditorGUILayout.HelpBox("原生 TilemapCollider2D 使用矩形布局，可能与投影画面错位。", MessageType.Warning);
        }

        internal static Vector2 ProjectedSize(Vector3 size, Vector3 gap, Vector2 skew) =>
            new Vector2(size.x + Mathf.Abs(skew.x) * size.y / (size.y + gap.y),
                size.y + Mathf.Abs(skew.y) * size.x / (size.x + gap.x));

        internal static bool SetLayout(Grid grid, GridLayout.CellLayout native, bool oblique)
        {
            var layout = grid.GetComponent<ObliqueGrid>();
            if (oblique && !ObliqueGrid.IsValid(grid.cellSize, grid.cellGap, layout ? layout.Skew : Vector2.zero))
                return false;

            Undo.RecordObject(grid, "切换网格布局");
            grid.cellLayout = oblique ? GridLayout.CellLayout.Rectangle : native;
            if (oblique && !layout)
                layout = Undo.AddComponent<ObliqueGrid>(grid.gameObject);
            if (layout)
            {
                Undo.RecordObject(layout, "切换斜投影");
                layout.enabled = oblique;
                PrefabUtility.RecordPrefabInstancePropertyModifications(layout);
                foreach (var placement in grid.GetComponentsInChildren<ObliquePlacement>(true))
                {
                    if (placement.GetComponentInParent<Grid>(true) != grid)
                        continue;
                    Undo.RecordObjects(new UnityEngine.Object[] { placement, placement.transform }, "转换物件锚点");
                    placement.SyncLayout(layout);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(placement);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(placement.transform);
                }
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(grid);
            SceneView.RepaintAll();
            return true;
        }

        internal static bool Apply(Grid grid, Vector3 size, Vector3 gap, Vector2 skew)
        {
            if (!ObliqueGrid.IsValid(size, gap, skew))
                return false;

            var layout = grid.GetComponent<ObliqueGrid>();
            Undo.RecordObjects(new UnityEngine.Object[] { grid, layout }, "调整斜投影");
            grid.cellSize = size;
            grid.cellGap = gap;
            layout.TrySetSkew(skew);
            PrefabUtility.RecordPrefabInstancePropertyModifications(grid);
            PrefabUtility.RecordPrefabInstancePropertyModifications(layout);
            SceneView.RepaintAll();
            return true;
        }
    }
}
