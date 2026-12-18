# 调色板与绘制

## 创建和取样

1. 在 Tile Palette 窗口展开调色板名称（例如 **Basic**），选择 **Create New Tile Palette**。将 **Grid** 设为 **Oblique**，填写名称，检查 **Cell Size** 和 **Skew**，点击 **Create** 选择保存目录。也可执行 **Assets → Create → 2D → Tile Palette → Oblique** 直接创建。
2. 在 Tile Palette 主窗口或 Scene 的 Tile Palette Clipboard 浮动面板中选择新资源。解锁后使用 Unity 原生矩形编辑功能整理素材。锁定后在投影视图中用滚轮缩放、中键平移，单击或拖选多个格子。拖选起点作为笔刷定位点。当前投影视图读取调色板第一个 Tilemap 的第 0 层。
3. 选中 Oblique 调色板后，执行 **GameObject → 2D Object → Tilemap → Oblique**，也可以从 Tile Palette 的 **Active Tilemap** 下拉菜单选择 **Create New Tilemap → Oblique**。两个入口共用参数检查。可以沿用现有网格、新建网格或取消。直接调用 Unity 内部创建函数不经过菜单保护。

若创建前已选中启用 Oblique 的 Grid 或其子物件，两个入口都会读取该网格的尺寸、间隙、轴序和剪切量。没有模板时默认 Cell Size 为 (1, 0.5, 1)，Skew 为 (0.25, 0)。Oblique 使用 Manual 尺寸，素材外框可以宽于逻辑格。名称无效或剪切使网格退化、翻转时，Create 按钮不可用。

新建窗口首次打开或从其他原生布局切回 Rectangle 时，默认格尺寸均为 (1, 1, 0)。六边形宽度 0.8659766 仅用于 Hexagon。临时切到 Oblique 再返回原布局，会恢复之前的尺寸模式、格尺寸和排序参数。点击 Cancel 或取消选择保存目录，当前调色板保持不变。保存成功后自动选中新调色板。

## 网格显示

场景 Grid 和 Palette Prefab 共用投影算法，各自保存 Cell Size、Cell Gap、Cell Swizzle 和 Skew。修改场景的 Skew 或切换 Active Tilemap 都不会改写 Palette。若要同时调整两边，请在对应的 Palette Prefab 中修改 Grid 参数，或选中已配置的场景 Grid 创建新调色板。

在 Scene 中选中 Oblique Grid 或其 Tilemap 即可查看斜网格。使用绘制工具时，网格跟随 Active Tilemap 和当前绘制层。可通过 Scene 的 Gizmos 总开关或其中的 Grid 选项隐藏网格。

锁定的 Oblique Palette 会在空白区域也显示斜网格，可用调色板工具栏的网格按钮切换。解锁后使用 Unity 原生矩形网格整理素材，重新锁定即可恢复斜投影取样。

## 在 Scene 中绘制

将 Active Tilemap 指向 Oblique 网格下的图层。使用标准 GridBrush 的绘制、擦除、矩形填充、取样、填充、框选和移动工具。移动从选区内按下，直接搬运已有瓦片及单格属性。Shift 绘制可擦除，Ctrl 配合左键取样，移动工具下 Ctrl 配合左键框选。Alt 保留给视图导航。切换到普通 Grid 时沿用内置逻辑。普通矩形 Palette 也能提供素材。

从 Project 拖入 Tile 资产时，先选中目标 Tilemap。按选中图层的 Transform 和当前 Z 层拾取，落笔支持撤销和重做。只选中 Oblique 网格时拒绝写入，以免误改其他图层。

Tile Anchor 按格尺寸确定，剪切只改变位置。选框与拾取使用目标图层的 Transform。以原生 Tile Palette 的当前层号构造拾取平面。多格笔刷使用自身 Pivot。Unity 6.6 中，受支持的工具只在斜投影重绘期间暂停原生矩形网格与笔刷回调。切换到普通网格或未接管的工具时保留原生绘制。

标准 GridBrush 使用 Flood Fill 时，悬停会用笔刷的第一个 Tile 预览填充区域。连通填充从光标所在格向上、下、左、右扩展。光标在地图范围外时，预览会把起点纳入计算，不会修改地图。关闭连续填充后，指向非空格会预览当前 Tilemap 各层中相同 Tile 的替换。标准 Tile 预览读取替换瓦片的颜色和变换。空笔刷指向非空格时，半透明红色表示将擦除的范围。点击后由 Unity 执行填充。

矩形填充按笔刷重复铺设预览，移动预览使用源瓦片。场景按纹理分批绘制预览。框选、移动、标准笔刷、矩形填充或 Flood Fill 的计算范围超过 16,384 格时，场景会提示局部预览，最多计算光标附近 128×128 格。连通路径超出窗口后不会继续追踪，落笔仍按完整范围执行。

## 已知边界

原生重绘适配只在 Unity 6000.6 下启用，若无法识别内置回调则保留原生显示并提示。动画帧与 Extras 画笔见[兼容范围](compatibility.md)。使用 TilemapCollider2D 时，碰撞轮廓仍按原生布局生成。
