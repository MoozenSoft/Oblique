using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Moozensoft.Oblique.Editor
{
    // 预览只提交给当前 Scene 相机，不把临时物件写进层级或 Game 视图。
    internal sealed class ObliquePreview : IDisposable
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector2> uv = new();
        private readonly List<Color> colors = new();
        private readonly List<int> indices = new();
        private readonly Dictionary<Sprite, (Vector2[] points, Vector2[] uv, ushort[] indices)> shapes = new();
        private Material material;
        private Mesh mesh;
        private Texture texture;
        private readonly Plane[] planes = new Plane[6];
        private bool cull;
        internal int VertexCount => vertices.Count;

        public void Begin(Camera camera)
        {
            Reset();
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            cull = true;
        }

        public void Append(Sprite sprite, Matrix4x4 matrix, Color tint)
        {
            if (!sprite || !sprite.texture)
                return;
            if (cull)
            {
                var bounds = sprite.bounds;
                var x = matrix.MultiplyVector(Vector3.right * bounds.extents.x);
                var y = matrix.MultiplyVector(Vector3.up * bounds.extents.y);
                var extents = Vector3.Max(x, -x) + Vector3.Max(y, -y);
                if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(matrix.MultiplyPoint3x4(bounds.center), 2 * extents)))
                    return;
            }
            if (texture != sprite.texture || vertices.Count >= 60000)
                Flush();
            texture = sprite.texture;
            if (!shapes.TryGetValue(sprite, out var shape))
                shapes[sprite] = shape = (sprite.vertices, sprite.uv, sprite.triangles);
            int offset = vertices.Count;
            foreach (var point in shape.points)
            {
                vertices.Add(matrix.MultiplyPoint3x4(point));
                colors.Add(tint);
            }
            uv.AddRange(shape.uv);
            foreach (var index in shape.indices)
                indices.Add(offset + index);
        }

        public void AppendErase(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (texture != Texture2D.whiteTexture || vertices.Count >= 60000)
                Flush();
            texture = Texture2D.whiteTexture;
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int i = 0; i < 4; i++)
            {
                colors.Add(new Color(1, .12f, .08f, .45f));
                uv.Add(Vector2.zero);
            }
            indices.Add(start);
            indices.Add(start + 1);
            indices.Add(start + 2);
            indices.Add(start);
            indices.Add(start + 2);
            indices.Add(start + 3);
        }

        public void Flush()
        {
            if (vertices.Count == 0)
                return;
            if (!mesh)
            {
                mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
                mesh.MarkDynamic();
                material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            material.mainTexture = texture;
            if (material.SetPass(0))
                Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
            Reset();
        }

        private void Reset()
        {
            vertices.Clear();
            uv.Clear();
            colors.Clear();
            indices.Clear();
        }

        public void End()
        {
            Flush();
            shapes.Clear();
            cull = false;
        }

        public void Dispose()
        {
            Reset();
            shapes.Clear();
            if (mesh)
                UnityEngine.Object.DestroyImmediate(mesh);
            if (material)
                UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
