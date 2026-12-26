using Microsoft.Win32;
using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;
using System.Drawing;
using System.Runtime.InteropServices;

namespace SOptimization;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

public sealed class MainForm : Form
{
    private readonly Color bg = Color.FromArgb(13, 16, 23);
    private readonly Color panel = Color.FromArgb(24, 28, 37);
    private readonly Color blue = Color.FromArgb(69, 137, 246);
    private readonly Color muted = Color.FromArgb(150, 160, 178);
    private readonly RichTextBox log = new();
    private readonly Label status = new();
    private readonly Label telemetry = new();
    private readonly System.Windows.Forms.Timer telemetryTimer = new() { Interval = 1000 };
    private readonly Dictionary<string, CheckBox> switches = new();
    private readonly string backupPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SOptimization", "backup.json");

    private const string GameBarKey = @"Software\Microsoft\GameBar";
    private const string AdsKey = @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo";

    public MainForm()
    {
        Text = "S Optimization · 1.0";
        MinimumSize = new Size(920, 650);
        Size = new Size(1280, 850);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = bg;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        BuildUi();
        telemetry.Text = GamingTools.GetTelemetry();
        telemetryTimer.Tick += (_, _) => telemetry.Text = GamingTools.GetTelemetry();
        telemetryTimer.Start();
        FormClosed += (_, _) => telemetryTimer.Stop();
        WriteLog("INFO", "Программа готова к работе.");
        WriteLog("INFO", IsAdministrator() ? "Права администратора: есть." : "Запущено без прав администратора. Для точки восстановления и системных действий перезапустите от имени администратора.");
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14), BackColor = bg };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill, BackColor = panel, Padding = new Padding(22) };
        var logo = new Label { Text = "S", Font = new Font("Segoe UI", thirtyValue(), FontStyle.Bold), ForeColor = blue, AutoSize = true, Location = new Point(14, 14) };
        header.Controls.Add(logo);
        header.Controls.Add(new Label { Text = "S Optimization", Font = new Font("Segoe UI", 29, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(92, 12) });
        header.Controls.Add(new Label { Text = "Безопасные настройки Windows для игр — в один клик", Font = new Font("Segoe UI", 12), ForeColor = muted, AutoSize = true, Location = new Point(96, 65) });
        var license = new Label { Text = "● Локальная версия", ForeColor = Color.FromArgb(113, 220, 157), BackColor = Color.FromArgb(30, 55, 43), AutoSize = true, Padding = new Padding(12, 8, 12, 8), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        header.Controls.Add(license);
        telemetry.ForeColor = Color.FromArgb(180, 195, 218);
        telemetry.Font = new Font("Consolas", 9);
        telemetry.AutoSize = true;
        telemetry.Location = new Point(96, 91);
        header.Controls.Add(telemetry);
        header.Resize += (_, _) => license.Location = new Point(header.Width - license.Width - 20, 35);
        root.Controls.Add(header, 0, 0);

        var middle = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = bg, Padding = new Padding(0, 12, 0, 10) };
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        root.Controls.Add(middle, 0, 1);

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = bg };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        middle.Controls.Add(left, 0, 0);

        var settings = new Panel { Dock = DockStyle.Fill, BackColor = panel, Padding = new Padding(20) };
        left.Controls.Add(settings, 0, 0);
        settings.Controls.Add(new Label { Text = "ЧТО ПРИМЕНИТЬ", ForeColor = muted, Font = new Font("Segoe UI", 11, FontStyle.Bold), AutoSize = true, Location = new Point(20, 14) });

        AddSwitch(settings, "Память", 22, 56, "memory");
        AddSwitch(settings, "Видеокарта", 22, 98, "gpu");
        AddSwitch(settings, "Точка восстановления", 22, 140, "restore");
        AddSwitch(settings, "Приватность", 22, 182, "privacy");
        AddSwitch(settings, "Игры / питание", 330, 56, "games");
        AddSwitch(settings, "Диски / временные файлы", 330, 98, "disks");
        AddSwitch(settings, "Бэкап", 330, 140, "backup");
        AddSwitch(settings, "Игровая запись (настройки)", 330, 182, "dvr", false);
        AddSwitch(settings, "DNS-кэш", 22, 224, "dns", false);
        AddSwitch(settings, "Автозагрузка", 330, 224, "startup", false);
        AddSwitch(settings, "Очистка диска", 22, 266, "diskcleanup", false);
        AddSwitch(settings, "Диспетчер задач", 330, 266, "taskmanager", false);
        AddSwitch(settings, "Контроль хранилища", 22, 308, "storage", false);
        AddSwitch(settings, "Сеть Windows", 330, 308, "network", false);
        AddSwitch(settings, "Монитор ресурсов", 22, 350, "monitor", false);
        AddSwitch(settings, "Сведения о системе", 330, 350, "sysinfo", false);

        settings.Controls.Add(new Label {
            Text = "Безопасный режим: UAC, Защитник Windows и обновления не отключаются.",
            ForeColor = muted, Font = new Font("Segoe UI", 9, FontStyle.Italic),
            AutoSize = true, Location = new Point(22, 405)
        });
        settings.Resize += (_, _) =>
        {
            foreach (Control c in settings.Controls)
                if (c.Tag?.ToString() == "rightcol") c.Left = Math.Max(280, settings.Width / 2 - 8);
        };

        var optimize = MakeButton("ОПТИМИЗИРОВАТЬ", blue, Color.White, 17);
        optimize.Dock = DockStyle.Fill;
        optimize.Font = new Font("Segoe UI", 17, FontStyle.Bold);
        optimize.Click += async (_, _) => await ApplySelectedAsync();
        left.Controls.Add(optimize, 0, 1);

        var right = new Panel { Dock = DockStyle.Fill, BackColor = panel, Padding = new Padding(16) };
        middle.Controls.Add(right, 1, 0);
        right.Controls.Add(new Label { Text = "ЖУРНАЛ ВЫПОЛНЕНИЯ", ForeColor = muted, Font = new Font("Segoe UI", 11, FontStyle.Bold), AutoSize = true, Location = new Point(18, 14) });
        var logHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(15, 18, 25), Padding = new Padding(10), Top = 44 };
        log.Dock = DockStyle.Fill;
        log.BackColor = Color.FromArgb(15, 18, 25);
        log.ForeColor = Color.FromArgb(220, 226, 238);
        log.BorderStyle = BorderStyle.None;
        log.Font = new Font("Consolas", 10);
        log.ReadOnly = true;
        logHost.Controls.Add(log);
        right.Controls.Add(logHost);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = bg, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        var rollback = MakeButton("ОТКАТ ВСЕХ ИЗМЕНЕНИЙ", panel, Color.White, 12);
        rollback.Width = 330; rollback.Click += (_, _) => Rollback();
        var check = MakeButton("ПРОВЕРИТЬ СОСТОЯНИЕ", panel, Color.White, 12);
        check.Width = 330; check.Click += (_, _) => CheckState();
        actions.Controls.Add(rollback); actions.Controls.Add(check);
        var processManager = MakeButton("ИГРОВЫЕ ПРОЦЕССЫ", panel, Color.White, 11);
        processManager.Width = 230;
        processManager.Click += (_, _) => new ProcessManagerForm().ShowDialog(this);
        actions.Controls.Add(processManager);
        root.Controls.Add(actions, 0, 2);

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = bg };
        status.Text = "Готов к работе";
        status.ForeColor = muted;
        status.AutoSize = true;
        status.Location = new Point(4, 5);
        footer.Controls.Add(status);
        footer.Controls.Add(new Label { Text = "Бэкап: " + backupPath, ForeColor = muted, AutoSize = true, Anchor = AnchorStyles.Right | AnchorStyles.Top, Location = new Point(450, 5) });
        root.Controls.Add(footer, 0, 3);
    }

    private static float thirtyValue() => 34f;

    private void AddSwitch(Panel host, string label, int x, int y, string key, bool isChecked = true)
    {
        var cb = new CheckBox { Text = label, Checked = isChecked, AutoSize = true, ForeColor = Color.FromArgb(224, 229, 239), BackColor = panel, Font = new Font("Segoe UI", 12), Location = new Point(x, y), Tag = x > 250 ? "rightcol" : "leftcol" };
        switches[key] = cb;
        host.Controls.Add(cb);
    }

    private Button MakeButton(string text, Color back, Color fore, int size)
    {
        return new Button { Text = text, BackColor = back, ForeColor = fore, FlatStyle = FlatStyle.Flat, FlatAppearance = { BorderSize = 0 }, Font = new Font("Segoe UI", size, FontStyle.Bold), Height = 48, Margin = new Padding(0, 5, 12, 0), Cursor = Cursors.Hand };
    }

    private async Task ApplySelectedAsync()
    {
        SetStatus("Выполняется оптимизация...");
        try
        {
            if (switches["backup"].Checked) SaveBackup();
            if (switches["restore"].Checked) await CreateRestorePointAsync();
            if (switches["games"].Checked)
            {
                EnableGameMode();
                await SetHighPerformancePowerPlanAsync();
            }
            if (switches["privacy"].Checked) DisableAdvertisingId();
            if (switches["disks"].Checked || switches["memory"].Checked) CleanTemp();
            if (switches["gpu"].Checked)
            {
                WriteLog("INFO", "Открываю настройки графики Windows для назначения игре высокопроизводительного GPU.");
                GamingTools.OpenGraphicsSettings();
            }
            if (switches["dvr"].Checked) { GamingTools.OpenGameDvrSettings(); WriteLog("INFO", "Открыты настройки Xbox Game Bar и игровой записи. Отключай запись только если не пользуешься клипами."); }
            if (switches["dns"].Checked) { var dns = await GamingTools.FlushDnsAsync(); WriteLog("OK", "DNS-кэш очищен. Это помогает при проблемах разрешения адресов, но не гарантирует снижение ping."); }
            if (switches["startup"].Checked) { GamingTools.OpenStartupSettings(); WriteLog("INFO", "Открыто управление автозагрузкой. Отключай только известные ненужные приложения."); }
            if (switches["diskcleanup"].Checked) { GamingTools.OpenDiskCleanup(); WriteLog("INFO", "Запущена штатная очистка диска Windows."); }
            if (switches["taskmanager"].Checked) { GamingTools.OpenTaskManager(); WriteLog("INFO", "Открыт Диспетчер задач."); }
            if (switches["storage"].Checked) { GamingTools.OpenStorageSettings(); WriteLog("INFO", "Открыты параметры контроля хранилища."); }
            if (switches["network"].Checked) { GamingTools.OpenNetworkSettings(); WriteLog("INFO", "Открыты параметры сети Windows."); }
            if (switches["monitor"].Checked) { GamingTools.OpenResourceMonitor(); WriteLog("INFO", "Открыт Монитор ресурсов."); }
            if (switches["sysinfo"].Checked) { GamingTools.OpenSystemInfo(); WriteLog("INFO", "Открыты сведения о системе."); }
            if (!switches["memory"].Checked && !switches["disks"].Checked)
                WriteLog("INFO", "Очистка временных файлов пропущена.");
            WriteLog("OK", "Выбранные безопасные действия завершены.");
            SetStatus("Готово. Перезагрузка может потребоваться для части настроек.");
        }
        catch (Exception ex)
        {
            WriteLog("ERROR", ex.Message);
            SetStatus("Завершено с ошибкой. См. журнал.");
        }
    }

    private void SaveBackup()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
        var data = new BackupData
        {
            GameAutoMode = ReadDword(GameBarKey, "AutoGameModeEnabled"),
            GameAllowAutoMode = ReadDword(GameBarKey, "AllowAutoGameMode"),
            AdvertisingEnabled = ReadDword(AdsKey, "Enabled"),
            PowerScheme = GetActivePowerScheme()
        };
        File.WriteAllText(backupPath, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
        WriteLog("OK", "Резервная копия исходных настроек сохранена.");
    }

    private void EnableGameMode()
    {
        SetDword(GameBarKey, "AutoGameModeEnabled", 1);
        SetDword(GameBarKey, "AllowAutoGameMode", 1);
        WriteLog("OK", "Игровой режим Windows включён.");
    }

    private void DisableAdvertisingId()
    {
        SetDword(AdsKey, "Enabled", 0);
        WriteLog("OK", "Рекламный идентификатор Windows отключён для текущего пользователя.");
    }

    private void CleanTemp()
    {
        int deleted = 0, skipped = 0;
        var dirs = new[] { Path.GetTempPath(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") };
        foreach (var dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(dir)) continue;
            try
            {
                foreach (var file in Directory.EnumerateFiles(dir))
                {
                    try { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); deleted++; }
                    catch { skipped++; }
                }
                foreach (var sub in Directory.EnumerateDirectories(dir))
                {
                    try { Directory.Delete(sub, true); deleted++; }
                    catch { skipped++; }
                }
            }
            catch { skipped++; }
        }
        WriteLog("OK", $"Временные файлы: удалено объектов {deleted}, пропущено (заняты/нет доступа) {skipped}.");
    }

    private async Task CreateRestorePointAsync()
    {
        if (!IsAdministrator())
        {
            WriteLog("WARN", "Для создания точки восстановления запусти программу от имени администратора.");
            return;
        }
        var cmd = "Checkpoint-Computer -Description 'S Optimization before tuning' -RestorePointType 'MODIFY_SETTINGS'";
        var result = await RunProcessAsync("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + cmd + "\"");
        if (result.ExitCode == 0) WriteLog("OK", "Запрос на создание точки восстановления выполнен.");
        else WriteLog("WARN", "Не удалось создать точку восстановления. Проверь, включена ли защита системы. " + result.Output.Trim());
    }

    private void Rollback()
    {
        if (!File.Exists(backupPath))
        {
            WriteLog("WARN", "Резервная копия не найдена. Сначала выполни оптимизацию с включённым пунктом «Бэкап».");
            return;
        }
        if (MessageBox.Show("Восстановить настройки из резервной копии?", "Подтверждение отката", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            var b = JsonSerializer.Deserialize<BackupData>(File.ReadAllText(backupPath)) ?? new BackupData();
            RestoreDword(GameBarKey, "AutoGameModeEnabled", b.GameAutoMode);
            RestoreDword(GameBarKey, "AllowAutoGameMode", b.GameAllowAutoMode);
            RestoreDword(AdsKey, "Enabled", b.AdvertisingEnabled);
            if (!string.IsNullOrWhiteSpace(b.PowerScheme))
                RunProcessAsync("powercfg.exe", "/setactive " + b.PowerScheme).GetAwaiter().GetResult();
            WriteLog("OK", "Сохранённые настройки восстановлены. Удалённые временные файлы восстановить нельзя.");
            SetStatus("Откат завершён.");
        }
        catch (Exception ex) { WriteLog("ERROR", "Ошибка отката: " + ex.Message); }
    }

    private void CheckState()
    {
        WriteLog("INFO", "Проверка текущего состояния:");
        WriteLog("INFO", "Игровой режим: " + (ReadDword(GameBarKey, "AutoGameModeEnabled") == 1 ? "включён" : "не включён/не задан"));
        WriteLog("INFO", "Рекламный идентификатор: " + (ReadDword(AdsKey, "Enabled") == 0 ? "отключён" : "включён/не задан"));
        WriteLog("INFO", "Схема питания: " + (GetActivePowerScheme() ?? "не удалось определить"));
        WriteLog("INFO", "Бэкап: " + (File.Exists(backupPath) ? "найден" : "не создан"));
    }

    private static int? ReadDword(string path, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path, false);
        var v = key?.GetValue(name);
        return v is int i ? i : null;
    }

    private static void SetDword(string path, string name, int value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(path, true);
        key.SetValue(name, value, RegistryValueKind.DWord);
    }

    private static void RestoreDword(string path, string name, int? value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(path, true);
        if (value.HasValue) key.SetValue(name, value.Value, RegistryValueKind.DWord);
        else key.DeleteValue(name, false);
    }

    private static string? GetActivePowerScheme()
    {
        var r = RunProcessAsync("powercfg.exe", "/getactivescheme").GetAwaiter().GetResult();
        var match = System.Text.RegularExpressions.Regex.Match(r.Output, @"[0-9a-fA-F-]{36}");
        return match.Success ? match.Value : null;
    }

    private async Task SetHighPerformancePowerPlanAsync()
    {
        const string highPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        var r = await RunProcessAsync("powercfg.exe", "/setactive " + highPerformance);
        if (r.ExitCode == 0) WriteLog("OK", "Включена схема питания «Высокая производительность».");
        else WriteLog("WARN", "Не удалось переключить схему питания: " + r.Output.Trim());
    }

    private static async Task<(int ExitCode, string Output)> RunProcessAsync(string file, string args)
    {
        using var p = new Process { StartInfo = new ProcessStartInfo(file, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        p.Start();
        string output = await p.StandardOutput.ReadToEndAsync();
        output += await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        return (p.ExitCode, output);
    }

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private void WriteLog(string level, string message)
    {
        if (InvokeRequired) { BeginInvoke(new Action(() => WriteLog(level, message))); return; }
        log.SelectionStart = log.TextLength;
        log.SelectionColor = level switch { "OK" => Color.LightGreen, "WARN" => Color.Goldenrod, "ERROR" => Color.Salmon, _ => Color.FromArgb(210, 218, 232) };
        log.AppendText($"[{DateTime.Now:HH:mm:ss}] {level,-5} {message}{Environment.NewLine}");
        log.SelectionColor = log.ForeColor;
        log.ScrollToCaret();
    }

    private void SetStatus(string value) => status.Text = value;

    private sealed class BackupData
    {
        public int? GameAutoMode { get; set; }
        public int? GameAllowAutoMode { get; set; }
        public int? AdvertisingEnabled { get; set; }
        public string? PowerScheme { get; set; }
    }
}
