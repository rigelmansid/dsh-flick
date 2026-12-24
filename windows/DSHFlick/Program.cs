using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace DSHFlick
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Contains("--version"))
            {
                var version = typeof(Program).Assembly.GetName().Version;
                MessageBox.Show(
                    "DSH Flick " + version.Major + "." + version.Minor + "." + version.Build + "\nWindows 10 system tray companion for DeepSeek Harness",
                    "DSH Flick",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (sender, eventArgs) => Log("unhandled UI exception: " + eventArgs.Exception);
            AppDomain.CurrentDomain.UnhandledException += (sender, eventArgs) => Log("unhandled exception: " + eventArgs.ExceptionObject);

            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\DSHFlick.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    Log("another instance is already running; exiting (exit 0)");
                    return 0;
                }

                var managed = args.Contains("--managed");
                var showPanelOnStart = args.Contains("--show-native-panel") || args.Contains("--show-panel");
                try
                {
                    using (var context = new TrayAppContext(managed, showPanelOnStart))
                    {
                        Application.Run(context);
                    }
                }
                catch (Exception error)
                {
                    Log("fatal: " + error);
                    try
                    {
                        MessageBox.Show(
                            error.Message,
                            "DSH Flick",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                    }
                    catch
                    {
                        // Nothing more we can do without a working window station.
                    }
                    return 1;
                }
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        private static void Log(string message)
        {
            try { Console.Error.WriteLine("[DSHFlick] " + message); } catch { }
        }
    }
}
