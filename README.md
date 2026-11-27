# Kingdom Two Crowns Render Tuner

A BepInEx graphics mod for **Kingdom Two Crowns** on Steam (Windows x64, game version 2.4.3). It adds configurable foreground and background frame-rate limits and lets you skip water reflections, shadows, emissive effects, clouds, haze, and distant scenery.

适用于《王国：两位君主》Steam Windows x64 版 2.4.3（Unity 6 IL2CPP）。修改配置文件后，游戏会自动应用设置。

| 配置 | 默认值 | 效果 |
| --- | --- | --- |
| `DisableWaterReflections` | `true` | 关闭游戏自带渲染管线的水面倒影通道。 |
| `DisableShadows` | `false` | 可选关闭游戏自带渲染管线的阴影通道，会改变场景光影。 |
| `DisableEmissiveEffects` | `false` | 可选关闭发光特效，会影响发光物体及部分局部光照。 |
| `HideClouds` | `false` | 隐藏云朵精灵及其高光。 |
| `HideAtmosphericHaze` | `false` | 隐藏远、中、近三层装饰雾霭。 |
| `HideDistantScenery` | `false` | 隐藏远景山石、丘陵和背景地标。 |
| `FrameRateLimit` | `60` | 限制帧率。如果垂直同步已经把帧率限制在目标范围内，继续使用垂直同步。设为 `0` 由游戏设置控制。 |
| `BackgroundFrameRateLimit` | `0` | 游戏失去窗口焦点时的额外帧率上限。设为 `0` 时沿用前台上限。 |
| `LogFrameRate` | `false` | 在日志中每五秒记录一次实测帧率、当前分辨率和游戏窗口是否有焦点。 |

## 安装

1. 在游戏目录（`KingdomTwoCrowns.exe` 所在目录）安装 [BepInEx 6 build 785，Unity IL2CPP Windows x64](https://builds.bepinex.dev/projects/bepinex_be/785/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.785%2B6abdba4.zip)。
2. 按 [IL2CPP 兼容补丁说明](https://github.com/minwoong-seo/K2C-Mods/tree/main/BepInEx-Fix) 将两份修补后的 DLL 放入 `BepInEx/core`，再启动游戏一次生成 `BepInEx/interop`。
3. 从本仓库的 **Releases** 下载 `KingdomRenderTuner.dll`，放入 `BepInEx/plugins`，再启动游戏。首次成功加载后会写出 `BepInEx/config/toys.kingdomrendertuner.cfg`。保存配置文件后，正在运行的游戏会自动应用设置。

移除 `BepInEx/plugins/KingdomRenderTuner.dll` 并重启即可恢复游戏原来的渲染行为。

静音配置可以用前台 `30`、后台 `10` FPS，再按个人偏好把 `Disable` 和 `Hide` 开关设为 `true`。如果游戏在失去焦点时暂停，后台限帧遵循游戏的暂停行为。

## 编译

安装 .NET 6 SDK 或带有 .NET 6 目标包的较新 SDK。将 `GameDir` 指向已经生成 `BepInEx/interop` 的游戏目录。

```powershell
dotnet build -c Release '-p:GameDir=C:\Program Files (x86)\Steam\steamapps\common\Kingdom Two Crowns'
```

生成的 DLL 位于 `bin/Release/net6.0/KingdomRenderTuner.dll`。

## 实测

在 RTX 3060 Laptop GPU 上固定《死亡之地》的同一个岛屿画面，使用 1280×720 和 30 FPS，关闭云层、雾霭和远景后，绘制调用从 64 次降到 54 次。RenderDoc 重放的 GPU 绘制耗时从 1.05 ms 降到 0.82 ms。两组短时功耗读数都在 14 W 左右。实际收益会随场景、显卡和帧率变化。
