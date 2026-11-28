// 性能探针（测试用，运行时临时挂上；照《摘星》PerfProbe）：统计挂上以后每帧的绘制批次、SetPass、三角面、托管内存分配（GC）和主线程耗时。
//   自测：AAApp 上 AddComponent<PerfProbe>()，让自动玩家跑一阵，再读 Report()。GC 分配每帧应接近 0（一直分配 = 隔一阵 GC 卡一下）。
using Unity.Profiling;
using UnityEngine;

namespace AbyssAngler
{
    public class PerfProbe : MonoBehaviour
    {
        ProfilerRecorder draws, setpass, tris, gc, mainMs;
        public float avgDraws, maxDraws, avgSetPass, maxTris, avgGcKB, maxGcKB, avgMainMs, maxMainMs; public int frames, gcFrames;
        void OnEnable()
        {
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            mainMs = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
        }
        void OnDisable() { draws.Dispose(); setpass.Dispose(); tris.Dispose(); gc.Dispose(); mainMs.Dispose(); }
        public void ResetStats() { frames = gcFrames = 0; avgDraws = maxDraws = avgSetPass = maxTris = avgGcKB = maxGcKB = avgMainMs = maxMainMs = 0; }
        void Update()
        {
            frames++; float k = 1f / frames;
            avgDraws += (draws.LastValue - avgDraws) * k; maxDraws = Mathf.Max(maxDraws, draws.LastValue);
            avgSetPass += (setpass.LastValue - avgSetPass) * k; maxTris = Mathf.Max(maxTris, tris.LastValue);
            float kb = gc.LastValue / 1024f; avgGcKB += (kb - avgGcKB) * k; maxGcKB = Mathf.Max(maxGcKB, kb); if (kb > 0.01f) gcFrames++;
            float ms = mainMs.LastValue * 1e-6f; avgMainMs += (ms - avgMainMs) * k; maxMainMs = Mathf.Max(maxMainMs, ms);
        }
        public string Report() => $"{frames} 帧：绘制 平均 {avgDraws:0} 最多 {maxDraws:0} · SetPass {avgSetPass:0} · 三角面最多 {maxTris / 1000f:0}k · GC 平均 {avgGcKB:0.0} KB/帧 最多 {maxGcKB:0} KB（{gcFrames * 100f / Mathf.Max(1, frames):0}% 的帧有分配）· 主线程 平均 {avgMainMs:0.0} ms 最长 {maxMainMs:0.0} ms";
    }
}
