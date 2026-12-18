using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Moozensoft.Oblique.Editor;
using UnityEditor;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Tilemaps;

[assembly: InternalsVisibleTo("Moozensoft.Oblique.Extras.Tests.EditMode")]

namespace Moozensoft.Oblique.Editor.Extras
{
    [InitializeOnLoad]
    internal static class ExtrasBrushes
    {
        private static int seed;

        static ExtrasBrushes()
        {
            ObliquePaintTool.PreviewItems = Preview;
            ObliquePaintTool.PaintOverride = TryPaint;
            ObliquePaintTool.PreviewSprite = SpriteFor;
        }

        private static Sprite SpriteFor(TileBase value)
        {
            if (value is RuleOverrideTile replacement)
                value = replacement.m_InstanceTile;
            if (value is RuleTile rule)
                return rule.m_DefaultSprite;
            if (value is AnimatedTile animation && animation.m_AnimatedSprites is { Length: > 0 } frames)
                return frames[Mathf.Clamp(animation.m_AnimationStartFrame - 1, 0, frames.Length - 1)];
            return null;
        }

        internal static IEnumerable<TileChangeData> Preview(GridBrush brush, Vector3Int position)
        {
            if (brush is RandomBrush random && random.randomTileChangeDataSets is { Length: > 0 })
                return RandomItems(random, position);
            if (brush is LineBrush line && line.lineStartActive)
                return LineBrush.GetPointsOnLine((Vector2Int)line.lineStart, (Vector2Int)position, line.fillGaps)
                    .SelectMany(p => ObliquePaintTool.DefaultItems(brush, new Vector3Int(p.x, p.y, position.z)));
            return ObliquePaintTool.DefaultItems(brush, position);
        }

        private static IEnumerable<TileChangeData> RandomItems(RandomBrush brush, Vector3Int position)
        {
            var sets = brush.randomTileChangeDataSets;
            var min = position - brush.pivot;
            var size = brush.randomTileSetSize;
            if (size.x < 1 || size.y < 1 || size.z < 1)
                yield break;
            // 同一次预览与落笔使用相同的空间种子，不改变游戏的全局随机状态。
            var random = new System.Random(seed ^ position.GetHashCode());
            for (int z = 0; z < brush.size.z; z += size.z)
            for (int y = 0; y < brush.size.y; y += size.y)
            for (int x = 0; x < brush.size.x; x += size.x)
            {
                var changes = sets[random.Next(sets.Length)].randomTileChangeData;
                var bounds = new BoundsInt(min + new Vector3Int(x, y, z), size);
                int i = 0;
                foreach (var cell in bounds.allPositionsWithin)
                {
                    if (changes == null || i >= changes.Length)
                        break;
                    var item = changes[i++];
                    item.position = cell;
                    yield return item;
                }
            }
        }

        internal static bool TryPaint(GridBrush brush, Tilemap map, Vector3Int position)
        {
            if (brush is LineBrush)
            {
                if (Event.current == null || Event.current.type == EventType.MouseDown)
                    brush.Paint(map, map.gameObject, position);
                return true;
            }
            if (!(brush is RandomBrush random) || random.randomTileChangeDataSets == null ||
                random.randomTileChangeDataSets.Length == 0)
                return false;
            map.SetTiles(RandomItems(random, position).ToArray(), false);
            seed++;
            return true;
        }
    }
}
