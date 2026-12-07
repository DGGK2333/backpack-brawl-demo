# 背包乱斗 / Backpack Brawl

自走棋式的「整理背包 + 自动战斗」独立游戏：在 7×7 背包里摆装备，靠构筑打赢 8 个越来越强的对手。
打开 `Assets/Scenes/Main.unity` 直接 Play，或运行 `Build/Steam/BackpackBrawl/BackpackBrawl.exe`。

- Unity 2022.3.62f3c1（Windows Standalone64）
- 设计基准 1920×1080，`CanvasScaler` 为 ScaleWithScreenSize + Expand，1280×720 ~ 3440×1440 都能正常铺开
- 零外部美术依赖：图标、九宫格、背景、音效、音乐全部程序化生成

---

## 一、玩法

| 系统 | 规则 |
| --- | --- |
| **商店** | 4 个货位。点「购买」自动塞空位，或把商品**拖进背包指定格子**（拖拽中按 `R` / 右键旋转）。刷新价随回合上涨；可「冻结」把货架留到下一轮。数字键 `1`–`4` 快买。 |
| **摆** | 拖拽移动；右键原地/就近旋转；拖到同名物品上叠放升级（普通 3 层、罕见 2 层，占格不变、属性按层数翻倍）；`T` 一键整理。 |
| **共鸣** | 上下左右相邻的**同类**物品互相加成：武器→攻击，防具→防御/生命/格挡，饰品→暴击/闪避/再生，消耗品→生命。悬停时点亮所有能共鸣的邻居，提示面板实时算出这份加成。 |
| **战斗** | 全自动。每件武器有**独立冷却条**，填满就打一下；多带一把武器就多一条出手线。出手消耗体力，体力见底冷却变慢。 |
| **异常** | 中毒 / 流血 / 灼烧无视防御；格挡先吃伤害并 3.2 秒回满；荆棘反伤、吸血回血。决斗 35 秒后进入加时，伤害逐步放大，保证任何构筑都打得完。 |
| **结算** | 赢了拿金币进下一轮；8 轮全胜通关，被击败本局结束。结算给出总输出 / 总承伤 / 出手数 / 最高连击 / 最强一击 / 击败数。超时按剩余生命比例判胜负。 |
| **祝福** | 每赢一场 60% 概率三选一，从攻击/防御/生命/暴击/攻速/闪避/金币里挑一个，这一局永久生效。 |

**快捷键**：`空格` 开战　`Esc` 暂停/返回　`1`–`4` 买商品　`T` 整理　`R` 旋转　方向键/`Tab` 接管焦点、`Enter` 确认

---

## 二、界面

- **标题界面**：新局 / 继续（有存档才亮）/ 设置 / 图鉴 / 制作名单 / 退出。
- **准备界面**：左「你的背包」、中「对手预览 + 物品信息 + 战斗日志 + 开始战斗」、右「商店」。
- **战斗界面**：左右各一列武器冷却条 + 血条 / 体力条 / 异常状态，中间是回合、对手与实时日志，底部「跳过」。
- **弹层**：玩法说明、三选一祝福、结算、暂停（含音量滑条与重开二次确认）、设置、装备图鉴。
- **设置**：总音量 / 音乐 / 音效三条独立滑条，全屏、分辨率（5 档）、垂直同步，屏幕震动与伤害数字开关，中/英语言切换。
- **视觉体系**（`UIFactory` 单一来源）：三层高度（底 / 面 / 浮）+ 8px 间距栅格 + 一档圆角 + 字阶（正文 13 / 次级 11.5 / 标题 18-24 / 显示 34）。面板带内描边与落影，卡片悬停抬起，按钮按下回弹，面板入场滑入淡入，全部 120–220ms 二次缓出。
- **可读性**：所有正文对比度 ≥ 4.5:1、最小字号 11px，由布局审计在运行时逐屏实测（不靠肉眼）。

---

## 三、代码结构

