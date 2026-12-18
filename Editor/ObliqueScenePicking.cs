using UnityEngine;

namespace Moozensoft.Oblique.Editor
{
    internal static class ObliqueScenePicking
    {
        public static bool TryPick(ObliqueGrid grid, Ray ray, out Vector3Int cell) =>
            TryPick(grid, ray, 0, out cell);

        public static bool TryPick(ObliqueGrid grid, Ray ray, int layer, out Vector3Int cell) =>
            TryPick(grid, grid.transform, ray, layer, out cell);

        public static bool TryPick(ObliqueGrid grid, Transform target, Ray ray, int layer, out Vector3Int cell)
        {
            cell = default;
            var origin = new Vector3(0, 0, layer);
            Vector3 World(Vector3 p) => target.TransformPoint(grid.CellToLocalInterpolated(p));
            var plane = new Plane(World(origin), World(origin + Vector3.right), World(origin + Vector3.up));
            if (!plane.Raycast(ray, out float distance))
                return false;
            cell = grid.LocalToCell(target.InverseTransformPoint(ray.GetPoint(distance)));
            cell.z = layer;
            return true;
        }
    }
}
