# 变更记录

## 0.1.0 · 待发布

首个版本面向 Unity 6000.6。安装和验证步骤见[快速入门](Documentation~/getting-started.md)。

### 网格与地图数据

- 在 Grid Inspector 中增加 Oblique 布局，支持双轴剪切、六种 Cell Swizzle、Cell Gap、多 Z 层、连续坐标转换与整数格拾取。
- 在 Rectangle 与 Oblique 之间切换时保留原生 Tilemap 数据。支持直接使用 Tilemap API 修改瓦片、颜色和单格矩阵。

### 编辑器

- 支持 Oblique Palette、浮动剪贴板和 Prefab Stage。可从调色板创建图层，复用已有 Grid 时检查布局参数。
- 支持绘制、擦除、矩形填充、连通填充、取样、框选和移动。提供区域预览、空笔刷擦除提示、撤销与重做。
- 提供 `IObliqueBrush` 接口。安装兼容版本的 2D Tilemap Extras 后，可使用 LineBrush、RandomBrush 和 GameObjectBrush，并可手动接管已有矩形网格物件。

### 运行时与样例

- 提供 Chunk 分块渲染和 Individual 逐格显示，支持 Sprite Atlas、Sprite Mask、材质、颜色、单格变换及脚点排序。
- 支持原生 Tile 关联物件随网格重投影。安装 Extras 后可使用 RuleTile 系列和 AnimatedTile。
- 提供自带地砖与竖直标记的 Basic 样例、脚本示例及 EditMode 和 PlayMode 测试。

### 已知限制

原生碰撞轮廓仍使用矩形布局。大范围笔刷使用局部预览，实际写入按完整范围执行。Android 大地图压力测试出现过帧间隔波动。适用条件和实测结果见[兼容范围](Documentation~/compatibility.md)。
