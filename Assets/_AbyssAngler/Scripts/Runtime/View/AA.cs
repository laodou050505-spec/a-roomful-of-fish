// 表现层公用：取预制体 / 材质、建子物体、缓动。
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    public static class AA
    {
        static readonly Dictionary<string, GameObject> models = new();
        /// <summary>P2 模型预制体（Resources/Models/名.prefab）；没有就返回 null（表现层用程序件顶上）</summary>
        /// <summary>按名字找场景里的根物体，关着的也找得到（GameObject.Find 找不到关着的 —— 11-27 头显里天窗因此永远不出来）。</summary>
        public static GameObject Root(string name) { foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (go.name == name) return go; return null; }
        public static GameObject Model(string name) { if (!models.TryGetValue(name, out var m)) models[name] = m = Resources.Load<GameObject>("Models/" + name); return m; }
        /// <summary>材质模板（Resources/Mats/名.mat，搭场景时生成，保证打包时着色器变体在）</summary>
        public static Material Mat(string name) => Resources.Load<Material>("Mats/" + name);
        public static GameObject Child(Transform parent, string name, PrimitiveType ty, Material m, Vector3 pos, Vector3 scale, Quaternion rot = default)
        {
            var o = GameObject.CreatePrimitive(ty); o.name = name; var c = o.GetComponent<Collider>(); if (c) Object.Destroy(c);
            o.transform.SetParent(parent, false); o.transform.localPosition = pos; o.transform.localScale = scale; o.transform.localRotation = rot == default ? Quaternion.identity : rot;
            if (m) o.GetComponent<MeshRenderer>().sharedMaterial = m;
            return o;
        }
        public static Transform Node(Transform parent, string name, Vector3 pos = default) { var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos; return t; }
        /// <summary>退出游戏：真机 Application.Quit；编辑器里 Quit 没反应，就停掉 Play（不然点了“退出”像是坏了）</summary>
        public static void QuitApp()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        public static float Ease(float x) => 1 - Mathf.Pow(1 - Mathf.Clamp01(x), 3);
        /// <summary>指数趋近（和帧率无关）</summary>
        public static float Damp(float a, float b, float rate, float dt) => Mathf.Lerp(a, b, 1 - Mathf.Exp(-rate * dt));
        public static Vector3 Damp(Vector3 a, Vector3 b, float rate, float dt) => Vector3.Lerp(a, b, 1 - Mathf.Exp(-rate * dt));
        public static Bounds BoundsOf(GameObject o) { var rs = o.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : new Bounds(o.transform.position, Vector3.zero); foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
        /// <summary>深度（米，游戏里的）→ 水面下的画面高度（米）：深处压缩，60 m 也看得见</summary>
        public static float Vy(float depth) => -0.3f - 7.3f * (1 - Mathf.Exp(-depth / 40f));
    }
}
