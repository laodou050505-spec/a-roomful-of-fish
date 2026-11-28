// 全局着色器参数（所有 AA/* 着色器共用）：时间、昼夜、池心、水下雾。编辑器里不播放也会更新（样板间截图要用）。
// 11-28 性能：天空全景图在这里烘（编辑器和真机同一份代码、同一张图 → 电脑上看到的天空就是头显里的天空）：
//   纹理数组 8 层（两份 × 4 条），播放时两帧烘后台那份的一条，四条烘完整份换上去（约 9 次 / 秒）；参数在一轮开始时冻结，四条同一时刻没有接缝。
//   安卓切后台再回来渲染纹理可能丢内容 → 回来时整张重烘。噪声查找图 _AANoise 也在这里设成全局。
using UnityEngine;
using UnityEngine.Rendering;

namespace AbyssAngler
{
    [ExecuteAlways]
    public class AAGlobals : MonoBehaviour
    {
        [Tooltip("池心（xz）、水面高度（y）、池子半径")] public Vector3 pondCenter = new(0, 0.03f, -1.05f);
        public float pondRadius = 0.75f;
        [Range(0, 1)] public float night;
        [Range(0, 1)] public float envelop = 0.1f;
        [Tooltip("房间盒子 (x0, x1, z0, z1)：天空化开的“生长距离”按它算（真机天窗盒子同一套尺寸）")] public Vector4 room = new(-2.4f, 2.4f, -1.8f, 2.8f);
        public Color fogTop = new(0.13f, 0.45f, 0.5f), fogDeep = new(0.02f, 0.07f, 0.14f);
        public float visibility = 1;
        [Tooltip("截图时固定时间（<0 = 用真实时间）")] public float fixedTime = -1;
        [Header("天空全景图 / 噪声查找图（11-28 性能）")]
        public Material skyBakeMat; public Texture2D noiseTex, puffTex;
        [Tooltip("天空的时刻 / 雨（SkyView 每帧写；编辑器不播放时用这里的值）")] public float skyClock = 0.45f, skyWet;
        RenderTexture skyArr; CommandBuffer cmd; MaterialPropertyBlock mpb; int slice, front; float bClock, bWet, bFog, bStorm, bTime;
        const int SkyW = 3072, SkyH = 264;   // 方位 3072（0.12°/格）× 每条 256+8 行（仰角 −12°~90° 共 1024 行，0.1°/格）
        static readonly int IdPuff = Shader.PropertyToID("_AAPuff"), IdNoise = Shader.PropertyToID("_AANoise"), IdSkyArr = Shader.PropertyToID("_AASkyArr"), IdSkyBase = Shader.PropertyToID("_AASkyBase"), IdSlice = Shader.PropertyToID("_SkySlice"),
            IdBClock = Shader.PropertyToID("_BClock"), IdBWet = Shader.PropertyToID("_BWet"), IdBFog = Shader.PropertyToID("_BFog"), IdBStorm = Shader.PropertyToID("_BStorm"), IdBTime = Shader.PropertyToID("_BTime"),
            IdFog = Shader.PropertyToID("_AAFog"), IdStorm = Shader.PropertyToID("_AAStorm");

        static readonly int IdTime = Shader.PropertyToID("_AATime"), IdNight = Shader.PropertyToID("_AANight"), IdPond = Shader.PropertyToID("_PondC"),
            IdFogTop = Shader.PropertyToID("_AAFogTop"), IdFogDeep = Shader.PropertyToID("_AAFogDeep"), IdVis = Shader.PropertyToID("_AAVis"), IdEnv = Shader.PropertyToID("_AAEnv"), IdRoom = Shader.PropertyToID("_AARoom");

        public static float Now => Application.isPlaying ? Time.time : (float)(System.DateTime.Now.TimeOfDay.TotalSeconds % 10000);

