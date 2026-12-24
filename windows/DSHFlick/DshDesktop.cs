using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DSHFlick
{
    /// <summary>
    /// Windows-side equivalents of the macOS DSHDesktop helper: detect whether a
    /// real DSH window is on screen (used for approval auto-popups) and ask the
    /// desktop shell to focus or recreate its main window via its dsh:// protocol.
    /// </summary>
    public static class DshDesktop
    {
        public static bool HasVisibleWindow()
        {
            var pids = DshProcessIds();
            if (pids.Count == 0) return false;
            var visible = false;
            NativeMethods.EnumWindows((hwnd, lparam) =>
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (!pids.Contains((int)pid)) return true;
                if (!NativeMethods.IsWindowVisible(hwnd)) return true;
                if (NativeMethods.IsIconic(hwnd)) return true;
                NativeMethods.RECT rect;
                if (!NativeMethods.GetWindowRect(hwnd, out rect)) return true;
                if (rect.Width >= 200 && rect.Height >= 100)
                {
                    visible = true;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return visible;
        }

        /// <summary>
        /// Ask the running desktop shell to show/focus its primary window. DSH
        /// registers the dsh:// protocol and handles dsh://open by focusing (or
        /// recreating) the main window, exactly as the macOS build does.
        /// </summary>
        public static bool ActivateOrLaunch()
        {
            var protocolStarted = false;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "dsh://open",
                    UseShellExecute = true,
                });
                protocolStarted = true;
            }
            catch (Exception error)
            {
                Log("could not open dsh://open: " + error.Message);
            }

            // Also try the window directly. This covers shells where the protocol
            // handler was not registered, and restores a minimized/hidden window.
            var hwnd = FindDshWindow();
            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
                NativeMethods.SetForegroundWindow(hwnd);
                return true;
            }
            return protocolStarted;
        }

        private static IntPtr FindDshWindow()
        {
            var pids = DshProcessIds();
            if (pids.Count == 0) return IntPtr.Zero;
            var best = IntPtr.Zero;
            var bestArea = 0;
            NativeMethods.EnumWindows((hwnd, lparam) =>
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (!pids.Contains((int)pid)) return true;
                NativeMethods.RECT rect;
                if (!NativeMethods.GetWindowRect(hwnd, out rect)) return true;
                if (rect.Width < 200 || rect.Height < 100) return true;
                var area = rect.Width * rect.Height;
                if (area > bestArea)
                {
                    bestArea = area;
                    best = hwnd;
                }
                return true;
            }, IntPtr.Zero);
            return best;
        }

        private static HashSet<int> DshProcessIds()
        {
            var ids = new HashSet<int>();
            var self = Process.GetCurrentProcess().Id;
            Process[] processes;
            try
            {
                processes = Process.GetProcesses();
            }
            catch
            {
                return ids;
            }
            foreach (var process in processes)
            {
                try
                {
                    if (process.Id == self) continue;
                    var name = process.ProcessName ?? "";
                    if (name.IndexOf("dshflick", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (name.IndexOf("deepseek", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("dsh", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        ids.Add(process.Id);
                    }
                }
                catch
                {
                    // A process can exit while it is being inspected.
                }
                finally
                {
                    process.Dispose();
                }
            }
            return ids;
        }

        private static void Log(string message)
        {
            try { Console.Error.WriteLine("[DSHFlick] " + message); } catch { }
        }
    }
}
