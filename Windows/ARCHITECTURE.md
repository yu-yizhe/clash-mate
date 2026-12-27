# Clash Mate for Windows

## Windows v1.0.0

Windows 11 x64 上的常驻托盘应用。连接到启用规则里的 Wi-Fi 时，如果 Clash Verge Rev 的「系统代理」开关已开启，就通过 Clash Verge Rev 本身关闭它。Clash 继续运行。离开该 Wi-Fi 后，由用户决定是否重新开启代理。设置页支持查看当前状态、添加当前 Wi-Fi、手动添加、暂停、恢复、修改和删除规则，以及选择登录时启动。

规则行为、状态说明和界面结构对齐 macOS v1.0.0。Windows 端采用 C#、Windows 11 内置的 .NET Framework 4.8 或更高版本和 WinForms，以当前用户权限在桌面会话中运行。 [macOS v1.0.0 README](https://github.com/yu-yizhe/clash-mate/blob/v1.0.0/README.md)

## 组件

| 组件 | 职责 |
| --- | --- |
| `TrayApplication` | 用 `NotifyIcon` 提供状态、设置和退出。设置窗口关闭后继续在托盘运行。同一用户的桌面会话只运行一个实例。 |
| `SettingsWindow` | 展示当前状态、诊断、规则列表和内置说明书。说明书使用相同的浅色或深色主题。 |
| `WifiMonitor` | 通过 Native Wi-Fi API 读取已连接接口的 SSID。监听 WLAN ACM 的连接和断开通知，在启动、唤醒和配置变更时重新读取，定期补查以覆盖漏报。 |
| `GuardEngine` | 分别读取定位权限与 Clash 运行权限。匹配启用的规则后才检查代理开关。在确认开关开启时请求关闭，随后复读状态。 |
| `ClashProcessAccess` | 比较同一 Windows 会话中 Clash Verge Rev 与当前进程的完整性级别，使权限判断独立于窗口和控件是否可见。 |
| `ClashVergeProxyControl` | 通过 Windows UI Automation 定位 Clash Verge Rev 的系统代理控件，读取开关状态并执行关闭。隐藏具体控件定位逻辑，便于适配不同版本。 |
| `RuleStore` | 将规则和暂停状态保存在 `%LOCALAPPDATA%\ClashGuard\settings.json`。旧配置中的规则默认启用。校验成功后原子替换文件，成功保存后再发布新规则。配置损坏时显示错误并停止执行规则，保留原文件。 |
| `WindowsProxySettings` | 开关关闭后，通过 Windows API 只读核验当前用户连接的代理服务器、配置脚本和自动检测状态。 |

`GuardEngine` 依赖 Wi-Fi 快照和代理控制接口，可以用替身验证行为。Windows 原生 API 调用集中在对应适配器中。升级沿用 Clash Guard 的规则目录、主题键、单实例锁和登录启动项名称。用户手动打开新版时，程序会更新旧版登录启动项中的可执行文件路径，并保留 Windows 对该启动项的启用状态。桌面快捷方式在用户点击创建时更新。

## Wi-Fi 规则与调度

- 快照取自 `WlanEnumInterfaces` 和 `WlanQueryInterface(wlan_intf_opcode_current_connection)`。通知只触发重查，判断以查询结果为准。Windows 可能因定位设置返回 `ERROR_ACCESS_DENIED`。在未读取到当前连接时，使用 `AppCapability.CheckAccess` 查询 `wiFiControl` 权限。系统无法提供明确结果时，权限状态留空。 [WLAN 通知](https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanregisternotification) · [Wi-Fi 访问与定位权限](https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes)
- SSID 按原始字节精确匹配，大小写和空格有意义。手动输入以 UTF-8 编码，长度为 1–32 字节。添加当前 Wi-Fi 时保存系统返回的原始字节，遇到无法按 UTF-8 显示的名称时以转义形式展示。
- 多个已连接 Wi-Fi 中任一个明确命中即执行，因为系统代理开关作用于整个用户会话。没有明确命中时保持当前代理状态。区分未连接、未命中、权限不足和读取失败。
- 启动、网络通知、唤醒、规则更新和补查定时器提交到同一个串行执行器。连接切换期间合并重复通知，操作开关前重新确认网络仍命中、控件仍为开启。停在命中网络时继续检查，以处理 Clash 稍后启动或用户重新开启代理的情况。

## 代理开关接入

应用通过 **Windows UI Automation 操作 Clash Verge Rev 首页**。首页开关会进入 Clash Verge Rev 的代理控制逻辑，应用配置、Windows 代理状态及相关更新由 Clash Verge Rev 负责。 [上游首页开关](https://github.com/clash-verge-rev/clash-verge-rev/blob/33aba37/src/components/shared/proxy-control-switches.tsx) · [上游代理控制](https://github.com/clash-verge-rev/clash-verge-rev/blob/33aba37/src-tauri/src/feat/proxy.rs)

1. 在当前桌面会话中定位 Clash Verge Rev 的窗口，并将查询范围限定在该应用的 UI Automation 树。优先使用目标版本确实暴露的稳定标识。只有控件标识或标签、控件类型和所在区域能够唯一确定系统代理开关时才继续。
2. 在独立于托盘 UI 的线程读取开关状态。若控件提供 `TogglePattern`，仅在 `On` 时调用一次 `Toggle()`。状态未知、目标不唯一或窗口不可访问时，显示具体原因。 [Microsoft TogglePattern 文档](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.togglepattern)
3. 请求后重新定位并读取开关，再核验 Windows 代理配置。若开关关闭但 Windows 仍配置代理服务器、配置脚本或自动检测，显示相应状态。若超时且无法确认开关状态，下一轮从重新读取开始。 [WinHTTP 当前用户代理配置](https://learn.microsoft.com/en-us/windows/win32/api/winhttp/nf-winhttp-winhttpgetieproxyconfigforcurrentuser)

兼容性取决于 Clash Verge Rev 发布版的可访问性树。Clash Verge Rev 2.4.4 的首页需要选中「系统代理」页签才会显示系统代理开关。遇到不可访问的页面时，提示用户恢复窗口并打开对应页签。 [Clash Verge Rev 2.4.4 首页页签实现](https://github.com/clash-verge-rev/clash-verge-rev/blob/v2.4.4/src/components/home/proxy-tun-card.tsx)

## 回归验证

1. **先验证真实开关。** 在 Windows 11 上对一个正式发布版确认简中、繁中、英文界面的控件定位及状态读取。分别验证手动代理和 Clash PAC 模式下的关闭结果，并确认 Clash 和 Mihomo 进程仍在运行。记录支持的 Clash Verge Rev 版本和窗口条件。
2. **接入 Wi-Fi 与规则。** 使用两个不同 SSID，验证进入命中网络、离开、快速切网、仅有线、双 Wi-Fi、撤回定位权限和睡眠恢复。重点验证从命中网络快速切走时不会沿用过期快照执行操作。
3. **验证升级与发布。** 确认旧版规则、暂停状态、主题和登录启动设置可继续使用。验证关闭设置窗口后仍在托盘运行、同一会话单实例和规则保存后重新检查。运行 `Windows\build.ps1 -Package` 生成 x64 ZIP。
