using System;
using UnityEngine;

namespace Moozensoft.Oblique
{
    public readonly struct ObliqueProjection
    {
        private readonly Vector2 stride;
        private readonly Vector2 skew;
        private readonly double determinant;

        internal bool HasBasis => determinant > 0;

        private ObliqueProjection(Vector2 stride, Vector2 skew, double determinant)
        {
            this.stride = stride;
            this.skew = skew;
            this.determinant = determinant;
        }

        public static bool TryCreate(Vector2 stride, Vector2 skew, out ObliqueProjection value)
        {
            value = default;
            double w = stride.x, h = stride.y, x = skew.x, y = skew.y;
            double area = w * h - x * y;
            // 按两条基向量的长度归一化，避免单位缩放改变退化判断。
            double scale = Math.Sqrt((w * w + y * y) * (h * h + x * x));
            if (!(w > 0 && h > 0 && area > 1e-6 * scale))
                return false;

            value = new ObliqueProjection(stride, skew, area);
            return true;
        }

        public Vector2 Project(Vector2 cell) => new Vector2(
            (float)((double)stride.x * cell.x + (double)skew.x * cell.y),
            (float)((double)stride.y * cell.y + (double)skew.y * cell.x));

        public Vector2 ProjectAnchor(Vector2 cell, Vector2 size, Vector2 anchor) =>
            Project(cell + new Vector2(size.x * anchor.x / stride.x, size.y * anchor.y / stride.y));

        public Vector2 Unproject(Vector2 point) => new Vector2(
            (float)(((double)stride.y * point.x - (double)skew.x * point.y) / determinant),
            (float)(((double)stride.x * point.y - (double)skew.y * point.x) / determinant));

        public Vector2Int Pick(Vector2 point)
        {
            var cell = Unproject(point);
            // 只有能精确回投到输入点的边界才校正，避免按坐标大小吸附相邻浮点数。
            var corner = Vector2Int.RoundToInt(cell);
            if (Project(corner).Equals(point))
                return corner;
            // 双轴剪切下另一分量也可能已舍入。固定候选整数轴，独立解另一轴再回投。
            var edgeY = (float)(((double)point.y - (double)skew.y * corner.x) / stride.y);
            var edgeX = (float)(((double)point.x - (double)skew.x * corner.y) / stride.x);
            bool onX = Project(new Vector2(corner.x, edgeY)).Equals(point) ||
                       Project(new Vector2(corner.x, cell.y)).Equals(point);
            bool onY = Project(new Vector2(edgeX, corner.y)).Equals(point) ||
                       Project(new Vector2(cell.x, corner.y)).Equals(point);
            return new Vector2Int(onX ? corner.x : Mathf.FloorToInt(cell.x),
                onY ? corner.y : Mathf.FloorToInt(cell.y));
        }
    }
}
