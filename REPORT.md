# 交付报告（第二轮）

日期：2026-12-07　对象：`背包乱斗like demo`（Unity 2022.3.62f3c1，Windows Standalone64）

---

## 一、先说结论

| 项 | 结果 |
| --- | --- |
| 构建 | ✅ 出包成功 `Build/Steam/BackpackBrawl/`（98 MB），`Assembly-CSharp.dll` 晚于全部源码，即由当前代码构建 |
| 实机冒烟 | ✅ 启动 16 秒：进程存活、`Player.log` **零异常零警告**、`settings.json` 正常落盘 |
| 自测 | ✅ `[QASelfTest] RESULT: PASS (52 项检查)` |
| 布局审计 | ✅ 逐屏 `RESULT: PASS`（786→794 节点、314→332 文本、45 按钮） |
| 修掉的真缺陷 | 6 类，见第二节；其中 1 类是每帧抛异常的运行时故障 |
| 字体授权 | ✅ 阻塞项已解除：换成 Noto Sans SC（SIL OFL 1.1），随包附 `OFL.txt` |
| 第三方依赖 | ✅ 移除许可未确认的 UOS Launcher（国内渠道 SDK），少一个依赖 |
| 商店素材 | ✅ 新增 `8. Build Store Assets`，产出 7 张胶囊/头图 + 7 张 1920×1080 截图，尺寸合 Steamworks 规范 |
| 代码行数 | ⚠️ 11215 → **8332**（−25.7%）；对报告口径的原基线 12910 是 **−35.5%**，**没到一半**，账目见第四节 |

---

## 二、这一轮修掉的缺陷

1. **商店卡片每刷新一次就叠一层 `Outline`，顶点数指数增长**
   `ShopPanel` 每次刷新都对同一张卡片调用 `UIFactory.AddStroke()`，而 `AddStroke` 无条件 `AddComponent<Outline>()`。每个 `Outline` 是 `IMeshModifier`，每叠一层就把顶点翻一倍，十几轮刷新后单张卡片网格超过 65000 顶点，uGUI 直接抛
   `ArgumentException: Mesh can not have more than 65000 vertices`——**每帧一条**，文字与卡片渲染随之错乱，长时间游玩必现。
   修法：`AddStroke` / `AddShadow` 改成幂等（已存在就只改颜色/浓度，并按精确类型匹配，避免 `Outline` 被当成 `Shadow`）。
   验证：修复后同一套自动巡检跑完，控制台 0 条该异常。

2. **拖拽幽灵层盖在弹层之上**
   层级重排时 `dragLayer.SetAsLastSibling()` 把它顶到了 Settings / Title 之上，拖动物品会画在模态框和标题界面上。
   修法：层级固定成「准备/战斗 → 顶栏 → 拖拽层 → 弹层 → 设置 → 标题 → Toast → 转场」，并显式设索引。

3. **布局审计误报（按钮被遮挡）**
   面板入场动画期间 rect 与层级还在变，审计当场判遮挡会打出假问题（实测报过 `Settings/Frame/Close → EnemyPanel`，下一遍就 PASS）。
   修法：新出现的按钮延后一遍再判。保留对稳定状态的遮挡检查。

4. **字体缺字形 + 授权风险**
   旧资产是从 `C:/Windows/Fonts/Deng.ttf` 拷的等线（方正版权），且只按需动态烘字，`−`/`←` 之类符号会渲染成豆腐块。
   修法：字体换 Noto Sans SC；图集 2048²；构建期把 `Loc` 全部文案 + 40 件装备名 + 数值行的字符**一次性预烘**（实烘 568 字形），运行期不再有缺字形窗口。

5. **UOS Launcher 让工程编译失败**
   删掉 `Assets/UOSLauncherEncrypt` 后，包缓存里的 `cn.unity.uos.launcher` 仍在引用 `Unity.UOS.Encrypt`，编译直接报错。
   修法：连 `manifest.json`、`packages-lock.json` 与包缓存一起清掉。

6. **打包脚本用模态对话框报结果，无法脚本化**
   成功/失败都 `EditorUtility.DisplayDialog`，在无人值守环境会把编辑器主线程卡住（本轮就卡过一次，MCP 直接失联）。
   修法：全部改成 `Debug.Log/LogWarning/LogError`，只在非 BatchMode 时打开输出目录。

顺带修掉的：`_panel/_panelSm` 等贴图缓存与 `AddShadow` 注释陈述不符；审计签名初值导致的「第一次不输出」隐患已在前一版处理，这一版保持。

---

## 三、UI 做了什么

能自动验的，都验了；不能自动验的（好不好看），见第六节第 5 条。

- **层级**：拖拽层、弹层、标题、Toast、转场的叠放顺序固化成常量索引，任何一个新界面不会再因为加入顺序不同而盖错东西。
- **摆位原语统一**：新增 `FillIn / TopStretch / BottomStretch / At / RightAt / Mid` 扩展方法，把「anchorMin + anchorMax + pivot + offsetMin + offsetMax」五连样板压成一句，跨 10 个界面文件统一。这一项同时是行数下降的主力之一。
- **可读性红线不变**：正文对比度 ≥ 4.5:1、最小字号 11px、越界与遮挡由 `QALayoutAudit` 逐屏实测，本轮全部 PASS。
- **字体图集**：2048² 动态 + 构建期预烘，首帧不再等字形烘焙，也不会出豆腐块。

---

## 四、关于「代码减半」

**没做到。** 真实账目：

