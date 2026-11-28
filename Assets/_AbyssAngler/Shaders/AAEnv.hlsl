// 天空包裹房间的“化开顺序”（真机天窗 AA/SkyWindow 和编辑器透视替身 AA/RoomStandIn 共用，两边一模一样）。
// 11-28 用户：房间里每多养一条鱼天空就长一点（不分天花板 / 墙两段）；后来又定：天空最多只到墙的一半左右（像正常抬头看到的天），
//   下半面墙、地面、靠墙的家具永远真实；边界不要死板、要随机。
// 做法：一个连续的“生长距离” d —— 从池子正上方沿天花板往外走，走到墙边再顺着墙往下（墙面“摊平”接在天花板外面，
//   天花板和墙的交界处边缘是连着的）；全局进度 _AAEnv（0~1）× 最远那个墙角的距离 = 已经长到多远。
//   生长的边：大团舌头 / 缺口（几十厘米，慢慢漂）+ 小卷边 + 呼吸（几厘米，几秒一个来回）。
//   墙上的下边界：平均在半墙高，大起伏 ±40 cm（有的地方天垂下来一截、有的地方缩回去）+ 中等起伏，也在慢慢漂 —— 不是一条线。
//   云边：一团团圆鼓的积云（抖动格点上的圆顶，两种大小叠起来），底下淡蓝灰、顶上亮白，外沿一条细金线。
//   性能：噪声全部查表（AANoise.hlsl 的 *T 版本）；离边远的像素直接定、不算噪声。
#ifndef AA_ENV
#define AA_ENV
#include "AANoise.hlsl"

float4 _AARoom;   // 房间盒子 (x0, x1, z0, z1)，AAGlobals 推（真机天窗盒子同一套尺寸）

// 墙面“摊平”到天花板平面上的坐标：天花板就是 xz；墙上的点沿墙的外法线往外推 (房高 − y)。天花板 / 墙交界处连续。
float2 aaEnvQ(float3 w, float ceiling, float roomH, float4 room)
{
    if (ceiling > 0.5) return w.xz;
    float dx0 = abs(w.x - room.x), dx1 = abs(w.x - room.y), dz0 = abs(w.z - room.z), dz1 = abs(w.z - room.w);
    float m = min(min(dx0, dx1), min(dz0, dz1));
    float2 n = m == dx0 ? float2(-1, 0) : m == dx1 ? float2(1, 0) : m == dz0 ? float2(0, -1) : float2(0, 1);
    return w.xz + n * max(0, roomH - w.y);
}

float4 aaEnvRoom() { return _AARoom.y - _AARoom.x > 0.5 ? _AARoom : float4(-2.4, 2.4, -1.8, 2.8); }

// 墙上下边界的高度（米）：平均半墙高，大起伏 + 中等起伏 + 偶尔垂下来的一截，慢慢漂
float aaEnvLowLine(float3 w, float roomH, float time)
{
    float al = w.x + w.z, t = time * 0.035;   // 沿墙走的坐标（墙角处连续）；11-28 用户：边缘要一直在动 → 漂得快一些、大起伏和中等起伏往两边漂
    float lim = roomH * 0.5
              + (fbmT(float2(al * 0.3 + t, 3.3)) - 0.5) * 1.6            // 大起伏 ±0.4 m（波长 1~2 m）
              + (fbm3T(float2(al * 1.1 - t * 1.7, 7.1)) - 0.5) * 0.36     // 中等起伏 ±0.15 m
              - 0.32 * smoothstep(0.58, 0.8, vnoiseT(float2(al * 0.7 + t * 0.6, 11.3)))   // 偶尔天垂下来一截
              + 0.18 * smoothstep(0.6, 0.85, vnoiseT(float2(al * 0.55 - t * 0.4, 23.9)))  // 偶尔缩上去一块
              + sin(time * 0.6 + al * 1.3) * 0.028 + sin(time * 0.37 - al * 0.8) * 0.02;   // 呼吸：一起一伏，几秒一个来回
    return clamp(lim, roomH * 0.28, roomH * 0.75);
}

// 返回“已经化开多深”（米，>0 是天空那边）；eS = 不带小卷边 / 呼吸的版本（金线顺着它走，不跟着碎褶抖）
float aaEnvE(float3 w, float ceiling, float roomH, float2 pondC, float time, float env, out float eS)
{
    float4 room = aaEnvRoom();
    float2 q = aaEnvQ(w, ceiling, roomH, room);
    float lim0 = roomH * 0.5;
    float d = length(w.xz - pondC) + (ceiling > 0.5 ? 0 : max(0, roomH - w.y));
    float rm = max(max(length(room.xz - pondC), length(room.yz - pondC)), max(length(room.xw - pondC), length(room.yw - pondC)));
    float dMax = rm + (roomH - roomH * 0.28) + 0.65;   // 满进度时一定长过墙上的下边界（下边界最低到 0.28 房高）
    // 进度 → 长到多远（米）：开头稍快（第一条鱼就在头顶开出一块像样的天），之后均匀
    float reach = dMax * pow(saturate(env), 1.2) + 0.25 * saturate(env * 12);

    float lead = reach - d;
    bool nearLow = ceiling < 0.5 && w.y < roomH * 0.75 + 0.15;
    // 噪声最多把边推 / 拽 ±0.52 m —— 离边远的地方不算噪声直接定（大部分像素走这里）
    if (lead < -0.52) { eS = lead; return lead; }
    if (lead > 0.66 && !nearLow) { eS = lead; return lead; }

    float t = time * 0.03;
    float2 warp = float2(fbmT(q * 0.7 + float2(t, 2.3)), fbmT_b(q * 0.7 + float2(5.2, 1.3 - t))) - 0.5;
    float big = saturate((fbm3T(q * 1.1 + warp * 0.9 + float2(-t * 0.7, t * 0.4)) - 0.22) / 0.56) * 2 - 1;   // 大团：舌头 / 缺口 / 前方零星的小块天
    float frill = (1 - abs(vnoiseT(q * 4.2 + float2(7.1, time * 0.03)) * 2 - 1)) * 2 - 1;                      // 小卷边，慢慢翻动
    float breath = (vnoiseT(q * 1.3 + float2(time * 0.1, -time * 0.07)) - 0.5) * 0.08 + sin(time * 0.6 + q.x * 1.7 + q.y * 1.1) * 0.03;
    eS = lead + big * 0.42;
    float e = eS + frill * 0.045 + breath;
    if (nearLow)
    {
        float lim = aaEnvLowLine(w, roomH, time);
        e = min(e, w.y - lim); eS = min(eS, w.y - lim);
    }
    return e;
}

