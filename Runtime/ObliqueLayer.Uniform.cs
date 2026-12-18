using System.Collections.Generic;
using UnityEngine;

namespace Moozensoft.Oblique
{
    internal sealed partial class ObliqueLayer
    {
        // 大片相同的静态地砖只需保存占用信息。出现异图、单格着色或变换时退回通用路径。
        private sealed class UniformBlock
        {
            public readonly Sprite Sprite;
            public readonly Geometry Data;
            public readonly bool[] Filled;
            public int Count;

            public UniformBlock(Sprite sprite, Geometry data, int capacity)
            {
                Sprite = sprite;
                Data = data;
                Filled = new bool[capacity];
            }

            public void Set(int index, bool occupied)
            {
                if (Filled[index] == occupied)
                    return;
                Filled[index] = occupied;
                Count += occupied ? 1 : -1;
            }
        }

        private readonly Dictionary<Vector3Int, UniformBlock> uniform = new();

        private int Slot(Vector3Int key, Vector3Int cell)
        {
            int x = cell.x - key.x * chunkSize.x;
            int y = cell.y - key.y * chunkSize.y;
            return (TopFirst ? chunkSize.y - 1 - y : y) * chunkSize.x + (LeftFirst ? x : chunkSize.x - 1 - x);
        }

        private void UpdateUniform(Vector3Int cell)
        {
            if (uniform.Count == 0)
                return;
            var key = BlockKey(cell);
            if (!uniform.TryGetValue(key, out var block))
                return;
            var sprite = map.GetSprite(cell);
            if (map.GetAnimationFrameCount(cell) > 0 || (sprite && (sprite != block.Sprite ||
                !map.GetColor(cell).Equals(Color.white) || !map.GetTransformMatrix(cell).isIdentity)))
            {
                uniform.Remove(key);
                return;
            }
            block.Set(Slot(key, cell), sprite);
            if (block.Count == 0)
                uniform.Remove(key);
        }

        private void RefreshUniform(UniformBlock block, Mesh mesh, Vector3Int origin)
        {
            var data = block.Data;
            bool topology = mesh.vertexCount != data.Points.Length * block.Count;
            vertices.Clear();
            if (topology)
            {
                uv.Clear();
                colors.Clear();
                triangles.Clear();
            }
            var row = Center(origin + new Vector3Int(LeftFirst ? 0 : chunkSize.x - 1, TopFirst ? chunkSize.y - 1 : 0, 0));
            var dx = LeftFirst ? stepX : -stepX;
            var dy = TopFirst ? -stepY : stepY;
            for (int y = 0, slot = 0; y < chunkSize.y; y++)
            {
                var start = row + dy * y;
                for (int x = 0; x < chunkSize.x; x++, slot++)
                {
                    if (!block.Filled[slot])
                        continue;
                    var center = start + dx * x;
                    if (topology)
                    {
                        foreach (var index in data.Indices)
                            triangles.Add(vertices.Count + index);
                        uv.AddRange(data.UV);
                        for (int i = 0; i < data.Points.Length; i++)
                            colors.Add(color);
                    }
                    foreach (var point in data.Points)
                        vertices.Add(center + (Vector3)point);
                }
            }
            if (topology)
                mesh.Clear();
            mesh.SetVertices(vertices);
            if (!topology)
                mesh.RecalculateBounds();
            if (topology)
            {
                mesh.SetColors(colors);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
            }
        }
    }
}
