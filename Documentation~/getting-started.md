# 快速入门

Oblique 0.1.0 面向 Unity 6000.6。先选择一种安装方式，再用 Basic 样例检查网格、取样和落笔。基础绘制无需安装 2D Tilemap Extras 或 Test Framework。

## 安装与打开 Basic

| 安装方式 | Package Manager 操作 | 样例位置 |
| --- | --- | --- |
| UPM 归档 | 用 **Install package from tarball** 选择 `com.moozensoft.oblique-0.1.0.tgz`，在 **Oblique for Unity Tilemap → Samples** 中导入 **Basic** | `Assets/Samples/Oblique for Unity Tilemap/0.1.0/Basic/Basic.unity` |
| 本地源码 | 用 **Install package from disk** 选择 Oblique 仓库根目录下的 `package.json` | `Packages/com.moozensoft.oblique/Samples/Basic/Basic.unity` |

同一工程只安装一份 Oblique。打包时会将源码中的 `Samples/` 转为 `Samples~/`，并在归档清单中添加 Basic 的导入信息。直接从源码安装时，在 Project 的 Packages 下打开样例即可。要保留自己的试画结果，请将场景另存到 Assets，避免修改源码中的样例。重新导入归档样例前请先备份已有改动。

## 试画第一格

1. 打开 Basic 场景，选中 **Grid**。Scene 中应能看到九块斜砖和右侧的竖直标记。若看不到网格，检查 Scene 的 **Gizmos** 总开关及其中的 **Grid** 选项。
2. 打开 **Window → 2D → Tile Palette**，选择 **Basic**。保持调色板锁定，使用默认 Grid Brush，将 **Active Tilemap** 设为 **Marker**，绘制层设为 0。
3. 取第二格的 Marker，用 **Paint** 在中央地砖上单击。Marker 层原本只在 `(1, 0, 0)` 有标记，现在 `(0, 0, 0)` 也应出现标记。撤销后应只剩右侧的标记。
4. 选中 Grid，将 **Cell Layout** 切到 **Rectangle**，再切回 **Oblique**。确认瓦片仍在原来的逻辑格，原有 Skew 设置得到保留。

## 从空地图开始

创建 Rectangular Tilemap，在父 Grid 的 Inspector 中将 **Cell Layout** 设为 **Oblique**。用以下参数匹配 Basic 的 Ground 素材。

| 设置 | Basic 的值 |
| --- | --- |
| Grid / Cell Size | `(1, 0.5, 1)` |
| Grid / Cell Gap | `(0, 0, 0)` |
| Grid / Cell Swizzle | `XYZ` |
| Grid / Skew X、Skew Y | `0.25`、`0` |
| Tilemap / Tile Anchor | `(0.5, 0.5, 0)` |

在 Basic 调色板取第一格 Ground，选择新建的 Tilemap 作为目标，连续绘制两行。每上一行向右移动 0.25 个局部单位。以 64 PPU 计算，逻辑格宽 64 像素，行偏移 16 像素，斜砖外框宽 80 像素。用 64 像素确定逻辑格宽。修改 Skew 后，应使用轮廓匹配的新地砖。

若要复用已有 Oblique Grid 的参数，选中它，在 Tile Palette 窗口展开调色板名称（例如 **Basic**），选择 **Create New Tile Palette → Grid → Oblique**。也可执行 **Assets → Create → 2D → Tile Palette → Oblique**。新调色板创建时复制参数，后续独立保存。详见[调色板与绘制](tile-palette.md)。

Basic 使用无需灯光的材质。若希望地砖响应 2D 灯光，可在使用 URP 2D Renderer 的工程中为 Tilemap Renderer 指定 Sprite-Lit-Default 材质。

## 可选的包内测试

只在需要运行包内测试时安装 Unity Test Framework，验证版本为 1.8.0。在消费工程 `Packages/manifest.json` 的顶层 `testables` 数组中加入 `com.moozensoft.oblique`，保留其他现有条目。使用归档时先导入 Basic。运行前关闭样例场景，避免临时笔触影响结果。

在 Test Runner 中按需运行以下程序集。

| 配置 | EditMode | PlayMode |
| --- | --- | --- |
| 基础包 | `Moozensoft.Oblique.Tests.EditMode` | `Moozensoft.Oblique.Tests.PlayMode` |
| 安装兼容版本的 Extras 后新增 | `Moozensoft.Oblique.Extras.Tests.EditMode` | `Moozensoft.Oblique.Extras.Tests.PlayMode` |

更多信息见[坐标约定](coordinate-system.md)、[脚本 API](scripting-api.md)和[兼容范围](compatibility.md)。