// 化开边缘的云（天窗和编辑器替身共用）：e = 已化开多深（米），返回 (颜色, 覆盖度)。
//   一团团圆鼓的积云：特大团（约 80 cm，堆成高低不一的云堤）+ 大团（约 30 cm）+ 小团（约 12 cm）叠起来，云的外沿就是这些圆顶；
//   靠真实房间那一侧（云底）淡蓝灰、往外越来越亮、顶上奶白，圆顶边上一圈更亮的受光边；外沿一条细金线（11-27 用户认可的“白云 + 细金描边”）。
half4 aaEnvRim(float e, float eS, float3 w, float ceiling, float roomH, float time, float night)
{
    if (e < 0 || e > 0.3) return half4(0, 0, 0, 0);   // 云最厚约 0.28 m + 金线：再往里就是纯天
    float2 al = aaEnvQ(w, ceiling, roomH, aaEnvRoom());   // 和化开顺序同一套坐标（天花板 / 墙交界处云边连着）
    float2 dr = float2(time * 0.016, -time * 0.008);       // 云团沿着边慢慢滚
    float pHuge = aaPuffT(al * 1.25 + dr * 0.5), pBig = aaPuffT(al * 3.1 + dr), pSmall = aaPuffT(al * 7.5 + float2(5.1, 2.7) - dr * 2);
    float swell = 1 + 0.14 * sin(time * 0.5 + al.x * 1.7 + al.y * 1.3);                 // 云堤一胀一缩
    float cw = (0.012 + 0.03 * fbmT(al * 2.2 + 1.7) + 0.15 * pHuge * pHuge + 0.07 * pBig + 0.03 * pSmall) * swell;   // 云厚：大团（约 80 cm）堆成云堤、中团小团鼓在上面；有的地方只剩一层薄边
    float cloud = 1 - smoothstep(cw - 0.0025, cw + 0.0025, e);
    float k = saturate(e / max(cw, 1e-3));                                             // 0 云底 → 1 云顶
    float inner = aaPuffT(al * 3.1 + dr + 0.37) * smoothstep(0.35, 0.9, k);              // 云身上一团团的亮面（不是一整块平涂）
    half3 top = lerp(half3(1.0, 0.99, 0.96), half3(0.72, 0.74, 0.86), night * 0.7);
    half3 base = lerp(half3(0.80, 0.85, 0.93), half3(0.46, 0.50, 0.66), night * 0.7);
    // 跟着天气：雨 / 雷雨是灰蓝的雨云，雾是奶白的雾团（原来雨天也是一道亮白的云，很突兀）
    top = lerp(top, lerp(half3(0.80, 0.83, 0.88), half3(0.40, 0.43, 0.52), night * 0.7) * (1 - _AAStorm * 0.18), _AAWet);
    base = lerp(base, lerp(half3(0.60, 0.64, 0.72), half3(0.30, 0.33, 0.42), night * 0.7) * (1 - _AAStorm * 0.2), _AAWet);
    top = lerp(top, half3(0.95, 0.95, 0.94), _AAFog * 0.8); base = lerp(base, half3(0.86, 0.87, 0.88), _AAFog * 0.8);
    half3 c = lerp(base, top, smoothstep(0.05, 0.6, k)); c = lerp(c, lerp(base, top, 0.55), (1 - inner) * smoothstep(0.4, 0.9, k) * 0.35);
    c = lerp(c, top * 1.03, smoothstep(cw - 0.012, cw - 0.004, e) * 0.6);              // 圆顶外沿一圈受光边
    half cov = cloud;
    half3 gold = lerp(half3(0.90, 0.74, 0.40), half3(0.66, 0.6, 0.48), night * 0.5);
    float gw = 0.002 + 0.003 * smoothstep(0.3, 0.7, vnoiseT(al * 4.0 + 2.2));
    float gl = (1 - smoothstep(gw * 0.6, gw, abs(e - cw))) * step(0.003, e) * 0.9 * (1 - 0.75 * saturate(_AAWet + _AAFog));   // 阴雨雾天金线淡下去
    c = lerp(c, gold, gl); cov = max(cov, gl);
    return half4(saturate(c), cov);
}
#endif
