using Microsoft.Win32;
using System;
using System.Diagnostics;

namespace Kil0bitSystemMonitor.Services
{
    /// <summary>
    /// Управляет автозапуском приложения через Планировщик задач Windows с повышенными правами (без UAC),
    /// чтобы при входе в систему сразу работали датчики БП и материнской платы.
    /// </summary>
    public static class StartupService
    {
        private const string AppName = "Kil0bitSystemMonitor";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static void SetStartup(bool enable)
        {
            // Очищаем устаревший ключ реестра Run, т.к. приложения с requireAdministrator из него не запускаются
            RemoveLegacyRegistryStartup();

            try
            {
                if (enable)
                {
                    string appPath = ProcessPath ?? Environment.ProcessPath ?? "";
                    if (string.IsNullOrEmpty(appPath)) return;

                    RunSchtasks($"/Create /TN \"{AppName}\" /TR \"\\\"{appPath}\\\" --startup\" /SC ONLOGON /RL HIGHEST /F");
                }
                else
                {
                    RunSchtasks($"/Delete /TN \"{AppName}\" /F");
                }
            }
            catch
            {
                // Не прерываем работу приложения при сбое настройки автозапуска
            }
        }

        private static void RemoveLegacyRegistryStartup()
        {
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, true);
                key?.DeleteValue(AppName, false);
            }
            catch
            {
                // Игнорируем отсутствие ключа
            }
        }

        private static void RunSchtasks(string arguments)
        {
            using var process = new Process();
            process.StartInfo.FileName = "schtasks.exe";
            process.StartInfo.Arguments = arguments;
            process.StartInfo.UseShellExecute = false;
            process.StartInfo.CreateNoWindow = true;
            process.StartInfo.RedirectStandardOutput = true;
            process.StartInfo.RedirectStandardError = true;
            process.Start();
            process.WaitForExit(3000);
        }

        private static string? ProcessPath => Process.GetCurrentProcess().MainModule?.FileName;
    }
}
