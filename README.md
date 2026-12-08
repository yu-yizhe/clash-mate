# Clash Mate

Clash Mate 是一款 macOS 小工具。连接指定 Wi‑Fi 时，它会尝试关闭 Clash Verge Rev 的系统代理开关，Clash Verge Rev 可以继续运行。

## 安装

适用于 Apple 芯片 Mac，要求 macOS 13 或更新版本。请前往 [Releases](https://github.com/yu-yizhe/clash-mate/releases) 下载 macOS ZIP，解压后将 `Clash Mate.app` 拖进「应用程序」并打开。

此版本使用临时签名，尚未经过 Apple 公证。macOS 可能会在首次打开时提示无法验证开发者。有关提示和处理方式，请参阅 [Apple 官方说明](https://support.apple.com/zh-cn/102445)。

## 使用

1. 在「Wi‑Fi 读取」区域点击「定位设置」，允许 Clash Mate 读取当前 Wi‑Fi 名称。
2. 在「Clash 开关控制」区域点击「重新检查」，按需在系统设置的「辅助功能」中启用 Clash Mate。
3. 使用「添加当前 Wi‑Fi」或「手动添加 Wi‑Fi」创建规则。Wi‑Fi 名称区分大小写。
4. 如果找不到系统代理开关，请打开 Clash Verge Rev 首页，确保「系统代理」开关可见。右上角的书本按钮可以查看各项状态的说明。

目前检测的是 Clash Verge Rev 的系统代理开关。应用不会控制 TUN。规则在识别到 Wi‑Fi 后执行，切换网络时可能有短暂延迟。

## 构建

安装 Xcode 或 Command Line Tools 后，运行 `bash build.sh` 来构建应用，或运行 `bash package.sh` 来生成发布 ZIP。输出位于 `build/`。

源码采用 MIT 许可证。鱼图标的署名见 [NOTICE](NOTICE)。
