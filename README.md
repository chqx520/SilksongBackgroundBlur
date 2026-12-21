# Silksong Background Blur · 丝之歌背景模糊

在《空洞骑士：丝之歌》中独立调整远景清晰度和暗区视野。两项设置都可以在游戏中切换。

- **选项 → 画面 → 背景模糊** 位于「屏幕缩放」上方，同时调节背景模糊和雾气。
- **选项 → 画面 → 高级设置 → 黑暗场景** 位于「胶片颗粒」下方。默认「开」保留游戏的光照和暗角，切到「关」可扩大暗区视野。

[下载最新版](https://github.com/chqx520/SilksongBackgroundBlur/releases/latest) · [直接下载 DLL](https://github.com/chqx520/SilksongBackgroundBlur/releases/latest/download/SilksongBackgroundBlur.dll)

![画面菜单中的背景模糊选项](docs/video-menu.png)

## 安装

适用于 Windows 版丝之歌，需要先安装 **BepInEx 5（Mono）**。测试环境为 Steam 版 1.1.33404 和 BepInEx 5.4.23.5。

1. 退出游戏。如果装过 DisableFogAndBlur、Background Blur Control 或本插件的旧版本，先把旧 DLL 移出插件目录。
2. 从 Releases 下载 `SilksongBackgroundBlur.dll`，放入游戏目录下的 `BepInEx/plugins/`。也可以下载带版本号的 ZIP，解压后放入同一个 DLL。只需保留一份。
3. 启动游戏，打开 **选项 → 画面 → 背景模糊**。首次安装默认保留原版效果。

## 怎么选档位

| 档位 | 远景和雾气的变化 |
| --- | --- |
| 原版 | 保留游戏原有的渲染和雾气。 |
| 略微减弱 | 提升远景渲染分辨率，目标雾层的不透明度保留原来的 75%。 |
| 大幅减弱 | 进一步提高远景分辨率，目标雾层的不透明度降至原来的 35%。 |
| 关闭 | 按视口分辨率渲染远景，跳过模糊滤镜，隐藏已识别的背景雾层。 |

如果你习惯 v1.2.1 的「通透」，升级后会自动切到「关闭」。新版保留原来的远景合成方式、前景雾和柔光，避免去雾时连带削弱照明。更清晰的档位可能增加显卡负担。

## 黑暗场景

![高级设置中的黑暗场景](docs/advanced-menu.png)

| 选项 | 效果 |
| --- | --- |
| 开（默认） | 保留原版暗角、视野遮罩和区域光照。 |
| 关 | 隐藏角色周围的暗角、黑边和前后暗幕。暗处环境光至少达到本房间的基准亮度，并设有最低亮度。 |

关闭黑暗场景时，插件只在绘制游戏世界时调整画面，保留独立的低血量、冰冻等状态提示。房间内原有的色调、画在素材上的阴影和实体遮挡仍会存在，各地图亮度会有差别。两项设置互相独立，在各自页面重置即可恢复默认值。

配置位于 `BepInEx/config/ch.silksong.backgroundblur.cfg`。`[Video]` 下的 `BackgroundBlurAndFog` 取值为 0 至 3，`[AdvancedVideo]` 下的 `DarkScenes` 为 `true` 或 `false`。插件不修改游戏存档。卸载时退出游戏并移走 DLL 即可。

## 从源码构建

准备好 .NET 8 SDK 和装有 BepInEx 5 的游戏目录。在仓库根目录打开 PowerShell，把示例路径换成自己的游戏目录。

```powershell
.\Build.ps1 -Game 'C:\Games\Hollow Knight Silksong'
```

可用 `-Dotnet` 指定 dotnet.exe 的路径。编译结果位于 `outputs/v2.0.0/SilksongBackgroundBlur.dll`。构建时直接引用本机游戏和 BepInEx 的程序集。
