# Clash Mate for macOS 工程说明

## 应用与规则

[main.swift](main.swift) 中的 `Guard` 负责应用生命周期、菜单和规则管理。应用通过 CoreWLAN 读取当前 Wi-Fi 名称，使用 CoreLocation 处理定位权限，并通过 UserDefaults 保存规则和偏好设置。

## 代理控制

匹配规则后，`closeProxy(for:on:)` 使用 macOS 辅助功能接口查找 Clash Verge Rev 的系统代理开关。定位权限用于读取 Wi-Fi 名称，辅助功能权限用于访问开关，两项权限需要分别设置。

`verifySystemProxy(on:settlingDelay:)` 在等待系统设置生效后核验代理状态。核验时会再次检查当前 Wi-Fi 名称，避免把旧网络的结果显示在新网络上。

## 构建与打包

- [build.sh](build.sh) 用 Swift 编译器构建应用，将 [Info.plist](Info.plist)、图标和仓库根目录的许可证及署名文件放入应用包，再进行临时签名。
- [clt-overlay.yaml](clt-overlay.yaml) 用于处理部分 Command Line Tools 安装中重复的 Swift 模块映射。
- [package.sh](package.sh) 读取应用版本，验证签名，并按版本和 CPU 架构生成 ZIP。

[返回 macOS 指南](README.md)