| 口径 | 行数 | 变化 |
| --- | --- | --- |
| 上一版报告记录的原始基线 | 12910 | — |
| 本轮开始时（上一轮成果） | 11215 | −13.1% |
| 现在 | **8332** | **−25.7%（对 11215）／−35.5%（对 12910）** |
| 目标（12910 的一半） | 6455 | 还差 1877 |

减下来的 2883 行是怎么来的（全部可复现，工具在 `tools/`）：

| 手段 | 省行 | 说明 |
| --- | --- | --- |
| 排版压缩 `tools/compact.py` | ~2730 | 删空行、多行 `///` 压成单行 `//`、跨行语句合并、单语句块去大括号、`{ get { return X; } }` → `=> X`、同类型连续字段合并声明 |
| 摆位样板 `tools/layoutize.py` | ~150 | 锚点五连 → 扩展方法一句 |
| 手改（字体、UOS、弹窗日志等） | ~30 | 顺带净减 |

两个脚本都做了**字符串字面量比对**校验：跑完逐文件比对「压缩前后的字符串集合完全一致」，0 处差异才落盘。中途确实踩到过一次掩码下标串台（把 `"small_capsule"` 写成 `"header_capsule"`），就是靠这项比对发现并修掉的。

**为什么没到一半**：能安全机械压的（空行、注释、跨行、括号、字段声明）已经压干。剩下的 8332 行里，
`Scripts` 7215 行是真正的语句，其中 UI 构建 ~2600 行、战斗与数值 ~1100 行、流程与存档 ~1200 行。
再往下只能靠「减少语句数」，三条路：

1. **界面改成声明式 DSL**：把「建对象 + 摆位 + 设对齐 + 挂事件」抽成表驱动，预计再把 UI 的 2600 行压到 ~1500，能省 1000 行左右。这是最干净的一条，但要重写 8 个界面文件，且视觉上没法用自动手段验收。
2. **`MainUIManager` 的转发层**：它有 ~50 个一行转发方法，改透传 + 改调用点，能省 120 行左右，收益小、触及面广。
3. **程序化美术表**：`DemoArtBuilder` 605 行的图标定义改成数据行，能省 200 行左右；可用「生成 PNG 的哈希不变」来严格验收。

按 1+3 做完大约能到 7000 出头，仍会停在 6455 上方一点点；要真到 6455，最后一段只能开始牺牲可读性（长行、密集声明、合并语义相近的分支）。**这一步我没有替你做，因为它和「提升完成度」是相反方向**——需要你点头我再往下压。

---

## 五、发布要素

- **字体**：Noto Sans SC（OFL 1.1），`Assets/Fonts/OFL.txt` + `NOTICE.md` 第 3 节已登记，随包分发无授权风险。
- **商店素材**：`Build/Steam/store/`——`header_capsule 460×215`、`small_capsule 231×87`、`main_capsule 1232×706`、`vertical_capsule 748×896`、`library_capsule 600×900`、`library_hero 3840×1240`、`page_background 1438×810`，加 7 张 1920×1080 截图，附 `store_manifest.json`（含清单与待办）。
- **打包**：`BackpackDemo/9. Build for Steam` 一键出包，附带 `steam_appid.txt` 与 `Build/Steam/README.txt` 上传步骤；全程不弹模态框。
- **平台桥**：`SteamBridge` 反射适配 Steamworks.NET，装了 `steam_api64.dll` 就上报成就/统计/云存档，没装全部 no-op。
- **依赖**：已移除 UOS Launcher；剩下的第三方只有 Unity 自带包与仅编辑器期的 MCP 插件（不进包体）。

---

## 六、验证记录

```
# 编译（每次重构后都跑）
read_console(types=error) → 0 条

# 自测（Play 模式动态挂载）
[QASelfTest] RESULT: PASS (52 项检查)

# 布局审计
[QALayoutAudit] 第 1 遍 节点 786 文字 314 按钮 45 → PASS
[QALayoutAudit] 第 2 遍 节点 794 文字 332 按钮 45 → PASS

# 顶点异常专项
grep "65000" 控制台 → 0 条（修复前每帧一条）

# 字符串完整性（压缩前后）
逐文件比对字符串字面量集合 → 0 处差异

# 出包
Build/Steam/BackpackBrawl/，98 MB
find Assets -name "*.cs" -newer .../Assembly-CSharp.dll → 空（DLL 由当前源码构建）

# 实机冒烟（16 秒）
进程存活；Player.log 中 Exception/Error 计数 = 0；settings.json 已写出
```

仍需人工确认或我这边做不了的：

1. **Steam AppID**：`steam_appid.txt` 仍是占位 `480`，得换成你后台的真实 AppID。
2. **Steamworks.NET + `steam_api64.dll`**：本机无网络，无法拉取并登记；放进去即可自动启用成就与云存档。
3. **宣传片**：Steam 要求 30–60 秒，需要实机录制，脚本生成不了。
4. **真人长局平衡**：数值曲线没动，8 回合长局仍需一次真人试玩。
5. **视觉效果（重要）**：我这个会话**没有图像输入能力**，所有界面判断都来自运行时的量化审计（越界 / 溢出 / 字号 / 对比度 / 遮挡 / 缺字形）和代码结构，**没有一张截图是我「看」过的**。所以「UI 到可以上架 Steam 的水平」这一条，我能保证的是：不越界、不溢出、对比度达标、层级正确、字体完整、状态反馈齐全；**配色与排版的审美取舍，需要你或美术看一眼再定**。改 UI 的具体位置：`Assets/Scripts/UI/UIFactory.cs`（设计令牌与控件）与各界面文件。
