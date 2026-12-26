using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SOptimization;

internal static class GamingTools
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private class MemoryStatus
    {
        public uint Length = (uint)Marshal.SizeOf<MemoryStatus>();
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus status);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    private static long lastIdle, lastKernel, lastUser;
    private static bool hasCpuSample;

    public static string GetTelemetry()
    {
        var mem = new MemoryStatus();
        var memoryText = GlobalMemoryStatusEx(mem)
            ? $"RAM: {(mem.TotalPhysical - mem.AvailablePhysical) / 1024d / 1024 / 1024:0.0} / {mem.TotalPhysical / 1024d / 1024 / 1024:0.0} GB ({mem.MemoryLoad}%)"
            : "RAM: недоступно";

        string cpuText = "CPU: измерение...";
        if (GetSystemTimes(out long idle, out long kernel, out long user))
        {
            if (hasCpuSample)
            {
                long total = (kernel - lastKernel) + (user - lastUser);
                long idleDelta = idle - lastIdle;
                if (total > 0) cpuText = $"CPU: {Math.Clamp(100d * (total - idleDelta) / total, 0, 100):0}%";
            }
            lastIdle = idle; lastKernel = kernel; lastUser = user; hasCpuSample = true;
        }

        var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        return $"{cpuText}    {memoryText}    Аптайм: {uptime.Days}д {uptime.Hours:00}:{uptime.Minutes:00}";
    }

    public static async Task<string> FlushDnsAsync()
    {
        using var p = new Process
        {
            StartInfo = new ProcessStartInfo("ipconfig.exe", "/flushdns")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true }
        };
        p.Start();
        var output = await p.StandardOutput.ReadToEndAsync();
        output += await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        if (p.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(output) ? "ipconfig завершился с ошибкой." : output.Trim());
        return output.Trim();
    }

    public static void OpenStartupSettings() => Open("ms-settings:startupapps");
    public static void OpenStorageSettings() => Open("ms-settings:storagesense");
    public static void OpenNetworkSettings() => Open("ms-settings:network-status");
    public static void OpenGameDvrSettings() => Open("ms-settings:gaming-gamedvr");
    public static void OpenGraphicsSettings() => Open("ms-settings:display-advancedgraphics");
    public static void OpenTaskManager() => Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true });
    public static void OpenResourceMonitor() => Process.Start(new ProcessStartInfo("resmon.exe") { UseShellExecute = true });
    public static void OpenDiskCleanup() => Process.Start(new ProcessStartInfo("cleanmgr.exe") { UseShellExecute = true });
    public static void OpenSystemInfo() => Process.Start(new ProcessStartInfo("msinfo32.exe") { UseShellExecute = true });

    private static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
}

internal sealed class ProcessManagerForm : Form
{
    private readonly ListView list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 2500 };

    public ProcessManagerForm()
    {
        Text = "S Optimization · Игровые процессы";
        Size = new Size(780, 560);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(17, 20, 28);
        ForeColor = Color.White;
        list.BackColor = Color.FromArgb(25, 30, 40);
        list.ForeColor = Color.White;
        list.Columns.Add("Процесс", 230);
        list.Columns.Add("PID", 80);
        list.Columns.Add("Память", 120);
        list.Columns.Add("Приоритет", 150);
        Controls.Add(list);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(8), BackColor = Color.FromArgb(17, 20, 28) };
        var refresh = new Button { Text = "Обновить", Width = 120, Height = 36 };
        refresh.Click += (_, _) => RefreshProcesses();
        var priority = new Button { Text = "Приоритет: выше обычного", Width = 220, Height = 36 };
        priority.Click += (_, _) => SetSelectedPriority();
        bottom.Controls.Add(refresh);
        bottom.Controls.Add(priority);
        Controls.Add(bottom);
        refreshTimer.Tick += (_, _) => RefreshProcesses();
        Shown += (_, _) => { RefreshProcesses(); refreshTimer.Start(); };
        FormClosed += (_, _) => refreshTimer.Stop();
    }

    private void RefreshProcesses()
    {
        var selectedPid = list.SelectedItems.Count > 0 && int.TryParse(list.SelectedItems[0].SubItems[1].Text, out var oldPid) ? oldPid : -1;
        list.BeginUpdate();
        list.Items.Clear();
        var processes = Process.GetProcesses();
        try
        {
            var rows = new List<(Process Process, long Memory)>();
            foreach (var process in processes)
            {
                try { rows.Add((process, process.WorkingSet64)); }
                catch { }
            }
            foreach (var row in rows.OrderByDescending(x => x.Memory).Take(100))
            {
                try
                {
                    var item = new ListViewItem(row.Process.ProcessName);
                    item.SubItems.Add(row.Process.Id.ToString());
                    item.SubItems.Add($"{row.Memory / 1024d / 1024:0} MB");
                    item.SubItems.Add(row.Process.PriorityClass.ToString());
                    if (row.Process.Id == selectedPid) item.Selected = true;
                    list.Items.Add(item);
                }
                catch { }
            }
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
            list.EndUpdate();
        }
    }

    private void SetSelectedPriority()
    {
        if (list.SelectedItems.Count == 0) return;
        if (!int.TryParse(list.SelectedItems[0].SubItems[1].Text, out var pid)) return;
        try
        {
            using var p = Process.GetProcessById(pid);
            p.PriorityClass = ProcessPriorityClass.AboveNormal;
            MessageBox.Show($"Для процесса {p.ProcessName} установлен приоритет AboveNormal. Не используй RealTime: он может зависать Windows.", "S Optimization", MessageBoxButtons.OK, MessageBoxIcon.Information);
            RefreshProcesses();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось изменить приоритет: " + ex.Message, "S Optimization", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
