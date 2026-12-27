# Clash Mate for macOS

[macOS ZIP](https://github.com/yu-yizhe/clash-mate/releases/download/v1.0.0/Clash-Mate-1.0.0-macOS-arm64.zip) · v1.0.0 · macOS 13 或更高版本（Apple 芯片）

解压后将 `Clash Mate.app` 拖进「应用程序」并打开。

## 使用说明

此版本使用临时签名，尚未经过 Apple 公证。macOS 可能会在首次打开时提示无法验证开发者。有关提示和处理方式，请参阅 [Apple 官方说明](https://support.apple.com/zh-cn/102445)。

1. 在「Wi‑Fi 读取」区域点击「定位设置」，允许 Clash Mate 读取当前 Wi‑Fi 名称。
2. 在「Clash 开关控制」区域点击「重新检查」，按需在系统设置的「辅助功能」中启用 Clash Mate。
3. 使用「添加当前 Wi‑Fi」或「手动添加 Wi‑Fi」创建规则。Wi‑Fi 名称区分大小写。
4. 如果找不到系统代理开关，请打开 Clash Verge Rev 首页，确保「系统代理」开关可见。右上角的书本按钮可以查看各项状态的说明。

规则在识别到 Wi‑Fi 后执行，切换网络时可能有短暂延迟。

## 源码与构建

在 Apple 芯片 Mac 上安装 Xcode 或 Command Line Tools，然后从仓库根目录运行以下命令。

```bash
bash macOS/build.sh
```

需要生成 ZIP 时，运行以下命令。打包脚本会重新编译应用并检查签名。

```bash
bash macOS/package.sh
```

应用输出至 `macOS/build/Clash Mate.app`，发布包为 `macOS/build/Clash-Mate-1.0.0-macOS-arm64.zip`。

[macOS 工程说明](ARCHITECTURE.md) · [许可证](../LICENSE) · [图标署名](../NOTICE)

[返回项目首页](../README.md)
