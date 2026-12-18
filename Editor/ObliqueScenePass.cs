using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Moozensoft.Oblique.Editor
{
    // Unity 6.6 没有按目标暂停矩形 Gizmo 与画笔预览的公开 API。
    // 仅枚举已注册回调，使用公开事件在当前 Repaint 内临时移除并恢复它们。
    internal static class ObliqueScenePass
    {
        private static readonly FieldInfo Callbacks = typeof(SceneView).GetField("duringSceneGui",
            BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly List<Action<SceneView>> paused = new();
        private static bool warned;

        internal static bool Supports(string version) => version.StartsWith("6000.6.", StringComparison.Ordinal)
            && Callbacks?.FieldType == typeof(Action<SceneView>);

        private static IEnumerable<Action<SceneView>> NativeCallbacks()
        {
            if (!Supports(Application.unityVersion) || !(Callbacks.GetValue(null) is Action<SceneView> callbacks))
                yield break;
            foreach (Action<SceneView> callback in callbacks.GetInvocationList())
            {
                var method = callback.Method;
                var type = method.DeclaringType;
                if (type?.Assembly != typeof(UnityEditor.Tilemaps.GridBrush).Assembly)
                    continue;
                if ((type.Name == "SceneViewGridManager" && method.Name == "OnSceneGuiDelegate") ||
                    (type.Name == "PaintableSceneViewGrid" && method.Name == "OnSceneGUI"))
                    yield return callback;
            }
        }

        internal static int NativeCount()
        {
            int count = 0;
            foreach (var callback in NativeCallbacks())
                count++;
            return count;
        }

        internal static void Suspend(bool gridOnly = false)
        {
            if (paused.Count != 0)
                return;
            foreach (var callback in NativeCallbacks())
            {
                if (gridOnly && callback.Method.DeclaringType?.Name != "SceneViewGridManager")
                    continue;
                paused.Add(callback);
                SceneView.duringSceneGui -= callback;
            }
            if (paused.Count == 0)
            {
                if (!warned)
                    Debug.LogWarning("Oblique 无法定位内置网格绘制回调，保留 Unity 原生显示。");
                warned = true;
                return;
            }
            SceneView.duringSceneGui += End;
            EditorApplication.delayCall += Restore;
            AssemblyReloadEvents.beforeAssemblyReload += Restore;
        }

        private static void End(SceneView scene)
        {
            Restore();
            ObliqueGridDisplay.DrawScene(scene);
        }

        internal static void Restore()
        {
            SceneView.duringSceneGui -= End;
            EditorApplication.delayCall -= Restore;
            AssemblyReloadEvents.beforeAssemblyReload -= Restore;
            foreach (var callback in paused)
            {
                if (callback.Target is UnityEngine.Object owner && !owner)
                    continue;
                SceneView.duringSceneGui += callback;
            }
            paused.Clear();
        }
    }
}
