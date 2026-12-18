# Oblique for Unity Tilemap

在 Unity 的 Grid Inspector 中选择 **Cell Layout → Oblique**，就能用 Tile Palette 沿平行四边形网格绘制地图。Tilemap 仍保存整数格、Tile 引用、颜色和单格变换。Oblique 移动瓦片锚点，保留 Sprite 的原始轮廓，适合斜铺地面和直立的树木、路标。

| 项目 | 0.1.0 |
| --- | --- |
| 包名 | `com.moozensoft.oblique` |
| Unity | 6000.6，验证版本 6000.6.12f1 |
| 基础依赖 | Tilemap 模块和 2D Tilemap Editor，由包清单声明 |
| 可选扩展 | 2D Tilemap Extras，已验证 9.0.1 |
| 许可 | [MIT](LICENSE) |

## 安装方式

以下两种方式任选其一，无需重复安装。

### 1. 克隆源码到 Packages 或 LocalPackages

在 Unity 项目根目录下执行以下两条克隆命令中的一条。`Packages` 和 `LocalPackages` 是同级目录。若远端默认分支尚未包含 `package.json`，请将命令中的 Git 地址替换为完整的本地 Oblique 仓库路径，或使用方式 2。

两种源码安装方式都可以在 Unity 的 Project 窗口展开 **Packages → Oblique for Unity Tilemap → Samples → Basic**，直接打开 `Basic.unity`。

#### A. Packages（内嵌包）

```sh
git clone https://github.com/MoozenSoft/Oblique.git Packages/com.moozensoft.oblique
```

Unity 会自动识别 `Packages/com.moozensoft.oblique/package.json`，无需在 `Packages/manifest.json` 中添加依赖。

#### B. LocalPackages（本地包）

```sh
git clone https://github.com/MoozenSoft/Oblique.git LocalPackages/Oblique
```

在 `Packages/manifest.json` 的 `dependencies` 中添加 Oblique 条目，保留其他依赖。路径相对于 `Packages/`，因此需要用 `../` 返回项目根目录。

```json
{
  "dependencies": {
    "com.moozensoft.oblique": "file:../LocalPackages/Oblique"
  }
}
```

### 2. 安装 com.moozensoft.oblique-0.1.0.tgz

1. 在 Unity 中打开 **Package Manager** 窗口。
2. 点击 **+ → Install package from tarball**，选择 `com.moozensoft.oblique-0.1.0.tgz`，无需解压。
3. 如需试用样例，选中 **Oblique for Unity Tilemap**，在 **Samples** 中点击 **Basic** 旁的 **Import**。打开 `Assets/Samples/Oblique for Unity Tilemap/0.1.0/Basic/Basic.unity`。

## 试画 Basic 样例

1. 确认场景中有九块地砖，右侧有一根竖直标记。
2. 打开 **Window → 2D → Tile Palette**，选择 **Basic**，保持调色板锁定。将 **Active Tilemap** 设为 **Marker**，取调色板第二格的标记。
3. 用 **Paint** 点击中央空格，确认新标记的底端落在目标格中心。撤销后，应只剩右侧的原始标记。**Flood Fill** 会预览并填充一片区域，逐格绘制请使用 **Paint**。

## 接入自己的地图

在已有 Rectangular Tilemap 的父 Grid 上选择 **Oblique**，设置 `Skew X` 和 `Skew Y`。下属图层自动使用投影显示，无需逐层添加组件。切回 **Rectangle** 可恢复原生显示和工具，重新选择 **Oblique** 会沿用原剪切值。

- Scene 与 Palette 分别保存网格参数。更改场景的 Skew 不会改写共享调色板。
- 用 `ObliqueGrid` 做投影坐标转换，用原生 `Tilemap` 读写瓦片。原生 `TilemapCollider2D` 仍按矩形布局生成碰撞轮廓。
- 常规地面优先使用 **Chunk**。需要按脚点与角色交错遮挡的图层可用 **Individual**，并将竖直物件的 Sprite Pivot 放在底部。

## 文档

- [快速入门与包内测试](Documentation~/getting-started.md)
- [网格坐标、锚点与取整规则](Documentation~/coordinate-system.md)
- [调色板、绘制工具与预览范围](Documentation~/tile-palette.md)
- [脚本 API 与自定义画笔](Documentation~/scripting-api.md)
- [兼容范围、已知限制与性能记录](Documentation~/compatibility.md)
- [变更记录](CHANGELOG.md)