| 文件 | 职责 |
| --- | --- |
| `Scripts/Core/GameFlow.cs` | 整局流程：标题→准备→战斗→推进→结算；唯一的存档写入点与成就触发点 |
| `Scripts/Core/Loc.cs` | 全部界面文案（中/英），键是枚举，缺键编译期就写不出来 |
| `Scripts/Core/GameSettings.cs` | 设置数据与落地：原子写 JSON、音量分派事件、分辨率/VSync/帧率应用 |
| `Scripts/Core/SteamBridge.cs` | 平台桥：反射探测 Steamworks.NET，装上就上报成就/统计/云存，没装全部安全 no-op |
| `Scripts/Core/RunSave.cs` | 局内存档：原子写、坏档隔离 `.bad`、`PeekRound()` 供标题界面显示 |
| `Scripts/Core/RunRecords.cs` | 长期记录（PlayerPrefs）：最高回合、通关数、开局数、最高连击、最强一击 |
| `Scripts/Core/QAHarness.cs` | 开发期自检（52 项）+ 运行时布局审计（越界/溢出/字号/对比度/遮挡/**缺字形**） |
| `Scripts/Character/Character.cs` | 属性系统、装备加成重算、受击结算（闪避→格挡→减伤→护盾）、战力估算 |
| `Scripts/Combat/BattleSim.cs` | 实时战斗模拟 + `CombatManager`（Unity 生命周期、事件转接、跳过） |
| `Scripts/Inventory/InventoryGrid.cs` | 网格放置校验、移动、旋转、相邻共鸣、一键整理（贪心 + 预算回溯） |
| `Scripts/Items/ItemData.cs` | 40 件装备的静态表、按层数放大、按稀有度分层的加权抽取 |
| `Scripts/Items/Blessings.cs` | 祝福定义、抽取与生效 |
| `Scripts/Audio/GameAudio.cs` · `GameMusic.cs` | 程序化音效与两段无缝循环 BGM（共用一套合成工具） |
| `Scripts/UI/UIFactory.cs` | 设计令牌、布局原语、控件、动效（全部界面视觉的唯一来源） |
| `Scripts/UI/MainUIManager.cs` | 界面总装：顶栏、转场、弹层、Toast、设置接线，事件转发 |
| `Scripts/UI/PrepScreen.cs` · `BattleScreen.cs` | 准备 / 战斗两块主界面 |
| `Scripts/UI/BackpackGridView.cs` · `ItemTile.cs` · `DragGhost.cs` | 网格渲染与拖放（含抓取偏移、合成判定、共鸣高亮、出售区） |
| `Scripts/UI/ShopPanel.cs` · `ShopCardInput.cs` | 商店卡片与拖拽入包 |
| `Scripts/UI/Screens.cs` · `Overlays.cs` · `CodexPanel.cs` | 标题 / 设置 / 弹层 / 图鉴 |
| `Editor/*` | 字体、程序化美术、场景与 Steam 构建的一键工具 |

**约定**：倍速只走 `Time.timeScale` 一条路径；属性只由 `RecalculateStats()` 一处算；存档只由 `SaveRun()` 一处写；按钮可用态只由 `ShopPanel.ApplyInteractable()` 一处定；音量只由 `GameSettings` 一处管。

---

## 四、一键重建

菜单 `BackpackDemo`：

1. `0. Build All` — 依次执行下面三步
2. `1. Build Font Asset` — 用随包的 Noto Sans SC 生成中文 SDF 图集（写到 `Resources/Fonts`），并把界面用到的字形一次性预烘
3. `2. Build Art` — 程序化生成全部物品图标、UI 九宫格、符号图标与背景
4. `3. Build Scene` — 生成 `Assets/Scenes/Main.unity` 并加入 Build Settings
5. `8. Build Store Assets` — 生成 Steam 商店页素材到 `Build/Steam/store/`（7 张胶囊/头图 + 7 张截图 + 清单）
6. `9. Build for Steam` — 设置产品名/版本/默认分辨率，输出 `Build/Steam/BackpackBrawl/`，附带 `steam_appid.txt` 与上传说明 `Build/Steam/README.txt`。全程只写日志不弹模态框，可脚本化。

---

## 五、验证

工程自带两个开发期工具，挂在任意物体上进 Play 即运行（不会被场景默认加载，正式包关闭审计）：

**`QASelfTest`（52 项）** — UI 结构与布局边界、屏幕坐标→格子坐标换算、血条 Filled 类型、配色对比度、暂停与倍速、购买扣钱、属性严格等于「基础 + 物品 + 共鸣」、拖放购买落点、图鉴筛选、设置/说明/三选一/结算弹层的开关、存档与实际局面一致、开战锁定、跳过结算与解锁、重开的重置、以及纯模型不变量（共鸣、叠放上限、整理不丢东西、武器份额之和为 1、传奇掉率、防御曲线不出现无敌墙）。

**`QALayoutAudit`** — 每 1.5 秒扫一遍 Canvas，检查元素越界、文字溢出、字号 < 11px、对比度 < 3:1、按钮被上层图形遮挡、**字体缺字形（豆腐块）**。滚动区里被裁掉的内容不计越界，模态遮罩挡住按钮不算问题；刚入场、还在做入场动画的按钮延后一遍再判，避免误报。

最近一次结果（2026-12-07，重构后）：

```
[QASelfTest] RESULT: PASS (52 项检查)
[QALayoutAudit] RESULT: PASS      ← 标题 / 准备 / 图鉴 / 设置 / 战斗 逐屏
```

出包后实机冒烟：进程存活、`Player.log` 零异常、`settings.json` 正常落盘。

---

## 六、发布前待办

1. **字体（已解决）**：随包字体是 **Noto Sans SC**（SIL OFL 1.1，允许随商业二进制分发）。文件在 `Assets/Fonts/GameFontSource.ttf`，`OFL.txt` 已随包，`NOTICE.md` 第 3 节有登记。重跑 `1. Build Font Asset` 会重新生成 SDF 图集并把界面用到的字形一次性预烘。
2. **Steam AppID**：`steam_appid.txt` 目前是占位 `480`（Valve 的测试 AppID），换成真实 AppID（只写数字）。
3. **Steamworks.NET**：把 `steam_api64.dll` 放到 exe 同目录即自动启用成就与云存档；没装时全部安全跳过，不影响单机流程。
4. **商店素材**：`8. Build Store Assets` 会从游戏截图生成 7 张胶囊/头图 + 7 张 1920×1080 截图到 `Build/Steam/store/`，尺寸已对上 Steamworks 要求，清单见 `store_manifest.json`。正式上架时建议美术在这些底图上重绘，宣传片仍需另录。
5. 第三方组件与许可见 `NOTICE.md`；上传步骤见 `Build/Steam/README.txt`。
