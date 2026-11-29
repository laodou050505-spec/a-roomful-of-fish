// 《鱼满堂》运行入口：逻辑（Logic/*）+ 输入（PicoHands / DeskSim）+ 表现（View/*）。
// 编辑器里没有头显 → DeskSim 模拟手；有头显 → 真手 + 透视。auto = 自动玩家演示（Bot）。
using System.Collections.Generic;
using UnityEngine;

namespace AbyssAngler
{
    [DefaultExecutionOrder(-50)]
    public class AAApp : MonoBehaviour
    {
        public static AAApp I { get; private set; }
        public Camera cam; public Transform origin;
        [Tooltip("固定种子（0 = 随机）")] public int seed;
        [Tooltip("自动玩家演示")] public bool auto;
        [Tooltip("不读写存档（测试 / 截图用）")] public bool fresh;
        public float speed = 1;
        [Tooltip("环境光锁定（打包时由 AABuild 从编辑器里抄下来；头显里原样用，免得受光的东西换了颜色）")] public float[] ambientSH = new float[0];

        [System.NonSerialized] public Game game; [System.NonSerialized] public Interaction interaction; [System.NonSerialized] public HandFrame frame;
        [System.NonSerialized] public PondView pond; [System.NonSerialized] public RodView rod; [System.NonSerialized] public FishShowView show; [System.NonSerialized] public PropsView props; [System.NonSerialized] public CoverView cover; [System.NonSerialized] public UIView ui; [System.NonSerialized] public Fx fx; [System.NonSerialized] public Sfx sfx; [System.NonSerialized] public SkyView sky; [System.NonSerialized] public HandsView hands; [System.NonSerialized] public TutorialView tutorial; [System.NonSerialized] public AmbientView ambient; [System.NonSerialized] public DawnView dawn; [System.NonSerialized] public TeruView teru; [System.NonSerialized] public CatMenuView catMenu; [System.NonSerialized] public BoardClockView clock; [System.NonSerialized] public PondRipples ripples;
        [System.NonSerialized] public GazeCueView gazeCue; [System.NonSerialized] public LegendView legend; [System.NonSerialized] public FestivalView festival; [System.NonSerialized] public DeskSim desk; [System.NonSerialized] public PicoHands pico; [System.NonSerialized] public MRRig mr; public Bot bot;
        public bool Headset => MRRig.XRMode;   // 打包出来一律当头显（原来按“这一刻 XR 有没有起来”判断，起得晚就会把编辑器的假房间显示在头显里）
        public float Clock => game.phase is "title" or "intro" ? 0.4f : game.Clock;
        // ── 11-28 演出用的“气氛”：传说出水 / 满堂祭临时改天色、压暗灯光、放大月亮、引萤火虫（LegendView / FestivalView 写，结束时淡回去）──
        [System.NonSerialized] public float moodClock = 3.5f, moodClockK, lightDim = 1, moonK; [System.NonSerialized] public Vector3? fireflyLure;
        /// <summary>画面上看到的时刻（天色 / 灯光 / 萤火虫按它；告示板的钟、玩法计时仍按真实时刻）</summary>
        public float ViewClock => Mathf.Lerp(Clock, moodClock, moodClockK);
        public float Night => Mathf.Clamp01((ViewClock - 2.6f) / 0.7f);