        void OnEnable() { Push(); BakeSkyNow(); }
        void OnDisable() { if (skyArr) { skyArr.Release(); if (Application.isPlaying) Destroy(skyArr); else DestroyImmediate(skyArr); skyArr = null; } cmd?.Release(); cmd = null; }
        void OnApplicationPause(bool paused) { if (!paused) BakeSkyNow(); }
        void OnApplicationFocus(bool focus) { if (focus) BakeSkyNow(); }
        void Update() { Push(); TickSky(); }
        void OnValidate() => Push();

        bool EnsureSky()
        {
            if (!skyBakeMat) return false;
            if (skyArr && skyArr.IsCreated()) return true;
            if (skyArr) { skyArr.Release(); skyArr = null; }
            var desc = new RenderTextureDescriptor(SkyW, SkyH, RenderTextureFormat.ARGB32, 0) { dimension = TextureDimension.Tex2DArray, volumeDepth = 8, useMipMap = false, sRGB = true, msaaSamples = 1 };
            skyArr = new RenderTexture(desc) { name = "AASkyBake", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            skyArr.Create(); cmd ??= new CommandBuffer { name = "AASkyBake" }; mpb ??= new MaterialPropertyBlock();
            Shader.SetGlobalTexture(IdSkyArr, skyArr); return true;
        }
        void Freeze() { bClock = skyClock; bWet = skyWet; bFog = Shader.GetGlobalFloat(IdFog); bStorm = Shader.GetGlobalFloat(IdStorm); bTime = fixedTime >= 0 ? fixedTime : Now; }
        void BakeSlice(int s, int layer)
        {
            cmd.Clear(); cmd.SetRenderTarget(skyArr, 0, CubemapFace.Unknown, layer);
            mpb.SetFloat(IdSlice, s); mpb.SetFloat(IdBClock, bClock); mpb.SetFloat(IdBWet, bWet); mpb.SetFloat(IdBFog, bFog); mpb.SetFloat(IdBStorm, bStorm); mpb.SetFloat(IdBTime, bTime);
            cmd.DrawProcedural(Matrix4x4.identity, skyBakeMat, 0, MeshTopology.Triangles, 3, 1, mpb); Graphics.ExecuteCommandBuffer(cmd);
        }
        /// <summary>整张立刻重烘（开局、切后台回来、截图前跳天气 / 时刻）</summary>
        public void BakeSkyNow()
        {
            if (!EnsureSky()) return;
            Freeze(); for (int s = 0; s < 4; s++) { BakeSlice(s, s); BakeSlice(s, 4 + s); }
            front = 0; slice = 0; Shader.SetGlobalFloat(IdSkyBase, 0); Shader.SetGlobalTexture(IdSkyArr, skyArr);
        }
        void TickSky()
        {
            if (!EnsureSky()) return;
            if (!Application.isPlaying) { BakeSkyNow(); return; }   // 编辑器不播放：每次刷新整张烘（截图要准）
            if ((Time.frameCount & 1) == 1) return;   // 11-28 性能：两帧烘一条（整张约 9 次 / 秒，天空变化很慢看不出）
            int back = 1 - front; if (slice == 0) Freeze();
            BakeSlice(slice, back * 4 + slice);
            if (++slice == 4) { slice = 0; front = back; Shader.SetGlobalFloat(IdSkyBase, front * 4); }
        }

        public void Push()
        {
            Shader.SetGlobalFloat(IdTime, fixedTime >= 0 ? fixedTime : Now);
            Shader.SetGlobalFloat(IdNight, night);
            Shader.SetGlobalFloat(IdEnv, envelop); Shader.SetGlobalVector(IdRoom, room);
            Shader.SetGlobalVector(IdPond, new Vector4(pondCenter.x, pondCenter.y, pondCenter.z, pondRadius));
            Shader.SetGlobalColor(IdFogTop, Color.Lerp(fogTop, new Color(0.04f, 0.1f, 0.22f), night * 0.85f));
            Shader.SetGlobalColor(IdFogDeep, fogDeep);
            Shader.SetGlobalFloat(IdVis, visibility);
            if (noiseTex) Shader.SetGlobalTexture(IdNoise, noiseTex);
            if (puffTex) Shader.SetGlobalTexture(IdPuff, puffTex);
        }
    }
}
