using System.Diagnostics;
using System.Security;
using System.Text;

namespace Ranpin.Core;

public static class TimeSyncInstaller
{
    private const string TaskNameBase = "RanpinTimeSync";

    public static string TaskName => Program.HasArg("--dev") ? TaskNameBase + "Dev" : TaskNameBase;

    public static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Program.HasArg("--dev") ? "Ranpin-Dev" : "Ranpin",
        "time-sync.log");

    private static string InstallFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ranpin");

    private static string ScriptPath => Path.Combine(InstallFolder, "time-sync.ps1");

    private static string WrapperPath => Path.Combine(InstallFolder, "time-sync.vbs");

    public static async Task<bool> EnsureTaskAsync()
    {
        if (TaskExists() && TaskUsesWrapper())
        {
            return true;
        }

        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            return false;
        }

        var arguments = "--install-time-sync" + (Program.HasArg("--dev") ? " --dev" : "");
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = AppContext.BaseDirectory
            };
            using var process = Process.Start(psi);
            if (process == null)
            {
                return false;
            }

            await Task.Run(() => process.WaitForExit());
            return process.ExitCode == 0 && TaskExists();
        }
        catch
        {
            // 用户取消 UAC，或系统拒绝创建计划任务。
            return false;
        }
    }

    public static void TryRun()
    {
        if (!App.State.Data.Settings.TimeSyncEnabled || !TaskExists())
        {
            return;
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = SchtasksPath,
                Arguments = $"/run /tn \"{TaskName}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            Process.Start(psi)?.Dispose();
        }
        catch
        {
            // 静默失败，不打断启动。
        }
    }

    // 由 --install-time-sync 以管理员身份运行；创建最高权限计划任务。
    public static bool Install()
    {
        try
        {
            Directory.CreateDirectory(InstallFolder);
            File.WriteAllText(ScriptPath, TimeSyncScript, new UTF8Encoding(true));
            File.WriteAllText(WrapperPath, BuildWrapper(), Encoding.ASCII);

            var xml = BuildTaskXml();
            var path = Path.Combine(Path.GetTempPath(), "ranpin-time-task-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(path, xml, Encoding.Unicode);

                var psi = new ProcessStartInfo
                {
                    FileName = SchtasksPath,
                    Arguments = $"/create /tn \"{TaskName}\" /xml \"{path}\" /f",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using var process = Process.Start(psi);
                if (process == null)
                {
                    return false;
                }

                process.WaitForExit();
                return process.ExitCode == 0;
            }
            finally
            {
                try
                {
                    File.Delete(path);
                }
                catch
                {
                    // 临时文件清理由系统负责。
                }
            }
        }
        catch
        {
            return false;
        }
    }

    private static bool TaskUsesWrapper()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = SchtasksPath,
                Arguments = $"/query /tn \"{TaskName}\" /xml ONE",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardOutput = true
            };
            using var process = Process.Start(psi);
            if (process == null)
            {
                return false;
            }

            var xml = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(4000))
            {
                return false;
            }

            return process.ExitCode == 0 &&
                   xml.Contains("time-sync.vbs", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool TaskExists()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = SchtasksPath,
                Arguments = $"/query /tn \"{TaskName}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            using var process = Process.Start(psi);
            if (process == null)
            {
                return false;
            }

            if (!process.WaitForExit(4000))
            {
                return false;
            }

            return process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private static string BuildTaskXml()
    {
        var user = SecurityElement.Escape(
            Environment.UserDomainName + "\\" + Environment.UserName);
        var wscript = SecurityElement.Escape(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "wscript.exe"));
        var arguments = SecurityElement.Escape("//B //Nologo \"" + WrapperPath + "\"");

        return $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Author>{user}</Author>
    <Description>Ranpin 启动时校准 Internet 时间</Description>
  </RegistrationInfo>
  <Triggers />
  <Principals>
    <Principal id=""Author"">
      <UserId>{user}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>false</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>true</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT5M</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{wscript}</Command>
      <Arguments>{arguments}</Arguments>
    </Exec>
  </Actions>
</Task>";
    }

    private static string BuildWrapper()
    {
        var script = ScriptPath.Replace("\"", "\"\"");
        return "Option Explicit\r\n" +
               "Dim shell\r\n" +
               "Set shell = CreateObject(\"WScript.Shell\")\r\n" +
               "shell.Run \"powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File \"\""
               + script + "\"\"\", 0, True\r\n";
    }

    private static string SchtasksPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System),
        "schtasks.exe");

    private const string TimeSyncScript = """
$ErrorActionPreference = 'Continue'
$logDir = Join-Path $env:APPDATA 'Ranpin'
New-Item -ItemType Directory -Path $logDir -Force | Out-Null
$log = Join-Path $logDir 'time-sync.log'
function Write-Log([string]$text) {
    try { Add-Content -LiteralPath $log -Value ('[{0}] {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $text) -Encoding UTF8 } catch {}
}
Write-Log '--- time sync start ---'
$service = Get-Service -Name w32time -ErrorAction SilentlyContinue
if ($null -eq $service) { Write-Log 'w32time service not found'; exit 1 }
$wasRunning = $service.Status -eq 'Running'
$originalStartType = $service.StartType
if ($originalStartType -eq 'Disabled') { Set-Service w32time -StartupType Manual }
$exitCode = 0
try {
    & reg.exe add 'HKLM\SYSTEM\CurrentControlSet\Services\W32Time\Config' /v MaxPosPhaseCorrection /t REG_DWORD /d 0xffffffff /f 2>&1 | Out-Null
    & reg.exe add 'HKLM\SYSTEM\CurrentControlSet\Services\W32Time\Config' /v MaxNegPhaseCorrection /t REG_DWORD /d 0xffffffff /f 2>&1 | Out-Null
    if ((Get-Service w32time).Status -ne 'Running') { Start-Service w32time -ErrorAction Stop }
    $config = & w32tm.exe /config '/manualpeerlist:ntp.tencent.com,0x8 ntp.aliyun.com,0x2' /syncfromflags:manual /update 2>&1
    Write-Log ('config: ' + ($config -join ' '))
    Restart-Service w32time -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    $resync = & w32tm.exe /resync /force 2>&1
    $exitCode = $LASTEXITCODE
    if (($resync -join ' ') -match '没有可用的时间数据|no time data' -or $exitCode -ne 0) {
        Start-Sleep -Seconds 3
        $resync = & w32tm.exe /resync /force 2>&1
        $exitCode = $LASTEXITCODE
    }
    Write-Log ('resync exit=' + $exitCode + ': ' + ($resync -join ' '))
}
catch {
    $exitCode = 3
    Write-Log ('error: ' + $_.Exception.Message)
}
finally {
    if ($originalStartType -eq 'Disabled') { Set-Service w32time -StartupType Disabled -ErrorAction SilentlyContinue }
    if (-not $wasRunning) { Stop-Service w32time -Force -ErrorAction SilentlyContinue }
    Write-Log '--- time sync end ---'
}
exit $exitCode
""";
}
