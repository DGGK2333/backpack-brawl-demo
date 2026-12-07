# NOTICE — 第三方组件与许可

本文件列出本工程包含的第三方组件及其许可条款。发布到 Steam 前请逐条核对。

> 核实方式：按 2026-12-07 的工程实际内容逐项检查（`Packages/manifest.json`、
> `Assets/Fonts/`、`Assets/Resources/`、`README.md`）。凡是没能确认的，都标成
> 「未确认」而不是猜一个许可填上去。

## 1. 游戏引擎与运行时

| 组件 | 版本 | 许可 / 说明 |
| --- | --- | --- |
| Unity Engine（Windows 独立版运行时） | 2022.3.62f3c1 | Unity Technologies。随构建产物分发，受 Unity 的引擎条款约束；发布时以所用 Unity 版本自带的 EULA 为准。 |
| Unity 内置模块（uGUI、Timeline、Visual Scripting、JSON、Audio、UI 等） | 见 `Packages/manifest.json` | Unity Companion License。 |
| TextMeshPro | 3.0.7 | Unity Companion License（随 Unity 包分发）。 |

## 2. 仅编辑器期使用、不打进包里的工具

| 组件 | 来源 | 说明 |
| --- | --- | --- |
| MCP for Unity (`com.coplaydev.unity-mcp`) | 本地路径 `file:C:/.../unity-mcp-beta/MCPForUnity` | 编辑器调试插件，不参与运行时。许可未在本仓库内声明，若需公开源码请自行确认。 |
| UOS Launcher (`cn.unity.uos.launcher`) | `https://cnb.cool/unity/uos/UOSLauncher.git` | 打包/启动相关插件。许可未在本仓库内声明，**未确认**。上了包体的话要单独核实。 |

## 3. 字体

| 字体 | 文件 | 许可 |
| --- | --- | --- |
| 等线 DengXian Regular | `Assets/Fonts/GameFontSource.ttf` | 版权 Beijing Founder Electronics（方正）；Microsoft supplied font |

字体文件由 `Assets/Editor/DemoFontBuilder.cs` 的 `TryCopySourceFont()` 从 `C:/Windows/Fonts/Deng.ttf` **拷贝**而来——也就是说，当前用的是 Windows 系统自带字体，不是随工程授权的开源字体。

由此有两条要注意：

1. 字体的 name 表里写明 *"Microsoft supplied font. You may use this font to create, display, and print content as permitted by the license terms or terms of use, of the Microsoft product, service, or content in which this font was included."* 随商业游戏二进制分发是否被覆盖，取决于 Microsoft 的字体条款——**这是发布前必须确认的一项**，不是可以默认放行的事。
2. 思源黑体（Source Han Sans / Noto Sans CJK，SIL OFL 1.1）目前**并没有**进工程。它确实是 OFL 1.1、可自由嵌入与再分发，正是替换 DengXian 的推荐目标：把字体文件换成思源黑体、重跑 `BackpackDemo/1. Build Font Asset`，再在下表登记即可。
3. 若替换后随包分发思源黑体，需附上其 OFL 1.1 正文，并保留版权声明（Adobe / Google）。

> 本仓库**没有** `Assets/ArtSource` 目录，也没有任何 CC0 素材包或第三方图片/音频文件目录——原以为会有的那些目录实际不存在，故下面不再列 CC0 素材。

## 4. 美术资源

全部程序化生成，**无第三方图片素材**：

- 物品图标、UI 九宫格、属性/金币/出售/音效等图标、背景，都由 `Assets/Editor/DemoArtBuilder.cs` 用 SDF 光栅化在编辑器里确定性生成（README 亦有说明）。
- 因此美术部分无第三方许可义务。

## 5. 音频资源

全部程序化合成，**无第三方音频素材**：

- 音效：`Assets/Scripts/Audio/GameAudio.cs`，运行时波形合成。
- 音乐：`Assets/Scripts/Audio/GameMusic.cs`，程序化和声循环。

## 6. Steamworks 绑定

工程当前**没有**引入 Steamworks.NET，`Assets/Scripts/Core/SteamBridge.cs` 用反射适配，不加 dll 也能编译。

一旦把 Steamworks.NET 接进来，需在此登记：

| 组件 | 许可 |
| --- | --- |
| Steamworks.NET（Riley Labrecque 等） | MIT License |
| Steamworks SDK `steam_api64.dll` | Valve，随 Steamworks SDK 条款分发 |

两者都需要随包附带各自的许可文本。

## 7. 发布检查清单

- [ ] 确认 DengXian 随包分发的条款，或替换为思源黑体（OFL 1.1）
- [ ] 若使用思源黑体：附 OFL 1.1 正文 + 版权声明
- [ ] 若引入 Steamworks.NET：登记 MIT 许可正文
- [ ] 确认 UOS Launcher 许可
- [ ] 把本文件与上列许可文本一并放进发行包目录
