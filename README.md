# Silksong Background Blur · 丝之歌背景模糊

在《空洞骑士：丝之歌》的 **选项 → 画面** 中加入「背景模糊」，位置在「屏幕缩放」正上方。用一个选项同时调整远景清晰度和背景雾气，切换后立即生效。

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
| 通透 | 在支持的场景中直接绘制远景，进一步减弱覆盖背景的薄雾和大面积光层。 |

想看清建筑和植被细节，可以先试「大幅减弱」。如果远景太抢眼，退到「略微减弱」。更清晰的档位可能增加显卡负担。不同场景的天气、灯光和素材各有差异，「通透」也可能保留局部雾效。

设置保存在 `BepInEx/config/ch.silksong.backgroundblur.cfg` 的 `[Video]` 下，`BackgroundBlurAndFog` 的取值按上表顺序为 0 到 4。插件不修改游戏存档。卸载时退出游戏并移走 DLL 即可。

## 从源码构建

准备好 .NET 8 SDK 和装有 BepInEx 5 的游戏目录。在仓库根目录打开 PowerShell，把示例路径换成自己的游戏目录。

```powershell
.\Build.ps1 -Game 'C:\Games\Hollow Knight Silksong'
```

可用 `-Dotnet` 指定 dotnet.exe 的路径。编译结果位于 `outputs/v1.2.1/SilksongBackgroundBlur.dll`。构建时直接引用本机游戏和 BepInEx 的程序集。
