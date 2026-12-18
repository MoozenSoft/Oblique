using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique.Editor
{
    /// <summary>自定义 GridBrushBase 可实现此接口，让 Oblique 负责拾取和预览。</summary>
    public interface IObliqueBrush
    {
        /// <summary>返回包含笔刷定位偏移的逻辑格范围。</summary>
        BoundsInt GetFootprint(Vector3Int cell);

        /// <summary>返回带绝对格坐标的预览数据，不写入地图。</summary>
        IEnumerable<TileChangeData> GetPreview(Tilemap map, Vector3Int cell);
    }
}
