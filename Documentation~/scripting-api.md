# 脚本 API

命名空间与运行时程序集均为 `Moozensoft.Oblique`。在脚本的 asmdef 中引用该程序集，传入已配置的网格和其下的 Tilemap。

```csharp
using Moozensoft.Oblique;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class MapExample
{
    public static Vector3 Place(ObliqueGrid layout, Tilemap map, Vector3 hit, TileBase tile)
    {
        Vector3 local = map.transform.InverseTransformPoint(hit);
        Vector3Int cell = layout.LocalToCell(local);
        map.SetTile(cell, tile);
        return layout.AnchorToWorld(map, cell);
    }
}
```

- `IsOblique` 指示当前启用状态。`Skew` 为逻辑行列的每格偏移，`TrySetSkew(Vector2)` 在退化、翻转或非有限输入时返回 false。
- `CellToLocal(Vector3Int)`、`CellToWorld(Vector3Int)` 返回格子原点。连续坐标使用 `CellToLocalInterpolated(Vector3)`、`LocalToCellInterpolated(Vector3)` 和 `CellToWorld(Vector3)`。
- `LocalToCell(Vector3)`、`WorldToCell(Vector3)` 返回整数格。World 接口使用 Grid 的 Transform。子层单独偏移时如上例先转到图层局部。
- `GetCellCenterLocal`、`GetCellCenterWorld` 取 Grid 几何中心。`AnchorToLocal(map, cell)` 和 `AnchorToWorld(map, cell)` 使用对应图层的 Tile Anchor。
- `ObliqueProjection.TryCreate(stride, skew, out projection)` 创建独立 XY 数学模型，stride 包含间隙。只在成功后调用 Project、Unproject、Pick 或 ProjectAnchor。
- 调用 Tilemap 原生写入方法即可。LateUpdate 自动合并通知。仅在同帧同步读取派生网格或截图时调用 `RefreshRendering()`，避免每写一个格子就强制刷新。

## 自定义编辑器画笔

在仅限 Editor 的程序集中引用 `Moozensoft.Oblique.Editor` 和 `Unity.2D.Tilemap.Editor`。自定义 `GridBrushBase` 子类可实现 `Moozensoft.Oblique.Editor.IObliqueBrush`，保留自身的 Paint、Erase、Pick、BoxFill 和 FloodFill 等回调。

- `BoundsInt GetFootprint(Vector3Int cell)` 返回笔刷在逻辑网格内占据的范围，包含 Pivot 偏移。
- `IEnumerable<TileChangeData> GetPreview(Tilemap map, Vector3Int cell)` 返回预览瓦片、绝对格坐标、颜色和矩阵。该方法可在重绘时重复执行，不应写入地图或改变随机状态。

目标为启用 Oblique 的 Tilemap 时，包负责射线拾取和场景坐标换算。回调拿到的 cell 已经是逻辑格，切勿重复逆投影。移动选区使用地图快照，避免重新触发画笔的随机或程序化绘制。