        void Start() => StartCoroutine(Prewarm.Run(this));   // 11-28 头显加固：封面出现前把所有材质 / 模型 / 特效先画一帧（防第一次出现时卡顿）
        void Awake()
        {
            I = this; if (!cam) cam = Camera.main;   // 帧率 / 性能档 / 注视点渲染：XR/HeadsetPerf（真机）
            if (!Application.isEditor && ambientSH != null && ambientSH.Length == 27) { var sh = new UnityEngine.Rendering.SphericalHarmonicsL2(); for (int c = 0; c < 3; c++) for (int k = 0; k < 9; k++) sh[c, k] = ambientSH[c * 9 + k]; RenderSettings.ambientProbe = sh; }
            var lang = PlayerPrefs.GetString("aa.lang", ""); Loc.SetLang(lang == "" ? Application.systemLanguage is not (SystemLanguage.Chinese or SystemLanguage.ChineseSimplified or SystemLanguage.ChineseTraditional) : lang == "en");
            game = new Game(seed != 0 ? seed : Random.Range(1, 999999), fresh ? null : new PrefsStorage()); interaction = new Interaction(game);
            T Add<T>(string n) where T : Component { var go = new GameObject(n); go.transform.SetParent(transform, false); return go.AddComponent<T>(); }
            mr = gameObject.AddComponent<MRRig>(); mr.headY = game.L.headY; mr.Init(cam, origin);   // 透视 / 头部追踪 / 地面原点 / 对准（照《摘星》真机验证过的那套）
            pico = Add<PicoHands>("PicoHands"); pico.cam = cam; pico.origin = origin; desk = Add<DeskSim>("DeskSim"); desk.cam = cam; desk.app = this; desk.body = new Vector3(0, game.L.headY, 0);
            ripples = FindFirstObjectByType<PondRipples>(); fx = Add<Fx>("Fx"); sfx = Add<Sfx>("Sfx"); pond = Add<PondView>("PondView"); rod = Add<RodView>("RodView"); show = Add<FishShowView>("FishShow"); props = Add<PropsView>("Props"); ui = Add<UIView>("UI"); cover = Add<CoverView>("CoverView"); sky = Add<SkyView>("SkyView"); hands = Add<HandsView>("Hands"); tutorial = Add<TutorialView>("Tutorial"); ambient = Add<AmbientView>("Ambient"); dawn = Add<DawnView>("Dawn"); teru = Add<TeruView>("TeruView"); catMenu = Add<CatMenuView>("CatMenu"); clock = Add<BoardClockView>("BoardClock"); gazeCue = Add<GazeCueView>("GazeCue"); legend = Add<LegendView>("Legend"); festival = Add<FestivalView>("Festival");
            fx.Init(this); sfx.Init(this); pond.Init(this); rod.Init(this); show.Init(this); props.Init(this); ui.Init(this); cover.Init(this); sky.Init(this); hands.Init(this); tutorial.Init(this); ambient.Init(this); dawn.Init(this); teru.Init(this); catMenu.Init(this); clock.Init(this); gazeCue.Init(this); legend.Init(this); festival.Init(this);
#if UNITY_EDITOR
            Add<DebugKeys>("DebugKeys").Init(this);   // 编辑器调试快捷键：1 雷鳗 / 2 月鲸 / 3 灯笼巨鮟 / 4 满堂祭（头显包里没有）
#endif
            if (Headset) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); desk.enabled = false; }
            if (auto) bot = new Bot(game, "skilled", 3);
        }

        void QuitNow() { AA.QuitApp(); }
        void OnApplicationPause(bool p) { if (p && game != null && game.phase == "play" && !fresh) game.Save(); }

        void Update()
        {
            if (game == null) { Debug.LogWarning("[鱼满堂] Play 中途脚本重载过（字段被清空），请退出 Play 再进"); enabled = false; return; }   // 编辑器里改脚本后马上进 Play 会遇到：别每帧刷空引用把日志撑爆
            float dt = Mathf.Min(0.05f, Time.deltaTime);
#if UNITY_EDITOR
            double perfT0 = Time.realtimeSinceStartupAsDouble; long perfA0 = System.GC.GetAllocatedBytesForCurrentThread();
#endif
            // 分析标记（11-28 查每帧 GC 用；Profiler.BeginSample 在发布包里会被编译掉）
            Begin("AA.Input"); frame = Headset ? pico.Read() : desk.Read(dt); End();
            if (bot != null) { var bf = bot.Frame(); bf.hasHead = true; bf.headPos = frame.headPos; frame = bf; }
            int steps = Mathf.Max(1, Mathf.RoundToInt(speed));
            Begin("AA.Logic"); for (int s = 0; s < steps; s++) { if (bot != null) { bot.currentDt = dt; bot.Step(dt); } interaction.Update(frame, dt); } End();
            Begin("AA.Events"); foreach (var e in game.DrainEvents()) Dispatch(e); End();
            Begin("AA.Pond"); pond.Tick(dt); End(); Begin("AA.Rod"); rod.Tick(dt); End(); Begin("AA.Show"); show.Tick(dt); End(); Begin("AA.Props"); props.Tick(dt); End();
            Begin("AA.UI"); ui.Tick(dt); End(); Begin("AA.Cover"); cover.Tick(dt); End(); Begin("AA.Sky"); sky.Tick(dt); End(); Begin("AA.Fx"); fx.Tick(dt); sfx.Tick(dt); End();
            Begin("AA.Hands"); hands.Tick(); End(); Begin("AA.Tutorial"); tutorial.Tick(dt); End(); Begin("AA.Ambient"); ambient.Tick(dt); End();
            Begin("AA.Misc"); dawn.Tick(dt); teru.Tick(dt); catMenu.Tick(dt); clock.Tick(dt); gazeCue.Tick(dt); End(); Begin("AA.Legend"); legend.Tick(dt); festival.Tick(dt); End();
#if UNITY_EDITOR
            lastScriptMs = (float)((Time.realtimeSinceStartupAsDouble - perfT0) * 1000.0); lastAllocKB = (System.GC.GetAllocatedBytesForCurrentThread() - perfA0) / 1024f;   // 只算游戏自己这一帧的脚本（编辑器开销不算），给 DebugKeys 的性能探针用
#endif
        }
