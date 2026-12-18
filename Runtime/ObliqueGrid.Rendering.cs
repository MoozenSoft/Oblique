using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Moozensoft.Oblique
{
    public sealed partial class ObliqueGrid
    {
        private readonly Dictionary<Tilemap, ObliqueLayer> layers = new();
        private readonly List<Tilemap> descendants = new();
        private readonly List<Tilemap> detached = new();
        private bool scan;
        private Vector3 lastSize, lastGap;
        private Vector2 lastSkew;
        private GridLayout.CellSwizzle lastAxes;

        private void OnEnable()
        {
            UpdateBasis(skew);
            scan = true;
            Tilemap.tilemapTileChanged += Changed;
            UnityEngine.U2D.SpriteAtlasManager.atlasRegistered += AtlasChanged;
#if UNITY_EDITOR
            // 重载后静止的 Scene 可能没有下一次 LateUpdate，等对象恢复完毕再绑定一次。
            if (!Application.IsPlaying(gameObject))
                UnityEditor.EditorApplication.delayCall += RefreshRendering;
            UnityEditor.Undo.undoRedoPerformed += Rebuild;
            UnityEditor.EditorApplication.hierarchyChanged += OnTransformChildrenChanged;
#endif
        }

        private void OnDisable()
        {
            Tilemap.tilemapTileChanged -= Changed;
            UnityEngine.U2D.SpriteAtlasManager.atlasRegistered -= AtlasChanged;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= RefreshRendering;
            UnityEditor.Undo.undoRedoPerformed -= Rebuild;
            UnityEditor.EditorApplication.hierarchyChanged -= OnTransformChildrenChanged;
#endif
            ReleaseLayers();
        }

        private void ReleaseLayers()
        {
            foreach (var layer in layers.Values)
                layer.Dispose();
            layers.Clear();
            descendants.Clear();
            scan = true;
        }

        private void OnTransformChildrenChanged() => scan = true;

        private void AtlasChanged(UnityEngine.U2D.SpriteAtlas atlas) => Rebuild();

        private void Rebuild()
        {
            scan = true;
            foreach (var layer in layers.Values)
                layer.Invalidate();
        }

        private void Changed(Tilemap map, Tilemap.SyncTile[] changes)
        {
            if (!map || !map.transform.IsChildOf(transform))
                return;
            if (layers.TryGetValue(map, out var layer))
            {
                foreach (var change in changes)
                    layer.Dirty(change.position);
            }
            else
                scan = true;
        }

        private void BindLayers()
        {
            scan = false;
            GetComponentsInChildren(true, descendants);
            foreach (var map in descendants)
            {
                // 同一帧从 A 转入 B 再转回 A 时，B 已释放 A 字典中的旧绑定。
                if (layers.TryGetValue(map, out var existing) && existing.Disposed)
                    layers.Remove(map);
                if (!layers.ContainsKey(map) && map.layoutGrid == Layout)
                    layers.Add(map, new ObliqueLayer(this, map));
            }
        }

        private void LateUpdate() => RefreshRendering();

        public void RefreshRendering()
        {
#if UNITY_EDITOR
            // Prefab Stage 也属于预览场景，但其中的瓦片必须与 Scene 斜网格对齐。
            if (UnityEditor.SceneManagement.EditorSceneManager.IsPreviewSceneObject(gameObject) &&
                UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) == null)
                return;
#endif
            if (!IsOblique || !gameObject.scene.IsValid())
            {
                if (layers.Count > 0)
                    ReleaseLayers();
                return;
            }

            if (scan)
                BindLayers();

            bool moved = !lastSize.Equals(Layout.cellSize) || !lastGap.Equals(Layout.cellGap) ||
                         !lastSkew.Equals(skew) || lastAxes != Layout.cellSwizzle;
            lastSize = Layout.cellSize;
            lastGap = Layout.cellGap;
            lastSkew = skew;
            lastAxes = Layout.cellSwizzle;
            foreach (var entry in layers)
            {
                if (!entry.Key || entry.Value.Disposed || entry.Key.layoutGrid != Layout)
                {
                    detached.Add(entry.Key);
                    entry.Value.Dispose();
                    scan = true;
                    continue;
                }
                if (moved)
                    entry.Value.Reproject();
                entry.Value.Refresh();
            }
            foreach (var key in detached)
                layers.Remove(key);
            detached.Clear();
        }
    }
}
