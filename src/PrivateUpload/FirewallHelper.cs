using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text.RegularExpressions;

namespace PrivateUpload;

internal static class FirewallHelper
{
    public static bool IsCurrentProcessAdmin()
    {
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static bool IsRuleConfigured(int port)
    {
        try
        {
            (int code, string stdout) = RunNetsh("advfirewall firewall show rule name=\"" + AppInfo.FirewallRuleName + "\"");
            if (code != 0) return false;

            // netsh 的输出文字会随系统语言变化，不同运行环境下还可能存在控制台编码差异。
            // 这里只依赖不会翻译的字段：规则名、LocalSubnet、端口数字。
            // 规则由本程序以固定名称创建，端口与 LocalSubnet 同时匹配即认为是本程序放行的规则。
            bool nameMatched = stdout.IndexOf(AppInfo.FirewallRuleName, StringComparison.OrdinalIgnoreCase) >= 0;
            bool remoteMatched = stdout.IndexOf("LocalSubnet", StringComparison.OrdinalIgnoreCase) >= 0;
            bool portMatched = Regex.IsMatch(stdout, @"(?<!\d)" + port + @"(?!\d)");
            bool ok = nameMatched && remoteMatched && portMatched;
            if (!ok)
            {
                Log.Write("firewall check failed: code=" + code + " name=" + nameMatched + " remote=" + remoteMatched + " port=" + portMatched + " output=" + stdout.Replace("\r", " ").Replace("\n", " "));
            }
            return ok;
        }
        catch
        {
            return false;
        }
    }

    public static bool Apply(int port)
    {
        try
        {
            RunNetsh("advfirewall firewall delete rule name=\"" + AppInfo.FirewallRuleName + "\"");
            (int code, _) = RunNetsh(
                "advfirewall firewall add rule name=\"" + AppInfo.FirewallRuleName + "\" " +
                "dir=in action=allow protocol=TCP localport=" + port +
                " remoteip=localsubnet profile=any enable=yes");
            return code == 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>已提权时直接应用；普通权限时通过 UAC 启动自身助手。</summary>
    public static bool ApplyWithElevation(int port)
    {
        if (IsCurrentProcessAdmin()) return Apply(port);
        return RequestElevatedApply(port) == 0;
    }

    public static int RequestElevatedApply(int port)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = AppInfo.ExePath,
                Arguments = "--apply-firewall " + port.ToString(),
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using Process process = Process.Start(psi);
            if (process == null) return -1;
            process.WaitForExit();
            return process.ExitCode;
        }
        catch
        {
            return -1;
        }
    }

    private static (int Code, string StdOut) RunNetsh(string arguments)
    {
        var psi = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "netsh.exe"),
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = new Process { StartInfo = psi };
        process.Start();
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, stdout + stderr);
    }
}