#if UNITY_EDITOR
        [System.NonSerialized] public float lastScriptMs, lastAllocKB;
#endif

        static void Begin(string n) => UnityEngine.Profiling.Profiler.BeginSample(n);
        static void End() => UnityEngine.Profiling.Profiler.EndSample();

        void Dispatch(GameEvent e)
        {
            switch (e.type)
            {
                case "intro": mr.RequestCalibrate(); break;
                case "wish": teru.OnWish(); break;
                case "skip": clock.OnSkip(true); break;
                case "skipNo": clock.OnSkip(false); break;
                case "quit": if (game.phase != "title") Invoke(nameof(QuitNow), 1.6f); break;   // 游戏里从猫掌柜退出（封面上的退出由 CoverView 演完再退）
                case "lang": Loc.Toggle(); PlayerPrefs.SetString("aa.lang", Loc.IsEn ? "en" : "zh"); break;
                case "sold": fx.Coins(props.CatCoin, game.L.jar + Vector3.up * 0.14f, Mathf.Min(6, 2 + Mathf.CeilToInt(System.Convert.ToSingle(e.data["coins"]) / 20f))); break;
                case "orderDone": fx.Coins(props.CatCoin, game.L.jar + Vector3.up * 0.14f, Mathf.Min(6, 2 + Mathf.CeilToInt(System.Convert.ToSingle(e.data["pay"]) / 20f))); break;
                case "bite": case "fight_state": if (e.type == "bite" || (string)e.data["state"] == "run") if (pond.lineEntry is { } p) { fx.Spray(p, 0.5f); ripples.Add(p, 0.8f); } break;
                case "nibble": if (pond.lineEntry is { } q) ripples.Add(q, 0.4f); break;
                case "cast": { var at = (Vector3)e.data["at"]; ripples.Add(at, 0.9f); fx.Spray(at, 0.25f); break; }
                case "landing": if ((bool)e.data["isNew"]) StartCoroutine(Later(1.2f, () => fx.Sparkle(game.ShowPos(), (bool)e.data["legend"] ? 2 : 1))); break;
            }
            legend.OnEvent(e); festival.OnEvent(e); show.OnEvent(e); props.OnEvent(e); ui.OnEvent(e); cover.OnEvent(e); sfx.OnEvent(e);
        }
        System.Collections.IEnumerator Later(float t, System.Action a) { yield return new WaitForSeconds(t); a(); }
    }
}
