using UnityEngine;

namespace Moozensoft.Oblique
{
    // 仅用于物件画笔创建的对象。原生 Tile 关联物件仍由 Tilemap 负责生命周期。
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class ObliquePlacement : MonoBehaviour
    {
        [SerializeField] private Vector3Int cell;
        [SerializeField] private Vector3 anchor;
        [SerializeField] private Vector3 offset;
        private ObliqueGrid grid;
        private bool projected;
        [SerializeField, HideInInspector] private bool inRectangle;

        public Vector3Int Cell => cell;
        public Vector3 Anchor => anchor;
        public Vector3 Offset => offset;

        public void Place(Vector3Int position, Vector3 pivot, Vector3 translation)
        {
            cell = position;
            anchor = pivot;
            offset = translation;
            inRectangle = false;
            OnTransformParentChanged();
        }

        private void OnEnable() => OnTransformParentChanged();

        private void OnTransformParentChanged()
        {
            grid = GetComponentInParent<ObliqueGrid>();
            LateUpdate();
        }

        private void LateUpdate() => SyncLayout();

        internal void SyncLayout(ObliqueGrid owner = null)
        {
            if (owner)
                grid = owner;
            if (!grid || !transform.parent)
                return;
            // 切回普通布局只还原一次，此后允许原生工具自由移动。
            if (!grid.IsOblique && !projected && !owner)
                return;
            projected = grid.IsOblique;
            if (projected && inRectangle)
                CaptureRectangleMovement();
            inRectangle = !projected;
            var next = grid.AnchorToLocal(cell, anchor) + transform.localRotation * offset;
            if (transform.localPosition != next)
                transform.localPosition = next;
        }

        private void CaptureRectangleMovement()
        {
            var native = grid.GetComponent<Grid>();
            var rotation = transform.localRotation;
            var pivot = Grid.Swizzle(native.cellSwizzle, Vector3.Scale(native.cellSize, anchor));
            // 先去掉画笔偏移，再按原生格距还原移动后的格子及亚格位移。
            var position = transform.localPosition - pivot;
            var next = Vector3Int.RoundToInt(native.LocalToCellInterpolated(position - rotation * offset));
            if (native.cellSize.z + native.cellGap.z == 0)
                next.z = cell.z;
            cell = next;
            offset = Quaternion.Inverse(rotation) * (position - native.CellToLocal(cell));
        }
    }
}
