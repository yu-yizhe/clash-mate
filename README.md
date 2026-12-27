# Clash Mate

Clash Mate 支持 Windows 和 macOS。连接指定 Wi-Fi 时，它会尝试关闭 Clash Verge Rev 的「系统代理」开关。Clash Verge Rev 可以继续运行，TUN 设置不受影响。

<img width="1920" alt="Clash Mate 浅色与深色模式及 macOS、Windows 界面演示" src="https://github.com/user-attachments/assets/e9425a47-e91e-41a6-85c2-2547281868e0" />

<details>
<summary><strong>观看完整演示视频（48 秒）</strong></summary>

https://github.com/user-attachments/assets/2ede59bb-16da-4c20-a39c-4d1cdfbf67b8

[下载原版演示视频（MP4，48 秒）](https://github.com/yu-yizhe/clash-mate/releases/download/v1.0.0/Clash.Mate.mp4)

</details>

## 下载与安装 · v1.0.0

| 系统 | 下载 | 安装 | 使用指南 |
| --- | --- | --- | --- |
| Windows 11 x64 | [Windows ZIP](https://github.com/yu-yizhe/clash-mate/releases/download/v1.0.0/ClashMate-Windows-x64-v1.0.0.zip) | 解压后双击 `ClashMate.exe`。 | [Windows 指南](Windows/) |
| macOS 13 或更高版本（Apple 芯片） | [macOS ZIP](https://github.com/yu-yizhe/clash-mate/releases/download/v1.0.0/Clash-Mate-1.0.0-macOS-arm64.zip) | 解压后将 `Clash Mate.app` 拖进「应用程序」并打开。 | [macOS 指南](macOS/) |

[查看所有版本](https://github.com/yu-yizhe/clash-mate/releases)

## 快速开始

1. 打开 Clash Verge Rev 首页，确保「系统代理」开关可见。
2. 打开 Clash Mate，按对应平台的指南设置 Wi-Fi 读取和开关控制权限，点击「重新检查」。
3. 点击「添加当前 Wi-Fi」或「手动添加 Wi-Fi」创建规则。Wi-Fi 名称区分大小写。

切换网络后，识别 Wi-Fi 和执行规则可能有短暂延迟。

## 源码与构建

| 平台 | v1.0.0 源码 | 构建与打包 |
| --- | --- | --- |
| Windows | [C# 源码](Windows/) | [Windows 构建说明](Windows/#源码与构建) |
| macOS | [Swift 源码](macOS/) | [macOS 构建说明](macOS/#源码与构建) |

源码采用 MIT 许可证。图标的署名见 [NOTICE](NOTICE)。
