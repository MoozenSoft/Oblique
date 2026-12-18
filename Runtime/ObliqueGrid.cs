using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique
{
    [ExecuteAlways, RequireComponent(typeof(Grid)), DisallowMultipleComponent]
    public sealed partial class ObliqueGrid : MonoBehaviour
    {
        [SerializeField, HideInInspector] private Vector2 skew;
        private Grid grid;
        private Grid Layout => grid ? grid : grid = GetComponent<Grid>();

        // 原生 Grid 也可被其他脚本直接修改。只缓存有效快照，不序列化第二份网格尺寸。
        private ObliqueProjection projection;
        private Vector3 size;
        private Vector3 stride;
        private Vector2 appliedSkew;

        public Vector2 Skew => skew;
        public bool IsOblique => isActiveAndEnabled && Layout.cellLayout == GridLayout.CellLayout.Rectangle;


        public static bool IsValid(Vector3 size, Vector3 gap, Vector2 value) =>
            size.x > 0 && size.y > 0 && float.IsFinite(size.z + gap.z) &&
            ObliqueProjection.TryCreate(size + gap, value, out _);

        public bool TrySetSkew(Vector2 value)
        {
            if (!UpdateBasis(value))
                return false;
            skew = value;
            return true;
        }

        private bool UpdateBasis(Vector2 value)
        {
            var currentSize = Layout.cellSize;
            var currentStride = currentSize + Layout.cellGap;
            // 热重载可能只恢复尺寸与剪切字段，缓存是否可用由投影自身决定。
            if (projection.HasBasis && size.Equals(currentSize) && stride.Equals(currentStride) && appliedSkew.Equals(value))
                return true;

            if (!(currentSize.x > 0 && currentSize.y > 0 && float.IsFinite(currentStride.z)) ||
                !ObliqueProjection.TryCreate(currentStride, value, out var next))
                return false;

            size = currentSize;
            stride = currentStride;
            appliedSkew = value;
            projection = next;
            return true;
        }

        private bool UsesNativeLayout
        {
            get
            {
                // 隐藏关卡仍需预计算坐标，只有关闭组件或切换布局时才回退。
                if (!enabled || Layout.cellLayout != GridLayout.CellLayout.Rectangle)
                    return true;
                bool valid = UpdateBasis(skew);
                return !projection.HasBasis || (valid && appliedSkew.Equals(Vector2.zero));
            }
        }

        private Vector3 Project(Vector3 cell)
        {
            Vector3 point = projection.Project(cell);
            point.z = cell.z * stride.z;
            return Grid.Swizzle(Layout.cellSwizzle, point);
        }

        public Vector3 CellToLocal(Vector3Int cell) =>
            UsesNativeLayout ? Layout.CellToLocal(cell) : Project(cell);

        public Vector3 CellToLocalInterpolated(Vector3 cell) =>
            UsesNativeLayout ? Layout.CellToLocalInterpolated(cell) : Project(cell);

        private Vector3 Unproject(Vector3 local)
        {
            var point = Grid.InverseSwizzle(Layout.cellSwizzle, local);
            Vector3 cell = projection.Unproject(point);
            cell.z = stride.z == 0 ? 0 : point.z / stride.z;
            return cell;
        }

        public Vector3 LocalToCellInterpolated(Vector3 local) =>
            UsesNativeLayout ? Layout.LocalToCellInterpolated(local) : Unproject(local);

        public Vector3Int LocalToCell(Vector3 local)
        {
            if (UsesNativeLayout)
                return Layout.LocalToCell(local);
            var point = Grid.InverseSwizzle(Layout.cellSwizzle, local);
            var xy = projection.Pick(point);
            float z = stride.z == 0 ? 0 : point.z / stride.z;
            int layer = Mathf.RoundToInt(z);
            return new Vector3Int(xy.x, xy.y, layer * stride.z == point.z ? layer : Mathf.FloorToInt(z));
        }

        public Vector3 CellToWorld(Vector3 cell) => transform.TransformPoint(CellToLocalInterpolated(cell));
        public Vector3 CellToWorld(Vector3Int cell) => transform.TransformPoint(CellToLocal(cell));

        public Vector3Int WorldToCell(Vector3 world)
        {
            if (UsesNativeLayout)
                return Layout.WorldToCell(world);
            var local = transform.InverseTransformPoint(world);
            var corner = Vector3Int.RoundToInt(Unproject(local));
            return CellToWorld(corner).Equals(world) ? corner : LocalToCell(local);
        }

        // 锚点比例相对实际格尺寸，不能把间隙算入图像偏移。
        private Vector3 AnchorLocal(Vector3Int cell, Vector3 anchor)
        {
            Vector3 point = projection.ProjectAnchor((Vector2Int)cell, size, anchor);
            point.z = stride.z == 0 ? 0 : cell.z * stride.z + size.z * anchor.z;
            return Grid.Swizzle(Layout.cellSwizzle, point);
        }

        public Vector3 GetCellCenterLocal(Vector3Int cell) => UsesNativeLayout
            ? Layout.GetCellCenterLocal(cell)
            : AnchorLocal(cell, Vector3.one * .5f);

        public Vector3 GetCellCenterWorld(Vector3Int cell) => transform.TransformPoint(GetCellCenterLocal(cell));

        public Vector3 AnchorToLocal(Tilemap map, Vector3Int cell) => UsesNativeLayout
            ? map.GetCellCenterLocal(cell) : AnchorLocal(cell, map.tileAnchor);

        public Vector3 AnchorToLocal(Vector3Int cell, Vector3 anchor) => UsesNativeLayout
            ? Layout.CellToLocal(cell) + Grid.Swizzle(Layout.cellSwizzle, Vector3.Scale(Layout.cellSize, anchor))
            : AnchorLocal(cell, anchor);

        public Vector3 AnchorToWorld(Tilemap map, Vector3Int cell) =>
            map.transform.TransformPoint(AnchorToLocal(map, cell));
    }
}
