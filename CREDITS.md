# 致谢与素材来源

## 字体
- **霞鹜文楷 LXGWWenKai-Regular**（SIL Open Font License 1.1）— 正文、木牌、便签
- **马善政毛笔楷书 MaShanZheng**（SIL Open Font License 1.1）— 大字标题

两款均为开源字体，允许商用与随游戏打包。

## 声音
全部由 `Tools/make_audio.py` 用 numpy 现场合成（原创，无第三方素材、无版权问题）：
- 音效 39 个：入水、咬钩、提钩、收线棘轮、绷紧预警、断线、水花、铜钱、猫铃、翻页、远雷、鹿威し「咚」等
- 环境底噪 3 条：水声、雨声、夜虫（均可无缝循环）
- 音乐 5 首：标题 + 晨 / 午 / 黄昏 / 夜（箏的 Karplus–Strong 拨弦 + 气声垫，都节音阶，可无缝循环）

## 美术
- 鱼 21 种、猫掌柜、池边石头、订单箱：参考图由 Tripo 文生图生成，再经本工程流水线（素模定形 → P2 白模 → 水密修复 → 左右对称 → 侧面正交投影上色 → LOD）处理为游戏资产
- 饵瓶 ×5、手里的饵 ×6、铜钱罐、方孔钱、线轴、夜灯、告示板、厨房秤与指针、玉浮漂 ×2、地球仪、鱼篓：`Tools/props_proc.py` / `Tools/basket_proc.py` 按真实构造程序建模，贴图程序生成（原创）
- 地球仪上的陆地轮廓：**Natural Earth** 1:50m Land（公有领域，https://www.naturalearthdata.com/about/terms-of-use/ ），由 `Tools/globe_map.py` 栅格化并重绘为水粉风格
- 池水、卡通光照、天空、池面涟漪、水下鱼影等着色器为本工程原创

## 引擎与 SDK
- Unity 6000.5.5f1、Universal Render Pipeline 17.5.0、Input System 1.19.0
- PICO Integration SDK 6.0.0（ByteDance）
