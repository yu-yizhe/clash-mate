# Clash Mate for Windows

[Windows ZIP](https://github.com/yu-yizhe/clash-mate/releases/download/v1.0.0/ClashMate-Windows-x64-v1.0.0.zip) · v1.0.0 · Windows 11 x64

解压后双击 `ClashMate.exe`。

## 使用说明

1. 如果 Windows 提示需要定位权限，点击「定位设置」，开启定位服务并允许桌面应用访问位置，以便读取 Wi-Fi 名称。
2. 在 Clash Verge Rev 首页选中「系统代理」页签，确保开关可见，然后在 Clash Mate 点击「重新检查」。如果 Clash Verge Rev 以管理员身份运行且无法访问开关，请以相同权限重新打开 Clash Mate。
3. 点击「添加当前 Wi-Fi」或「手动添加 Wi-Fi」创建规则。名称区分大小写和空格。
4. 关闭窗口后，Clash Mate 会在系统托盘继续运行。要退出，请右键点击托盘图标，选择「退出 Clash Mate」。

**从 Clash Guard 升级**时，先从托盘退出旧版，再打开 Clash Mate。新版会载入已有规则、暂停状态和主题。

离开规则指定的 Wi-Fi 后，你可以自行决定是否重新开启代理。

## 源码与构建

Windows v1.0.0 源码、图标资源和 `build.ps1` 位于本目录。构建需要 Windows 11 x64 和系统自带的 .NET Framework 4.8 或更高版本。构建脚本使用系统的 C# 编译器和 .NET Framework 程序集。运行及测试代理控制时需要 Clash Verge Rev。

在仓库根目录打开 PowerShell，运行以下命令构建程序。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Windows\build.ps1
```

需要生成可分发的 ZIP 时，添加 `-Package`。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Windows\build.ps1 -Package
```

程序输出至 `dist\ClashMate.exe`，发布包为 `dist\ClashMate-Windows-x64-v1.0.0.zip`。使用 `-OutputDirectory` 可以指定输出目录。程序首次保存规则时，会在当前用户的 `%LOCALAPPDATA%\ClashGuard\settings.json` 中建立配置。

[Windows 工程说明](ARCHITECTURE.md) · [许可证](../LICENSE) · [图标署名](../NOTICE)

[返回项目首页](../README.md)
