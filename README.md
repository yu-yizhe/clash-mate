# Clash Mate

Clash Mate 支持 Windows 和 macOS。连接指定 Wi-Fi 时，它会尝试关闭 Clash Verge Rev 的「系统代理」开关。Clash Verge Rev 可以继续运行，TUN 设置不受影响。

## 下载与安装 · v1.0.0

| 系统 | 下载 | 安装 |
| --- | --- | --- |
| Windows 11 x64 | [Windows ZIP](https://github.com/yu-yizhe/clash-mate/releases/download/v1.0.0/ClashMate-Windows-x64-v1.0.0.zip) | 解压后双击 `ClashMate.exe`。 |
| macOS 13 或更高版本（Apple 芯片） | [macOS ZIP](https://github.com/yu-yizhe/clash-mate/releases/download/v1.0.0/Clash-Mate-1.0.0-macOS-arm64.zip) | 解压后将 `Clash Mate.app` 拖进「应用程序」并打开。 |

[查看所有版本](https://github.com/yu-yizhe/clash-mate/releases)

## Windows 使用说明

1. 如果 Windows 提示需要定位权限，点击「定位设置」，开启定位服务并允许桌面应用访问位置，以便读取 Wi-Fi 名称。
2. 在 Clash Verge Rev 首页选中「系统代理」页签，确保开关可见，然后在 Clash Mate 点击「重新检查」。如果 Clash Verge Rev 以管理员身份运行且无法访问开关，请以相同权限重新打开 Clash Mate。
3. 点击「添加当前 Wi-Fi」或「手动添加 Wi-Fi」创建规则。名称区分大小写和空格。
4. 关闭窗口后，Clash Mate 会在系统托盘继续运行。要退出，请右键点击托盘图标，选择「退出 Clash Mate」。

**从 Clash Guard 升级**时，先从托盘退出旧版，再打开 Clash Mate。新版会载入已有规则、暂停状态和主题。

## macOS 使用说明

此版本使用临时签名，尚未经过 Apple 公证。macOS 可能会在首次打开时提示无法验证开发者。有关提示和处理方式，请参阅 [Apple 官方说明](https://support.apple.com/zh-cn/102445)。

1. 在「Wi‑Fi 读取」区域点击「定位设置」，允许 Clash Mate 读取当前 Wi‑Fi 名称。
2. 在「Clash 开关控制」区域点击「重新检查」，按需在系统设置的「辅助功能」中启用 Clash Mate。
3. 使用「添加当前 Wi‑Fi」或「手动添加 Wi‑Fi」创建规则。Wi‑Fi 名称区分大小写。
4. 如果找不到系统代理开关，请打开 Clash Verge Rev 首页，确保「系统代理」开关可见。右上角的书本按钮可以查看各项状态的说明。

规则在识别到 Wi‑Fi 后执行，切换网络时可能有短暂延迟。

## 从源码构建 macOS 版

当前主分支仅包含 macOS 版源码。Windows 用户可直接下载上方的 ZIP 包。

安装 Xcode 或 Command Line Tools 后，运行 `bash build.sh` 来构建应用，或运行 `bash package.sh` 来生成发布 ZIP。输出位于 `build/`。

源码采用 MIT 许可证。鱼图标的署名见 [NOTICE](NOTICE)。
