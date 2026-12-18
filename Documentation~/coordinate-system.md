# 网格坐标与锚点

在单个 Grid 的 Inspector 中选择 Oblique，设置 Skew X 和 Skew Y。Grid 仍序列化为 Rectangle，ObliqueGrid 组件负责转换。切回 Rectangle 会停用组件并保留剪切值。多选包含已启用 Oblique 的网格时，逐个编辑以免跳过校验。

## 选用接口

| 用途 | ObliqueGrid 接口 |
| --- | --- |
| 格子原点与世界坐标 | `CellToWorld`、`WorldToCell` |
| 局部坐标与整数格 | `CellToLocal`、`LocalToCell` |
| 连续格坐标与局部位置 | `CellToLocalInterpolated`、`LocalToCellInterpolated` |
| Grid 几何中心 | `GetCellCenterLocal`、`GetCellCenterWorld` |
| 某个子 Tilemap 的图像锚点 | `AnchorToWorld(map, cell)` |
| 读取与修改状态 | `IsOblique`、`Skew`、`TrySetSkew(value)` |

横向每走一格，平面位置增加 (步长 X, Skew Y)。纵向每走一格，增加 (Skew X, 步长 Y)。步长等于格尺寸加间隙。所有数值使用局部单位。轴序在剪切之后生效，Z 保留层号。Z 步长为 0 时无法区分重合的层，逆转换使用第 0 层。

例如尺寸 (1, 0.5, 2)、间隙 (0.25, -0.125, 0.5)，则步长为 (1.25, 0.375, 2.5)。投影前第 0 格的几何中心为 (0.5, 0.25, 1)。锚点 (0.25, 0.75, 0.5) 的格内偏移是 (0.25, 0.375, 1)，按步长换成连续格坐标再投影。负间隙会让图像重叠，锚点可能恰好落在相邻逻辑格。

无剪切时沿用原生矩形转换。非零剪切时按逆投影坐标向下取整。只有候选格边正投影后与输入点逐分量相等，才修正浮点往返误差。世界坐标另对整格角点做相同检查。单精度已无法区分的重合点仍按格边处理。

改变剪切前检查 `TrySetSkew` 的返回值。若其他脚本直接写入导致步长或行列式失效，组件继续用上次有效的尺寸与投影计算，原生 Grid 仍保留外部写入的值。恢复合法尺寸后下一次转换自动更新。快照只驻留内存，若加载时没有有效配置则退回原生转换。

## 当前范围

六种轴序已验证坐标转换和指定层射线拾取。停用网格 GameObject 后仍可预计算投影坐标，显式禁用 ObliqueGrid 组件时转换回退到内置布局。静态瓦片渲染与编辑操作见[调色板与绘制](tile-palette.md)。Tilemap 的 Orientation 仍需与预期图像平面配套设置。
