# 《鱼满堂》A ROOMFUL OF FISH

在自己家里钓深海的鱼。PICO 手眼 MR 小游戏 —— 地上出现一口和风小池，手就是鱼竿；钓上来的鱼养在房间里，鱼越多，天空越把整间屋子包进去。

## 怎么玩（只用一只手、只用捏合）
| 动作 | 做法 |
| --- | --- |
| 抛饵 | 从右手边的饵盒捏起一个饵，手伸到池子上方松开（越往池心越深） |
| 等鱼 | 手可以放下；浮漂往下一沉就是咬钩 |
| 提钩 | 在面前随手一捏（抓住线），往回一带 |
| 收线 | 一直捏着：往回拉收线 → 手送回去 → 再拉（抽水泵一样） |
| 放线 | 线变红 / 鱼在冲 = 停手，或者把手往池子那边送 |
| 处理鱼 | 捏住出水的鱼：放进鱼篓（卖）/ 放上秤（马上卖）/ 丢进订单箱（交订单）/ 空中松手（放生到房间） |
| 买东西 | 从猫掌柜的货架上捏起商品拿下来 = 买；放回货架 = 不买（钱退回） |
| 翻图鉴 | 捏住书页往左右拖 |
| 其他 | 捏告示板上的钟 = 拨到下一个时段；捏晴天娃娃 = 换明天的天气；捏猫掌柜 = 菜单（继续 / 回封面 / 退出）；捏地球仪 = 中文 / English |

- **看着它捏**：够不着的东西，眼睛看着它、手往那边伸到 40 cm 内捏一下就能拿到。
- **交互提示**：眼睛停在能交互的东西上，它前面会出现一颗金色小星星；手伸到能捏的距离星星变大；捏到时星星散开，空捏时指尖有一圈涟漪。
- **拿着手柄也能玩**：系统处在手柄模式时，扳机 / 握把 = 捏。

## 工程
- Unity 6000.5.5f1 + URP 17.5.0 + Input System 1.19.0 + PICO SDK 6.0.0
- **PICO SDK 不入库**（许可证不允许分发）：把 PICO Unity Integration SDK 6.0.0 解压到工程根目录的 `PICO-SDK/XR`（`Packages/manifest.json` 里是 `file:../PICO-SDK/XR`），再用 Unity 打开
- 主场景 `Assets/_AbyssAngler/Scenes/Main.unity`；`App` 物体上的 `AAApp` 是入口
  - `auto` = 自动玩家演示，`fresh` = 不读写存档，`seed` = 固定随机种子，`speed` = 逻辑倍速
- 编辑器里没有头显时用 **电脑模拟手**：鼠标移动 = 手，左键按住 = 捏，滚轮 = 手的远近，R = 抽竿一次，Tab = 换手，G = 模拟跟丢，右键拖 = 转头，WASD = 走动

## 菜单（顶栏「鱼满堂」）
| 菜单 | 作用 |
| --- | --- |
| 搭正式场景 | 重建 Main.unity（池子 / 屋台 / 天空 / 房间替身 / 材质模板 / 运行入口） |
| 搭材质模板 | 只重建 `Resources/Mats` |
| 导入全部 P2 模型 | `ArtSource/ModelsP2/*/final` → 预制体 + 材质 |
| 池边重做 | 程序生成卵石滩 / 青苔 / 草 / 芦苇 / 睡莲（避让池边物件） |
| 生成噪声查找图 | 天空用的噪声图 + 云团图（`Art/Generated/aa_noise.png`、`aa_puff.asset`） |
| 天空预览 / … | Play 里一键看养满时的天空：晴 / 雨 / 雾 / 雷雨 × 晨 / 午 / 黄昏 / 夜 |
| 头显设置 | PICO 手势 / 眼动 / 透视、横屏、IL2CPP ARM64、图标、启动画面、环境光锁定 |

## 美术资产流水线（`Tools/`）
```
参考图(水粉侧面)  gen_images.py + ArtSource/Refs/queue_*.json
   ↓ 素模图(去花纹/眼睛)
白模            p2_pipeline.py run <名>      → 审计图，人看过再 approve
   ↓
修复水密        p2_finalize.py <名>          → repaired.glb（0 开放边 0 非流形）
   ↓
左右对称        p2_fish_sym.py               → sym.glb
   ↓
侧面投影上色    p2_fish_project.py           → proj.glb + albedo.png
   ↓
LOD0-3          p2_lods.py                   → final/lod0..3.fbx
```
一条命令跑完后四步：`Tools/fish_v2.sh <鱼名…>`（不带 `ab_fish_` 前缀），近拍图出到 `/tmp/abyss-logs/close_v2.png`。
鳗类用 `fish_loft.py` 程序放样（P2 会把细长鱼建成胖鱼）。

## 自检
```bash
~/.unity/abyss-tools/compile_check.sh                       # 编译
python3 ~/.unity/abyss-tools/cs.py 'result.Log(string.Join("\n", AALogicTests.RunAll()));'   # 33 项逻辑测试
python3 ~/.unity/abyss-tools/cs.py 'result.Log(string.Join("\n", AAHeadset.Check()));'      # 28 项头显自查（有 ✗ 不打包）
python3 ~/.unity/abyss-tools/cs.py 'result.Log(string.Join("\n", AAClipAudit.Run(false)));'  # 穿模巡检（应为空）
python3 Tools/p2_review.py <名…>                             # 白模审计速览
```

## 打包
```bash
# 安装包（先切 Android 平台；跑头显自查，有 ✗ 就不打包），输出到 Builds/
python3 ~/.unity/abyss-tools/cs.py 'result.Log(AAHeadset.BuildApkNow());'
# Vibe Lab 用的 Android Gradle 导出工程（不导出调试符号）
python3 ~/.unity/abyss-tools/cs.py 'result.Log(AAHeadset.ExportAndroid("/绝对路径/a-roomful-of-fish-android"));'
```
真机第一次装机先看 `Docs/真机检查清单.md` 的“装机第一件看”。
