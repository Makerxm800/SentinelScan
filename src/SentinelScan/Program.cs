using System;
using Avalonia;

namespace SentinelScan
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            // Linux is not a supported platform; the env flag exists only so the
            // real UI can be run for screenshots/proof on a Linux build machine.
            bool linuxProof = Environment.GetEnvironmentVariable("SENTINELSCAN_ALLOW_LINUX_PROOF") == "1";
            if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS() && !linuxProof)
            {
                Console.Error.WriteLine("SentinelScan Desktop supports Windows and macOS only.");
                return 1;
            }

            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        public static AppBuilder BuildAvaloniaApp()
        {
            return AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace();
        }
    }
}
