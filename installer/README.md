# Ranpin 安装程序

## 使用

1. 双击 `RanpinSetup.exe`，允许管理员权限（UAC）。
2. 安装位置固定为：`C:\Program Files\Ranpin`。
   - 这个位置与“启动时校准 Internet 时间”的受保护脚本目录一致。
3. 安装程序会检查：
   - Windows 是否为 64 位；
   - 是否安装 .NET 8（或更高版本）；缺失时会给出官方下载入口；
   - `w32tm.exe`、`wscript.exe`、PowerShell、Windows Time 服务是否存在；
   - 是否检测到 ClassIsland 插件目录。
4. 选择是否创建桌面快捷方式、是否安装 ClassIsland 插件、安装后是否启动。

安装完成后，开始菜单会出现「Ranpin 随机点名」和「卸载 Ranpin」。

## 静默安装

用于批量部署：

```bat
RanpinSetup.exe /S
```

- 静默安装不安装 ClassIsland 插件，但会把 `Ranpin.CI.cipx` 放进安装目录；
- 静默安装创建桌面快捷方式和开始菜单项；
- 运行中的 Ranpin 不会被强制结束；请先退出。

## 对时兼容性

- 安装路径固定为 `C:\Program Files\Ranpin`，对时脚本也会放在这里，普通用户不能改写；
- 首次在设置中开启「启动时校准 Internet 时间」时会弹一次 UAC，创建最高权限计划任务；
- 任务通过 `wscript.exe` 隐藏启动 PowerShell，不会闪控制台窗口；
- 对时完成后按原状态停止 Windows Time 服务；
- 目标电脑需要具备 `w32tm`、`wscript`、PowerShell 和 Windows Time 服务；安装器会提前检查并提示；
- 网络需要允许访问 `ntp.tencent.com` / `ntp.aliyun.com` 的 UDP 123 端口。

## 数据与卸载

- 用户数据仍在 `%AppData%\Ranpin`，升级或重新安装不会覆盖。
- 卸载时默认保留数据；也可以选择同时删除数据。
- 卸载会删除开始菜单/桌面快捷方式、ClassIsland 插件（如果由安装器安装）、对时任务和程序文件。

## .NET

Ranpin 不打包 .NET 运行时。如果目标电脑没有 .NET 8，安装器会给出官方下载入口：

`https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0`

安装完成后运行 `ranpin.exe`；启动器会再次检测，缺失时也会给出下载提示。
