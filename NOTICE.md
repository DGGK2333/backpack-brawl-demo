# NOTICE — 第三方组件与许可

本文件列出本工程包含的第三方组件及其许可条款，发布到 Steam 前请逐条核对。
核实方式：按 2026-12-07 的工程实际内容逐项检查（`Packages/manifest.json`、`Assets/Fonts/`、`Assets/Resources/`、`README.md`）。凡是没能确认的，标成「未确认」而不是猜一个许可填上去。

## 1. 游戏引擎与运行时

| 组件 | 版本 | 许可 / 说明 |
| --- | --- | --- |
| Unity Engine（Windows 独立版运行时） | 2022.3.62f3c1 | Unity Technologies。随构建产物分发，受所用 Unity 版本的 EULA 约束。 |
| Unity 内置模块（uGUI、Timeline、Visual Scripting、JSON、Audio、UI 等） | 见 `Packages/manifest.json` | Unity Companion License。 |
| TextMeshPro | 3.0.7 | Unity Companion License（随 Unity 包分发）。 |

## 2. 仅编辑器期使用、不打进包里的工具

| 组件 | 来源 | 说明 |
| --- | --- | --- |
| MCP for Unity (`com.coplaydev.unity-mcp`) | 本地路径 `file:C:/Users/Administrator/Desktop/unity-mcp-beta/MCPForUnity` | 编辑器调试插件，`Editor` 程序集，**不参与运行时、不进包体**。许可未在本仓库内声明，若公开源码请自行确认。 |

> 上一版工程依赖的 `cn.unity.uos.launcher`（UOS Launcher，`https://cnb.cool/unity/uos/UOSLauncher.git`）与 `Assets/UOSLauncherEncrypt` 已从工程中**移除**：它是国内渠道 SDK，与 Steam 发行无关，且许可未确认。移除后少一个第三方依赖，也消掉了它带来的编译错误。

## 3. 字体（已解决）

| 字体 | 文件 | 许可 |
| --- | --- | --- |
| Noto Sans SC（思源黑体简体中文） | `Assets/Fonts/GameFontSource.ttf` → `Assets/Resources/Fonts/GameFont SDF.asset` | **SIL Open Font License 1.1**，允许嵌入、修改、随商业软件再分发 |

- 版权：Copyright 2014-2021 Adobe (http://www.adobe.com/), with Reserved Font Name 'Source'；Noto 为 Google 的商标名。完整条款见 `Assets/Fonts/OFL.txt`。
- 生成方式：`Assets/Editor/DemoFontBuilder.cs` 的 `BuildFontAsset()` 从工程内的 `GameFontSource.ttf` 生成 TMP SDF 资产（2048²、动态、构建期预烘全部界面文案用到的字形）。**不再从系统字体目录拷贝**，因此没有「随包分发 Windows 系统字体」的授权问题。
- 发布要求：随包附带 `OFL.txt` 并保留版权声明即可，无需向 Adobe/Google 付费或申请授权。

## 4. 美术资源

全部程序化生成，**无第三方图片素材**：物品图标、UI 九宫格、属性/金币/出售/音效等图标、背景，都由 `Assets/Editor/DemoArtBuilder.cs` 用 SDF 光栅化在编辑器里确定性生成。因此美术部分无第三方许可义务。

商店页图片（`Build/Steam/store/`）由 `Assets/Editor/SteamStoreAssets.cs` 用本工程自己的截图裁切合成，同样无第三方素材。

## 5. 音频资源

全部程序化合成，**无第三方音频素材**：音效见 `Assets/Scripts/Audio/GameAudio.cs`（运行时波形合成），音乐见 `Assets/Scripts/Audio/GameMusic.cs`（程序化和声循环）。

## 6. Steamworks 绑定

工程当前**没有**引入 Steamworks.NET，`Assets/Scripts/Core/SteamBridge.cs` 用反射适配：装了 `steam_api64.dll` 就上报成就/统计/云存档，没装则全部安全 no-op，不影响单机流程。

一旦引入 Steamworks.NET，需在此登记并随包附许可文本：

| 组件 | 许可 |
| --- | --- |
| Steamworks.NET（Riley Labrecque 等） | MIT License |
| Steamworks SDK `steam_api64.dll` | Valve，随 Steamworks SDK 条款分发 |

## 7. 发布检查清单

- [x] 字体：已换成 Noto Sans SC（SIL OFL 1.1），随包附 `OFL.txt`
- [x] 移除许可未确认的 UOS Launcher 依赖
- [ ] 把 `steam_appid.txt` 的占位值 `480` 换成真实 AppID
- [ ] 若引入 Steamworks.NET：登记 MIT 许可正文并放 `steam_api64.dll`
- [ ] 把本文件与 `Assets/Fonts/OFL.txt` 一并放进发行包目录
