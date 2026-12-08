using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MouseKeyb;

/// <summary>
/// Best-effort screen brightness adjuster using DDC/CI with a silent WMI fallback for laptops.
/// </summary>
public static class BrightnessService
{
    private const uint MONITOR_DEFAULTTOPRIMARY = 1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorBrightness(IntPtr hMonitor, out uint pdwMinimumBrightness, out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

    /// <summary>
    /// Adjusts screen brightness by the given percentage delta (e.g. +10 or -10). Fails silently if unsupported.
    /// </summary>
    public static void Adjust(int deltaPercent)
    {
        Task.Run(() =>
        {
            if (TryAdjustViaDdcCi(deltaPercent))
            {
                return;
            }
            TryAdjustViaWmiFallback(deltaPercent);
        });
    }

    private static bool TryAdjustViaDdcCi(int deltaPercent)
    {
        try
        {
            IntPtr hMonitor = MonitorFromWindow(GetForegroundWindow(), MONITOR_DEFAULTTOPRIMARY);
            if (hMonitor == IntPtr.Zero || !GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out uint count) || count == 0)
            {
                return false;
            }

            var monitors = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, monitors))
            {
                return false;
            }

            try
            {
                bool anyUpdated = false;
                foreach (var monitor in monitors)
                {
                    if (!GetMonitorBrightness(monitor.hPhysicalMonitor, out uint min, out uint current, out uint max) || max <= min)
                    {
                        continue;
                    }
                    int step = Math.Max(1, (int)Math.Round((max - min) * (Math.Abs(deltaPercent) / 100.0)));
                    int target = deltaPercent >= 0 ? (int)current + step : (int)current - step;
                    uint clamped = (uint)Math.Clamp(target, (int)min, (int)max);
                    if (SetMonitorBrightness(monitor.hPhysicalMonitor, clamped))
                    {
                        anyUpdated = true;
                    }
                }
                return anyUpdated;
            }
            finally
            {
                DestroyPhysicalMonitors(count, monitors);
            }
        }
        catch (Exception ex)
        {
            StructuredLogger.LogInfo($"DDC/CI brightness unavailable: {ex.Message}");
            return false;
        }
    }

    private static void TryAdjustViaWmiFallback(int deltaPercent)
    {
        try
        {
            string script = $"$b = (Get-CimInstance -Namespace root/WMI -ClassName WmiMonitorBrightness | Select-Object -First 1); " +
                            $"if ($b) {{ $n = [Math]::Max(0, [Math]::Min(100, $b.CurrentBrightness + ({deltaPercent}))); " +
                            $"(Get-CimInstance -Namespace root/WMI -ClassName WmiMonitorBrightnessMethods | Select-Object -First 1) | Invoke-CimMethod -MethodName WmiSetBrightness -Arguments @{{Timeout=1; Brightness=$n}} | Out-Null }}";

            var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -WindowStyle Hidden -Command \"{script}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            };
            using var proc = Process.Start(psi);
            proc?.WaitForExit(2000);
        }
        catch (Exception ex)
        {
            StructuredLogger.LogInfo($"WMI brightness fallback unavailable: {ex.Message}");
        }
    }
}
