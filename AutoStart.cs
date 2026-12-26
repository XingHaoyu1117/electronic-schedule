using System;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ElectronicSchedule;

/// <summary>
/// 开机自动启动：同时维护当前用户 Run 注册表项和登录触发的计划任务。
/// 两种方式均不需要管理员权限；任意一种可用即可启动程序。
/// </summary>
internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "电子课表";
    private const string TaskName = "ElectronicSchedule_AutoStart";

    public static bool Enabled => RegistryEnabled || TaskExists();

    private static bool RegistryEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string value && value.Length > 0;
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                return false;
            }
        }
    }

    /// <summary>开启时尽量配置两种启动方式；关闭时尽量清理两种方式。</summary>
    public static bool Set(bool enabled, out string message)
    {
        bool registryOk = TrySetRegistry(enabled);
        bool taskOk = TrySetTask(enabled);

        if (enabled)
        {
            if (registryOk && taskOk)
            {
                message = "已启用注册表和计划任务两种开机启动方式。";
                return true;
            }

            if (registryOk || taskOk)
            {
                message = registryOk
                    ? "注册表启动已启用，但计划任务创建失败。程序仍可通过注册表启动；学校电脑策略可能限制计划任务。"
                    : "计划任务启动已启用，但注册表启动设置失败。程序仍可通过计划任务启动。";
                return true;
            }

            message = "注册表和计划任务均设置失败，可能受到学校电脑管理策略限制。";
            return false;
        }

        if (registryOk && taskOk)
        {
            message = "已关闭开机自动启动。";
            return true;
        }

        message = "部分启动配置未能删除。请检查学校电脑的启动权限或管理策略。";
        return false;
    }

    private static bool TrySetRegistry(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (key is null)
                return false;

            if (enabled)
                key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);

            return true;
        }
        catch (Exception ex)
        {
            Log.Write(ex);
            return false;
        }
    }

    private static bool TrySetTask(bool enabled)
    {
        try
        {
            if (!enabled && !TaskExists())
                return true;

            string executable = Application.ExecutablePath;
            if (enabled && !System.IO.File.Exists(executable))
                return false;

            if (enabled)
            {
                // ArgumentList 会正确处理 EXE 路径中的空格；/TR 内层引号由 schtasks 传给任务计划程序。
                return RunSchtasks("/Create", "/TN", TaskName, "/SC", "ONLOGON",
                    "/TR", "\"" + executable + "\"", "/RL", "LIMITED", "/F");
            }

            return RunSchtasks("/Delete", "/TN", TaskName, "/F");
        }
        catch (Exception ex)
        {
            Log.Write(ex);
            return false;
        }
    }

    private static bool TaskExists()
    {
        return RunSchtasks("/Query", "/TN", TaskName);
    }

    private static bool RunSchtasks(params string[] arguments)
    {
        try
        {
            string executable = System.IO.Path.Combine(
                Environment.SystemDirectory, "schtasks.exe");

            var start = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            foreach (string argument in arguments)
                start.ArgumentList.Add(argument);

            using var process = Process.Start(start);
            if (process is null)
                return false;

            if (!process.WaitForExit(10000))
            {
                process.Kill(entireProcessTree: true);
                return false;
            }

            // 读取输出，避免重定向管道占满；退出码是成功与否的判断依据。
            _ = process.StandardOutput.ReadToEnd();
            _ = process.StandardError.ReadToEnd();
            return process.ExitCode == 0;
        }
        catch (Exception ex)
        {
            Log.Write(ex);
            return false;
        }
    }
}
