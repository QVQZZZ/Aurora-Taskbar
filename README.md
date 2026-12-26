# Aurora Taskbar

让 Windows 11 的任务栏也像 macOS Dock 一样丝滑。

[下载（Releases）](https://github.com/QVQZZZ/Aurora-Taskbar/releases)

![Aurora Taskbar · Windows 11](assets/hero.gif)

## 滑动效果对比

Windows 11 原生任务栏使用起来体感非常卡顿，Aurora 任务栏调整了鼠标响应时机，使整个交互过程更加流畅、丝滑。

![相同鼠标轨迹下，左侧为 Windows 11 原生任务栏，右侧为 Aurora Taskbar](assets/demo.gif)

## 使用指南

右键单击右下角通知区的 Aurora 图标，可以调节以下四项设置。

| 设置 | 默认值 | 调整建议 |
| --- | ---: | --- |
| 触发距离 | 15 px | 靠近底边时容易误触，可调小到 5 px |
| 滑出时长 | 165 ms | 想更快看到完整任务栏，可缩短到 100 ms |
| 移出后等待 | 160 ms | 经常移回去点第二个图标，可延长到 200 ms |
| 收回时长 | 130 ms | 觉得下滑太快，可延长到 165 ms |

## 从源码构建

在装有 .NET Framework 4.8 的 Windows 上，进入仓库根目录并运行以下命令。

```powershell
.\build.cmd
```

构建脚本使用系统自带的 C# 编译器，无需下载第三方依赖。输出文件为 `dist\Aurora Taskbar.exe`。
