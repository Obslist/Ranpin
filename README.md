# Ranpin

轻量课堂随机点名 / 闪抽工具，Avalonia UI + C#，带 ClassIsland 联动插件。

## 目录

```text
ranpin/
  src/Ranpin/                 主程序（net8.0 + Avalonia 11，输出 Ranpin.App.exe）
  src/Ranpin.ClassIsland/     ClassIsland 2.1 插件（net8.0-windows）
  launcher/Launcher.cs        .NET 检查启动器（用系统 .NET Framework 编译成 ranpin.exe）
  tools/make_icon.py          图标生成脚本
```

## 构建

使用用户目录下的 .NET 8 SDK（本机为 `C:\Users\2408\.dotnet\dotnet.exe`，不在 PATH 中）：

```powershell
$dotnet = "$env:USERPROFILE\.dotnet\dotnet.exe"

# 主程序（调试）
& $dotnet build .\src\Ranpin\Ranpin.csproj -c Debug -m:1

# 主程序：框架依赖、多文件（不包含 .NET 运行时）
& $dotnet publish .\src\Ranpin\Ranpin.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -m:1

# ClassIsland 插件（需要引用本机 8.0.22 的 System.IO.Pipes.AccessControl.dll）
& $dotnet build .\src\Ranpin.ClassIsland\Ranpin.ClassIsland.csproj -c Release -m:1

# 启动器（使用 Windows 自带的 .NET Framework 4.x 编译器，不依赖 .NET 8）
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe `
  /out:.\launcher\bin\ranpin.exe /win32icon:.\src\Ranpin\Assets\ranpin.ico `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll .\launcher\Launcher.cs
```

发布目录：`src/Ranpin/bin/Release/net8.0/win-x64/publish/`。把 `launcher/bin/ranpin.exe` 复制进去，即为完整程序文件夹（约 24MB、33 个文件）。

## 启动参数

```powershell
.\ranpin.exe --show-main       # 通过启动器启动并显示主界面
.\ranpin.exe --show-settings
.\ranpin.exe --show-overlay
.\ranpin.exe --show-menu
.\ranpin.exe --no-overlay      # 开发测试：不自动显示悬浮窗
.\Ranpin.App.exe --dev --show-main   # 绕过启动器直接跑主程序（开发）
.\Ranpin.App.exe --selftest          # 核心逻辑自测
```

## 数据

- 正式：`%AppData%\Ranpin\data.json`
- 开发（`--dev`）：`%AppData%\Ranpin-Dev\data.json`
- 崩溃日志：`%AppData%\Ranpin\crash.log`
- 联动日志：`%AppData%\Ranpin\classisland.log`
- 插件日志：`%LOCALAPPDATA%\Ranpin\plugin.log`

## 说明

- 启动器 `ranpin.exe` 负责检查 .NET 8+；缺失时显示中文提示并打开官方下载页。
- 主程序每次启动都会重置所有班级的抽取轮次（不清空次数/权重）；主界面另有「重置」按钮。
- ClassIsland 管理员启动时，插件通过本机文件邮箱 `%LOCALAPPDATA%\Ranpin\bridge` 与普通权限的 Ranpin 通信；连续闪抽会取消上一条通知并立即刷新。
- Ranpin 通常比 ClassIsland 启动更快，为避免沿用旧课表：ClassIsland 启动时由插件主动向 Ranpin 推送一次当日课表（只尝试一次，失败仅写日志不重试）；连接正常后 Ranpin 每 10 分钟再向 ClassIsland 拉取一次当日课表。
- 名单数据采用原子写入并刷盘，每次保存同步维护一份有效备份 `data.json.bak`；若主文件损坏，启动时会自动回退到备份，并把损坏文件另存为 `data.json.corrupt-*`。
- 界面图标使用 Avalonia 矢量 Path（SVG path 数据），没有引入额外 SVG 渲染包。
- 主程序依赖只有 Avalonia + FluentTheme，没有 MVVM 框架、DataGrid、ClosedXML 等重型库。
