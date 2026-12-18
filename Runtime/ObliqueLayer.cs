using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.Rendering;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Moozensoft.Oblique
{
    internal sealed partial class ObliqueLayer : IDisposable
    {
        private Vector3Int chunkSize;
        // 换父级后新网格可能先刷新，必须先释放旧网格对源渲染器的接管。
        private static readonly Dictionary<Tilemap, ObliqueLayer> Owners = new();
        public bool Disposed { get; private set; }
        private readonly ObliqueGrid layout;
        private readonly Tilemap map;
        private bool hidden;
        private readonly Dictionary<Vector3Int, List<Batch>> blocks = new();
        private readonly Dictionary<Vector3Int, (Vector3Int cell, Geometry geometry)[]> mixed = new();
        private readonly HashSet<Vector3Int> changedBlocks = new();
        private readonly HashSet<Vector3Int> dirty = new();
        private readonly Dictionary<Vector3Int, Sprite> animated = new();
        private readonly Dictionary<Vector3Int, (Transform target, Vector3 offset)> instances = new();
        private readonly HashSet<Vector3Int> changedInstances = new();
        private readonly List<(Vector3Int cell, Sprite sprite)> cells = new();
        private readonly Dictionary<Sprite, Geometry> geometry = new();
        private readonly Dictionary<Vector3Int, HashSet<Sprite>> blockSprites = new();
        private readonly HashSet<Sprite> unused = new();
        private readonly List<Vector3Int> sortedKeys = new();
        private SortingGroup group;
        private readonly Dictionary<Vector3Int, SortingGroup> subgroups = new();
        private bool sortDirty;
        private SpriteMaskInteraction mask;
        private Vector3 originPoint, stepX, stepY, stepZ;

        // Unity 的 Sprite 数组访问器每次都返回副本。图集重绑时清空缓存。
        private sealed class Geometry
        {
            public int Blocks;
            public readonly Vector2[] Points, UV;
            public readonly ushort[] Indices;
            public readonly Texture Texture;
            public Geometry(Sprite sprite)
            {
                Points = sprite.vertices;
                UV = sprite.uv;
                Indices = sprite.triangles;
                Texture = sprite.texture;
            }

            public bool Matches(Sprite sprite)
            {
                if (!sprite || Texture != sprite.texture || sprite.GetVertexCount() != Points.Length)
                    return false;
                var positions = sprite.GetVertexAttribute<Vector3>(VertexAttribute.Position);
                var indices = sprite.GetIndices();
                if (indices.Length != Indices.Length)
                    return false;
                for (int i = 0; i < Points.Length; i++)
                    if (!Points[i].Equals((Vector2)positions[i]))
                        return false;
                for (int i = 0; i < indices.Length; i++)
                    if (Indices[i] != indices[i])
                        return false;
                return true;
            }
        }
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector2> uv = new();
        private readonly List<Color> colors = new();
        private readonly List<int> triangles = new();
        private readonly MaterialPropertyBlock properties = new();
        private Matrix4x4 orientation;
        private Vector3 anchor;
        private Color color;
        private Material material;
        private TilemapRenderer.SortOrder order;
        private bool individual, visible, layerActive, rebuild = true;
        private int sortingLayer, sortingOrder, objectLayer;
        private uint renderingLayers;
        private TilemapRenderer Source { get; set; }

        public ObliqueLayer(ObliqueGrid layout, Tilemap map)
        {
            this.layout = layout;
            this.map = map;
            if (Owners.TryGetValue(map, out var previous))
                previous.Dispose();
            Owners[map] = this;
        }

        public void Invalidate() => rebuild = true;

        public void Reproject()
        {
            foreach (var key in blocks.Keys)
                dirty.Add(key);
            foreach (var pair in instances)
            {
                if (pair.Value.target)
                    pair.Value.target.localPosition -= pair.Value.offset;
                changedInstances.Add(pair.Key);
            }
            instances.Clear();
        }

        public void Dirty(Vector3Int cell)
        {
            changedInstances.Add(cell);
            DirtyDisplay(cell);
        }

        private Vector3Int BlockKey(Vector3Int cell)
        {
            // 与原生分块边界保持一致，负坐标须向下整除。
            static int Block(int n, int step) => n / step - (n % step < 0 ? 1 : 0);
            return individual ? cell : new Vector3Int(Block(cell.x, chunkSize.x), Block(cell.y, chunkSize.y), cell.z);
        }

        private void DirtyDisplay(Vector3Int cell)
        {
            if (!rebuild && visible)
            {
                var key = BlockKey(cell);
                if (mixed.ContainsKey(key))
                    changedBlocks.Add(key);
                dirty.Add(key);
            }
        }

        public void Refresh()
        {
            // 关联物件属于 Tilemap。只有显示精灵需要渲染器，运行时也允许增删该组件。
            if (!Source)
            {
                bool removed = !ReferenceEquals(Source, null);
                map.TryGetComponent<TilemapRenderer>(out var source);
                Source = source;
                if (removed || Source)
                    rebuild = true;
                if (!Source)
                {
                    visible = false;
                    if (rebuild || anchor != map.tileAnchor || layerActive != map.isActiveAndEnabled)
                    {
                        rebuild = false;
                        anchor = map.tileAnchor;
                        Clear();
                        ScanCells();
                    }
                    RefreshInstances();
                    return;
                }
                hidden = Source.forceRenderingOff;
            }
            bool single = Source.mode == TilemapRenderer.Mode.Individual;
            bool active = Source.enabled && map.isActiveAndEnabled && !hidden && Source.sharedMaterial;
            if (layerActive != map.isActiveAndEnabled || chunkSize != Source.chunkSize || mask != Source.maskInteraction || single != individual || visible != active || anchor != map.tileAnchor ||
                orientation != map.orientationMatrix || color != map.color || material != Source.sharedMaterial ||
                order != Source.sortOrder || sortingLayer != Source.sortingLayerID ||
                sortingOrder != Source.sortingOrder || objectLayer != map.gameObject.layer)
                rebuild = true;

            if (rebuild)
            {
                chunkSize = Source.chunkSize;
                rebuild = false;
                mask = Source.maskInteraction;
                individual = single;
                visible = active;
                anchor = map.tileAnchor;
                orientation = map.orientationMatrix;
                material = Source.sharedMaterial;
                color = map.color;
                order = Source.sortOrder;
                sortingLayer = Source.sortingLayerID;
                sortingOrder = Source.sortingOrder;
                objectLayer = map.gameObject.layer;
                Clear();
                if (visible && !individual)
                {
                    var root = new GameObject("Oblique Chunks") { hideFlags = HideFlags.HideAndDontSave, layer = objectLayer };
                    root.transform.SetParent(map.transform, false);
                    group = root.AddComponent<SortingGroup>();
                    group.sortingLayerID = sortingLayer;
                    group.sortingOrder = sortingOrder;
                }
                ScanCells();
            }

            if (renderingLayers != Source.renderingLayerMask)
            {
                renderingLayers = Source.renderingLayerMask;
                foreach (var list in blocks.Values)
                    foreach (var batch in list)
                        batch.Renderer.renderingLayerMask = renderingLayers;
            }

            RefreshInstances();

            if (visible)
            {
                CheckGeometry();
                foreach (var pair in animated)
                {
                    var cell = pair.Key;
                    if (map.GetAnimationFrameCount(cell) == 0)
                    {
                        DirtyDisplay(cell);
                        continue;
                    }
                    // 隐藏原生 Renderer 后时钟仍走，但可见帧可能停留在上次剔除前。
                    // 用原生时间重新采样，沿用 Tilemap 的帧率、速度与循环标志。
                    SampleAnimation(cell);
                    if (map.GetSprite(cell) != pair.Value)
                        DirtyDisplay(cell);
                }
                if (dirty.Count > 0)
                {
                    // 投影是仿射变换，同一层只需一次计算原点和基向量。
                    originPoint = layout.AnchorToLocal(map, Vector3Int.zero);
                    stepX = layout.CellToLocal(Vector3Int.right);
                    stepY = layout.CellToLocal(Vector3Int.up);
                    stepZ = layout.CellToLocal(Vector3Int.forward);
                    foreach (var key in dirty)
                        Build(key);
                    foreach (var sprite in unused)
                        geometry.Remove(sprite);
                    unused.Clear();
                    if (sortDirty && group)
                        SortBatches();
                }
            }
            dirty.Clear();
            changedBlocks.Clear();
            Source.forceRenderingOff = hidden || visible;
        }

        private void ScanCells()
        {
            layerActive = map.isActiveAndEnabled;
            if (!layerActive)
                return;
            var bounds = map.cellBounds;
            int count = map.GetTilesRangeCount(bounds.min, bounds.max - Vector3Int.one);
            if (count == 0)
                return;
            var positions = new Vector3Int[count];
            int used = map.GetTilesRangeNonAlloc(bounds.min, bounds.max - Vector3Int.one, positions, new TileBase[count]);
            for (int i = 0; i < used; i++)
                Dirty(positions[i]);
        }

        private void RefreshInstances()
        {
            foreach (var cell in changedInstances)
            {
                UpdateInstance(cell);
                UpdateUniform(cell);
            }
            changedInstances.Clear();
        }

        private void CheckGeometry()
        {
            // OverrideGeometry 不更换 Sprite 或纹理引用，RefreshTile 也未必触发格变更事件。
            foreach (var pair in geometry)
            {
                if (pair.Value.Matches(pair.Key))
                    continue;
                geometry.Clear();
                blockSprites.Clear();
                uniform.Clear();
                mixed.Clear();
                foreach (var key in blocks.Keys)
                    dirty.Add(key);
                break;
            }
        }

        private void SampleAnimation(Vector3Int cell)
        {
            if (map.GetAnimationFrame(cell) < 0 ||
                (map.GetTileAnimationFlags(cell) & TileAnimationFlags.PauseAnimation) == 0)
                map.SetAnimationTime(cell, map.GetAnimationTime(cell));
        }

        private bool LeftFirst => order == TilemapRenderer.SortOrder.TopLeft || order == TilemapRenderer.SortOrder.BottomLeft;
        private bool TopFirst => order == TilemapRenderer.SortOrder.TopLeft || order == TilemapRenderer.SortOrder.TopRight;

        private void SortBatches()
        {
            sortedKeys.Clear();
            sortedKeys.AddRange(blocks.Keys);
            sortedKeys.Sort((a, b) =>
            {
                if (a.z != b.z) return a.z.CompareTo(b.z);
                if (a.y != b.y) return TopFirst ? b.y.CompareTo(a.y) : a.y.CompareTo(b.y);
                return LeftFirst ? a.x.CompareTo(b.x) : b.x.CompareTo(a.x);
            });
            // 分组对外沿用源图层顺序，组内按块和纹理段顺序排列。
            int rank = Mathf.Min(sortingOrder, short.MaxValue - sortedKeys.Count + 1);
            foreach (var key in sortedKeys)
            {
                var batches = blocks[key];
                if (subgroups.TryGetValue(key, out var subgroup))
                {
                    subgroup.sortingOrder = Mathf.Clamp(rank++, short.MinValue, short.MaxValue);
                    int first = Mathf.Min(sortingOrder, short.MaxValue - batches.Count + 1);
                    for (int i = 0; i < batches.Count; i++)
                        batches[i].Renderer.sortingOrder = first + i;
                }
                else
                    batches[0].Renderer.sortingOrder = Mathf.Clamp(rank++, short.MinValue, short.MaxValue);
            }
            sortDirty = false;
        }

        private Vector3 Center(Vector3Int cell) => originPoint + stepX * cell.x + stepY * cell.y + stepZ * cell.z;

        private void Build(Vector3Int key)
        {
            int width = individual ? 1 : chunkSize.x;
            int height = individual ? 1 : chunkSize.y;
            var origin = new Vector3Int(key.x * width, key.y * height, key.z);
            if (uniform.TryGetValue(key, out var block))
            {
                RefreshUniform(block, blocks[key][0].Mesh, origin);
                return;
            }
            if (mixed.TryGetValue(key, out var snapshot) && !changedBlocks.Contains(key))
            {
                // 纯布局变化保留各纹理段的 UV、索引和排序。数据变更时已在 DirtyDisplay 失效。
                int cursor = 0;
                foreach (var run in blocks[key])
                {
                    vertices.Clear();
                    int vertexCount = run.Mesh.vertexCount;
                    while (vertices.Count < vertexCount)
                    {
                        var item = snapshot[cursor++];
                        var center = Center(item.cell);
                        foreach (var point in item.geometry.Points)
                            vertices.Add(center + (Vector3)point);
                    }
                    run.Mesh.SetVertices(vertices);
                    run.Mesh.RecalculateBounds();
                }
                return;
            }
            bool canCache = !individual && mask == SpriteMaskInteraction.None && orientation.isIdentity;
            cells.Clear();
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var cell = origin + new Vector3Int(LeftFirst ? x : width - 1 - x, TopFirst ? height - 1 - y : y, 0);
                bool hasAnimation = map.GetAnimationFrameCount(cell) > 0;
                // 第一次绘制时原生帧索引可能仍为 -1，此时 GetSprite 返回静态后备图。
                if (hasAnimation && map.GetAnimationFrame(cell) < 0)
                    SampleAnimation(cell);
                var sprite = map.GetSprite(cell);
                canCache &= !hasAnimation;
                if (hasAnimation)
                    animated[cell] = sprite;
                else
                    animated.Remove(cell);
                if (sprite)
                    cells.Add((cell, sprite));
            }

            if (!blocks.TryGetValue(key, out var batches))
            {
                if (cells.Count == 0)
                    return;
                batches = new List<Batch>();
                blocks.Add(key, batches);
            }

            // 只合并相邻的同纹理绘制项，避免透明瓦片被按纹理重排。
            int index = 0;
            for (int i = 0; i < cells.Count;)
            {
                var sprite = cells[i].sprite;
                if (index == batches.Count)
                {
                    var parent = group ? group.transform : map.transform;
                    if (group && index > 0)
                    {
                        // 多材质或逐格遮罩使用块内排序，避免图层顺序接近上限时饱和。
                        if (!subgroups.TryGetValue(key, out var subgroup))
                        {
                            var child = new GameObject("Oblique Block") { hideFlags = HideFlags.HideAndDontSave, layer = objectLayer };
                            child.transform.SetParent(parent, false);
                            subgroup = child.AddComponent<SortingGroup>();
                            subgroup.sortingLayerID = sortingLayer;
                            subgroups.Add(key, subgroup);
                            batches[0].Root.SetParent(child.transform, false);
                        }
                        parent = subgroup.transform;
                    }
                    batches.Add(new Batch(parent, objectLayer, mask, individual));
                    sortDirty = true;
                }
                var batch = batches[index++];
                var renderer = batch.Renderer;
                renderer.sharedMaterial = material;
                renderer.renderingLayerMask = renderingLayers;
                renderer.sortingLayerID = sortingLayer;
                if (individual)
                    renderer.sortingOrder = sortingOrder;
                var texture = sprite.texture;
                properties.SetTexture("_MainTex", texture);
                renderer.SetPropertyBlock(properties);
                if (renderer is SpriteRenderer masked)
                {
                    var cell = cells[i++].cell;
                    var matrix = orientation * map.GetTransformMatrix(cell);
                    masked.sprite = sprite;
                    masked.color = color * map.GetColor(cell);
                    SetSpriteTransform(batch.Root, masked.transform, Center(cell), matrix);
                    continue;
                }
                vertices.Clear();
                uv.Clear();
                colors.Clear();
                triangles.Clear();
                do
                {
                    canCache &= Append(cells[i++].cell, sprite);
                    if (i >= cells.Count)
                        break;
                    sprite = cells[i].sprite;
                } while (sprite.texture == texture);

                var mesh = batch.Mesh;
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
            }
            if (!individual && mask == SpriteMaskInteraction.None)
                TrackSprites(key);
            if (snapshot != null)
                mixed.Remove(key);
            if (canCache && cells.Count >= width * height / 2 && cells.Count > 0)
            {
                var first = cells[0].sprite;
                bool same = index == 1;
                for (int i = 1; same && i < cells.Count; i++)
                    same = cells[i].sprite == first;
                if (same)
                {
                    block = new UniformBlock(first, geometry[first], width * height);
                    foreach (var item in cells)
                        block.Set(Slot(key, item.cell), true);
                    uniform.Add(key, block);
                }
                else
                {
                    if (snapshot == null)
                        snapshot = new (Vector3Int, Geometry)[width * height];
                    else
                        Array.Clear(snapshot, cells.Count, snapshot.Length - cells.Count);
                    for (int i = 0; i < cells.Count; i++)
                        snapshot[i] = (cells[i].cell, geometry[cells[i].sprite]);
                    mixed[key] = snapshot;
                }
            }
            while (batches.Count > index)
            {
                batches[index].Dispose();
                batches.RemoveAt(index);
                sortDirty = true;
            }
            if (index == 0)
            {
                blocks.Remove(key);
                if (subgroups.Remove(key, out var removed))
                    Batch.Release(removed.gameObject);
            }
        }

        // 只在块内容重建时更新引用数，完成本轮所有块后再释放最后一个引用。
        private void TrackSprites(Vector3Int key)
        {
            if (blockSprites.TryGetValue(key, out var sprites))
            {
                foreach (var sprite in sprites)
                    if (--geometry[sprite].Blocks == 0)
                        unused.Add(sprite);
                sprites.Clear();
            }
            if (cells.Count == 0)
            {
                blockSprites.Remove(key);
                return;
            }
            if (sprites == null)
                blockSprites.Add(key, sprites = new HashSet<Sprite>());
            foreach (var item in cells)
                if (sprites.Add(item.sprite))
                {
                    geometry[item.sprite].Blocks++;
                    unused.Remove(item.sprite);
                }
        }

        private bool Append(Vector3Int cell, Sprite sprite)
        {
            var center = Center(cell);
            if (!geometry.TryGetValue(sprite, out var data) || data.Texture != sprite.texture)
                geometry[sprite] = data = new Geometry(sprite);
            var matrix = orientation * map.GetTransformMatrix(cell);
            var cellColor = map.GetColor(cell);
            var tint = color * cellColor;
            int offset = vertices.Count;
            foreach (var vertex in data.Points)
            {
                vertices.Add(center + matrix.MultiplyPoint3x4(vertex));
                colors.Add(tint);
            }
            uv.AddRange(data.UV);
            var indices = data.Indices;
            bool mirrored = matrix.determinant < 0;
            for (int i = 0; i < indices.Length; i += 3)
            {
                triangles.Add(offset + indices[i]);
                triangles.Add(offset + indices[i + (mirrored ? 2 : 1)]);
                triangles.Add(offset + indices[i + (mirrored ? 1 : 2)]);
            }
            return matrix.isIdentity && cellColor.Equals(Color.white);
        }

        private void UpdateInstance(Vector3Int cell)
        {
            var instance = map.GetInstantiatedObject(cell);
            if (!instance)
            {
                instances.Remove(cell);
                return;
            }

            var target = instance.transform;
            if (instances.TryGetValue(cell, out var current) && current.target == target)
                return;

            // Unity 负责实例化、旋转和销毁。仅叠加从原生锚点到投影锚点的位移。
            var offset = layout.AnchorToLocal(map, cell) - map.GetCellCenterLocal(cell);
            target.localPosition += offset;
            instances[cell] = (target, offset);
        }

        private void Clear()
        {
            foreach (var instance in instances.Values)
                if (instance.target)
                    instance.target.localPosition -= instance.offset;
            instances.Clear();
            changedInstances.Clear();
            foreach (var list in blocks.Values)
                foreach (var batch in list)
                    batch.Dispose();
            if (group)
            {
                Batch.Release(group.gameObject);
                group = null;
            }
            geometry.Clear();
            blockSprites.Clear();
            unused.Clear();
            cells.Clear();
            uniform.Clear();
            mixed.Clear();
            subgroups.Clear();
            blocks.Clear();
            dirty.Clear();
            animated.Clear();
        }

        public void Dispose()
        {
            if (Disposed)
                return;
            Disposed = true;
            Owners.Remove(map);
            if (Source)
                Source.forceRenderingOff = hidden;
            Clear();
        }

        internal static void SetSpriteTransform(Transform root, Transform child, Vector3 center, Matrix4x4 matrix)
        {
            // 对两个平面基向量做正交分解。单个 TRS 无法表达剪切，子节点补偿旋转。
            Vector3 x = matrix.GetColumn(0), y = matrix.GetColumn(1);
            float angle = .5f * Mathf.Atan2(2 * Vector3.Dot(x, y), x.sqrMagnitude - y.sqrMagnitude);
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            Vector3 u = c * x + s * y, v = c * y - s * x;
            var normal = Vector3.Cross(u, v);
            if (normal.sqrMagnitude < 1e-20f)
                normal = Vector3.Cross(u, Mathf.Abs(u.normalized.y) < .9f ? Vector3.up : Vector3.forward);
            root.localPosition = center + matrix.MultiplyPoint3x4(Vector3.zero);
            root.localRotation = normal.sqrMagnitude > 0
                ? Quaternion.LookRotation(normal.normalized, Vector3.Cross(normal.normalized, u.normalized))
                : Quaternion.identity;
            root.localScale = new Vector3(u.magnitude, v.magnitude, 1);
            child.localRotation = Quaternion.AngleAxis(-angle * Mathf.Rad2Deg, Vector3.forward);
        }

        private sealed class Batch
        {
            public readonly Transform Root;
            public readonly Renderer Renderer;
            public readonly Mesh Mesh;

            public Batch(Transform parent, int layer, SpriteMaskInteraction mask, bool individual)
            {
                var go = new GameObject("Oblique") { hideFlags = HideFlags.HideAndDontSave, layer = layer };
                Root = go.transform;
                go.transform.SetParent(parent, false);
                if (individual || mask != SpriteMaskInteraction.None)
                {
                    var child = new GameObject("Oblique Sprite") { hideFlags = HideFlags.HideAndDontSave, layer = layer };
                    child.transform.SetParent(Root, false);
                    var masked = child.AddComponent<SpriteRenderer>();
                    masked.maskInteraction = mask;
                    if (individual)
                        masked.spriteSortPoint = SpriteSortPoint.Pivot;
                    Renderer = masked;
                    return;
                }
                Mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                go.AddComponent<MeshFilter>().sharedMesh = Mesh;
                Renderer = go.AddComponent<MeshRenderer>();
            }

            public void Dispose()
            {
                if (Renderer)
                {
                    Renderer.enabled = false;
                    Release(Root.gameObject);
                }
                if (Mesh)
                    Release(Mesh);
            }

            public static void Release(Object obj)
            {
                if (Application.isPlaying)
                    Object.Destroy(obj);
                else
                    Object.DestroyImmediate(obj);
            }
        }
    }
}
