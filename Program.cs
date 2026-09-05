using System.Globalization;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Diagnostics;
using System.Text.RegularExpressions;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var singleInstance = new Mutex(true, @"Local\BudgetApp.SingleInstance", out bool isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show("Budget kører allerede.", "Budget", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new BudgetForm());
    }
}

public class BudgetForm : Form
{
    private static readonly string[] DefaultColumns = ["Post", "Udbyder", "Metode", "Beløb", "Noter"];
    private const string ExpiryColumn = "Udløber";
    private static readonly string[] MethodOptions = ["Mastercard", "Betalingsservice", "PayPal", "Bankoverførsel"];

    private readonly DataGridView grid = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells, ScrollBars = ScrollBars.None };
    private readonly DarkGridScrollBar gridScrollBar;
    private readonly Label totalLabel = new() { AutoSize = true, Font = new Font("Segoe UI", 16, FontStyle.Bold), Text = "0 kr." };
    private readonly FlowLayoutPanel reminderPanel = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
    private readonly System.Windows.Forms.Timer saveTimer = new() { Interval = 300 };
    private readonly System.Windows.Forms.Timer selectionClearTimer = new() { Interval = 10_000 };

    private List<string> columns = [..DefaultColumns];
    private List<Dictionary<string, string>> items = [];
    private string sortColumn = "Post";
    private bool sortDesc = false;
    private bool darkMode = true;
    private int tableFontSize = 9;
    private int headingFontSize = 10;
    private string appFontFamily = "Segoe UI";
    private string language = "da";
    private bool openInTray = false;
    private bool minimizeToTray = false;
    private bool closeToTray = false;
    private bool openMinimized = false;
    private bool showOnlyInTray = false;
    private bool fitWindowToGrid = true;
    private bool isExiting = false;
    private bool initialWindowStateApplied = false;
    private MenuStrip? menu;
    private ToolStripMenuItem? settingsMenuItem;
    private ToolStripMenuItem? languageMenuItem;
    private ToolStripMenuItem? windowsViewMenuItem;
    private ToolStripMenuItem? openWithWindowsMenuItem;
    private ToolStripMenuItem? minimizeCloseToTrayMenuItem;
    private ToolStripMenuItem? openMinimizedMenuItem;
    private ToolStripMenuItem? showOnlyInTrayMenuItem;
    private ToolStripMenuItem? showExpiryColumnMenuItem;
    private ToolStripMenuItem? fitWindowMenuItem;
    private ColumnStyle? gridScrollColumnStyle;
    private NotifyIcon? trayIcon;
    private Button? addButton;
    private Button? editButton;
    private Label? creditLabel;
    private ToolStripMenuItem? allBudgetsMenuItem;
    private Control? gridHost;
    private Panel? noBudgetPanel;
    private Button? noBudgetButton;
    private string? currentBudgetPath;
    private List<string> budgetFiles = [];

    private bool HasBudget => !string.IsNullOrWhiteSpace(currentBudgetPath);
    private string LegacyDataFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Budget", "budget_data.json");
    private string BudgetIndexFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Budget", "budget_index.json");
    private string CacheDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Budget", "Cache");
    private string TempCacheDirectory => Path.Combine(Path.GetTempPath(), "Budget");

    public BudgetForm()
    {
        Text = "Budget";
        Icon = AppIconLoader.LoadIcon();
        ShowIcon = Icon is not null;
        MinimumSize = new Size(280, 520);
        Size = new Size(980, 620);
        StartPosition = FormStartPosition.CenterScreen;
        gridScrollBar = new DarkGridScrollBar(grid) { Dock = DockStyle.Fill, Width = 18 };

        menu = new MenuStrip();
        const double menuIconScale = 1.2;
        menu.ImageScalingSize = new Size(
            (int)Math.Round(menu.ImageScalingSize.Width * menuIconScale),
            (int)Math.Round(menu.ImageScalingSize.Height * menuIconScale));
        var settings = new ToolStripMenuItem
        {
            Image = MenuIconLoader.LoadImage(),
            ImageScaling = ToolStripItemImageScaling.SizeToFit,
            DisplayStyle = ToolStripItemDisplayStyle.Image,
            ToolTipText = "Indstillinger",
            AccessibleName = "Indstillinger"
        };
        settingsMenuItem = settings;
        settings.DropDownItems.Add("Åbn budget", null, (_, _) => OpenBudgetFromDialog());
        settings.DropDownItems.Add("Nyt budget", null, (_, _) => AddBudget());
        allBudgetsMenuItem = new ToolStripMenuItem("Alle budgetter");
        allBudgetsMenuItem.DropDownOpening += (_, _) => RebuildAllBudgetsMenu();
        settings.DropDownItems.Add(allBudgetsMenuItem);
        settings.DropDownItems.Add(new ToolStripSeparator());
        settings.DropDownItems.Add("Importer budgetdata", null, (_, _) => ImportBudget());
        settings.DropDownItems.Add("Eksporter budgetdata", null, (_, _) => ExportBudget());
        settings.DropDownItems.Add(new ToolStripSeparator());
        showExpiryColumnMenuItem = new ToolStripMenuItem("Vis udløberkolonne") { CheckOnClick = true, Checked = columns.Contains(ExpiryColumn) };
        showExpiryColumnMenuItem.CheckedChanged += (_, _) => SetExpiryColumnVisibility(showExpiryColumnMenuItem.Checked);
        settings.DropDownItems.Add(showExpiryColumnMenuItem);
        settings.DropDownItems.Add("Tilføj kolonne", null, (_, _) => AddCustomColumn());
        settings.DropDownItems.Add("Slet kolonne", null, (_, _) => DeleteCustomColumn());
        settings.DropDownItems.Add("Skrifttype i app", null, (_, _) => ChangeAppFont());
        settings.DropDownItems.Add("Tekststørrelse i skema", null, (_, _) => ChangeTableFontSize());
        settings.DropDownItems.Add("Skriftstørrelse i kolonneoverskrifter", null, (_, _) => ChangeHeadingFontSize());
        fitWindowMenuItem = new ToolStripMenuItem("Tilpas vindue") { CheckOnClick = true, Checked = fitWindowToGrid };
        fitWindowMenuItem.CheckedChanged += (_, _) => SetFitWindowToGrid(fitWindowMenuItem.Checked);
        settings.DropDownItems.Add(fitWindowMenuItem);
        settings.DropDownItems.Add(new ToolStripSeparator());
        settings.DropDownItems.Add(BuildLanguageMenu());
        settings.DropDownItems.Add(BuildWindowsViewMenu());
        settings.DropDownItems.Add(new ToolStripSeparator());
        settings.DropDownItems.Add("Nulstil data", null, (_, _) => ResetData());
        settings.DropDownItems.Add("Ryd cache", null, (_, _) => ClearCacheAndRestart());
        ConfigureSettingsMenuColors(settings);
        menu.Items.Add(settings);
        AddMenuButtonHosts(menu);
        MainMenuStrip = menu;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        reminderPanel.Dock = DockStyle.Right;
        top.Controls.Add(reminderPanel, 0, 0);

        grid.HandleCreated += (_, _) => ScrollBarTheme.EnableDarkMode(grid.Handle);
        grid.ColumnHeaderMouseClick += (_, e) => SortBy(columns[e.ColumnIndex]);
        grid.Scroll += (_, _) => gridScrollBar.UpdateFromGrid();
        grid.MouseWheel += (_, e) => gridScrollBar.ScrollWheel(e.Delta);
        grid.SizeChanged += (_, _) => gridScrollBar.UpdateFromGrid();
        grid.SelectionChanged += (_, _) => StartSelectionClearTimer();
        grid.CellClick += (_, _) => StartSelectionClearTimer();
        grid.MouseDown += (_, e) =>
        {
            var hit = grid.HitTest(e.X, e.Y);
            if (hit.Type == DataGridViewHitTestType.None)
                ClearGridSelection();
        };

        var bottom = new Panel { Dock = DockStyle.Fill, Height = 40 };
        creditLabel = new Label { Text = "Udviklet af Lars Gade", AutoSize = true, ForeColor = Color.FromArgb(168, 168, 168), Anchor = AnchorStyles.Left | AnchorStyles.Bottom, Font = new Font(appFontFamily, 8f) };
        totalLabel.Dock = DockStyle.Right;
        bottom.Controls.Add(creditLabel);
        bottom.Controls.Add(totalLabel);
        bottom.Resize += (_, _) =>
        {
            creditLabel!.Location = new Point(2, Math.Max(0, bottom.ClientSize.Height - creditLabel.Height));
        };

        var gridTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, Padding = Padding.Empty };
        gridHost = gridTable;
        gridScrollColumnStyle = new ColumnStyle(SizeType.Absolute, gridScrollBar.Width);
        gridTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        gridTable.ColumnStyles.Add(gridScrollColumnStyle);
        gridTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.Margin = Padding.Empty;
        gridScrollBar.Margin = Padding.Empty;
        gridTable.Controls.Add(grid, 0, 0);
        gridTable.Controls.Add(gridScrollBar, 1, 0);

        noBudgetButton = new Button { Text = "Nyt budget", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(24, 12, 24, 12), FlatStyle = FlatStyle.Flat };
        noBudgetButton.Click += (_, _) => AddBudget();
        noBudgetPanel = new Panel { Dock = DockStyle.Fill, Visible = false };
        noBudgetPanel.Controls.Add(noBudgetButton);
        noBudgetPanel.Resize += (_, _) => CenterNoBudgetButton();

        root.Controls.Add(top, 0, 0);
        root.Controls.Add(gridTable, 0, 1);
        root.Controls.Add(noBudgetPanel, 0, 1);
        root.Controls.Add(bottom, 0, 2);

        Controls.Add(root);
        Controls.Add(menu);
        RegisterDeselectHandlers(this);
        saveTimer.Tick += (_, _) =>
        {
            saveTimer.Stop();
            SaveLocalDataImmediately();
        };
        selectionClearTimer.Tick += (_, _) => ClearGridSelection();

        LoadLocalData();
        ApplyLanguage();
        InitializeTrayIcon();
        ApplyTheme();
        ApplyTaskbarVisibility();
        RefreshGrid();
        Shown += OnFormShown;
        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized && minimizeToTray)
                HideToTray();
        };
        FormClosing += OnFormClosing;
    }

    private void AddMenuButtonHosts(MenuStrip menuStrip)
    {
        addButton = CreateMenuButton("Tilføj post", AddItem);
        editButton = CreateMenuButton("Redigér post", EditItem);

        menuStrip.Items.Add(new ToolStripControlHost(addButton) { Margin = new Padding(6, 2, 0, 2) });
        menuStrip.Items.Add(new ToolStripControlHost(editButton) { Margin = new Padding(6, 2, 0, 2) });
    }

    private Button CreateMenuButton(string text, Action onClick)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            Margin = Padding.Empty,
            Padding = new Padding(10, 1, 10, 1),
            MinimumSize = new Size(0, 24)
        };
        button.FlatAppearance.BorderSize = 1;
        button.Click += (_, _) => onClick();
        return button;
    }

    private ToolStripMenuItem BuildLanguageMenu()
    {
        languageMenuItem = new ToolStripMenuItem("Sprog/Language");
        var da = new ToolStripMenuItem("Dansk") { CheckOnClick = true, Checked = language == "da" };
        var en = new ToolStripMenuItem("English") { CheckOnClick = true, Checked = language == "en" };
        da.Click += (_, _) => SetLanguage("da");
        en.Click += (_, _) => SetLanguage("en");
        languageMenuItem.DropDownItems.AddRange([da, en]);
        return languageMenuItem;
    }


    private ToolStripMenuItem BuildWindowsViewMenu()
    {
        windowsViewMenuItem = new ToolStripMenuItem(L("WindowsView"));

        openWithWindowsMenuItem = new ToolStripMenuItem(L("OpenWithWindows")) { CheckOnClick = true, Checked = IsStartupEnabled() };
        openWithWindowsMenuItem.CheckedChanged += (_, _) => SetStartupEnabled(openWithWindowsMenuItem.Checked);

        minimizeCloseToTrayMenuItem = new ToolStripMenuItem(L("MinimizeCloseToTray")) { CheckOnClick = true, Checked = minimizeToTray && closeToTray };
        minimizeCloseToTrayMenuItem.CheckedChanged += (_, _) =>
        {
            minimizeToTray = minimizeCloseToTrayMenuItem.Checked;
            closeToTray = minimizeCloseToTrayMenuItem.Checked;
            UpdateTrayIconVisibility();
            SaveLocalData();
        };

        openMinimizedMenuItem = new ToolStripMenuItem(L("OpenMinimized")) { CheckOnClick = true, Checked = openMinimized };
        openMinimizedMenuItem.CheckedChanged += (_, _) => { openMinimized = openMinimizedMenuItem.Checked; SaveLocalData(); };

        showOnlyInTrayMenuItem = new ToolStripMenuItem(L("ShowOnlyInTray")) { CheckOnClick = true, Checked = showOnlyInTray };
        showOnlyInTrayMenuItem.CheckedChanged += (_, _) => { showOnlyInTray = showOnlyInTrayMenuItem.Checked; ApplyTaskbarVisibility(); UpdateTrayIconVisibility(); SaveLocalData(); };

        windowsViewMenuItem.DropDownItems.AddRange([openWithWindowsMenuItem, minimizeCloseToTrayMenuItem, openMinimizedMenuItem, showOnlyInTrayMenuItem]);
        return windowsViewMenuItem;
    }

    private void SetLanguage(string value)
    {
        language = value == "en" ? "en" : "da";
        ApplyLanguage();
        RefreshGrid();
        SaveLocalData();
    }

    private string L(string key) => language == "en" ? English.GetValueOrDefault(key, Danish.GetValueOrDefault(key, key)) : Danish.GetValueOrDefault(key, key);
    private string ColumnTitle(string column) => language == "en" ? ColumnEnglish.GetValueOrDefault(column, column) : column;

    private static readonly Dictionary<string, string> Danish = new()
    {
        ["Settings"] = "Indstillinger", ["WindowsView"] = "Windows-visning", ["OpenWithWindows"] = "Åbn med Windows",
        ["OpenInTray"] = "Åbn i meddelelsesområde", ["MinimizeToTray"] = "Minimer til meddelelsesområde",
        ["CloseToTray"] = "Luk til meddelelsesområde", ["MinimizeCloseToTray"] = "Minimer/Luk til meddelelsesområde",
        ["OpenMinimized"] = "Åbn minimeret", ["CloseBudget"] = "Luk Budget", ["AddItem"] = "Tilføj post",
        ["EditItem"] = "Redigér post", ["DeleteItem"] = "Slet post", ["DevelopedBy"] = "Udviklet af Lars Gade",
        ["ShowOnlyInTray"] = "Vis kun i meddelelsesområde"
    };

    public static readonly Dictionary<string, string> ColumnEnglish = new() { ["Post"] = "Item", ["Udbyder"] = "Provider", ["Metode"] = "Method", ["Beløb"] = "Amount", ["Noter"] = "Notes", [ExpiryColumn] = "Expires" };

    private static readonly Dictionary<string, string> English = new()
    {
        ["Settings"] = "Settings", ["WindowsView"] = "Windows view", ["OpenWithWindows"] = "Open with Windows",
        ["OpenInTray"] = "Open in notification area", ["MinimizeToTray"] = "Minimize to notification area",
        ["CloseToTray"] = "Close to notification area", ["MinimizeCloseToTray"] = "Minimize/Close to notification area",
        ["OpenMinimized"] = "Open minimized", ["CloseBudget"] = "Close Budget", ["AddItem"] = "Add item",
        ["EditItem"] = "Edit item", ["DeleteItem"] = "Delete item", ["DevelopedBy"] = "Developed by Lars Gade",
        ["ShowOnlyInTray"] = "Show only in notification area"
    };

    private void ApplyLanguage()
    {
        if (settingsMenuItem is not null) { settingsMenuItem.ToolTipText = L("Settings"); settingsMenuItem.AccessibleName = L("Settings"); }
        if (languageMenuItem is not null)
        {
            languageMenuItem.Text = "Sprog/Language";
            if (languageMenuItem.DropDownItems.Count >= 2)
            {
                var danishItem = (ToolStripMenuItem)languageMenuItem.DropDownItems[0];
                var englishItem = (ToolStripMenuItem)languageMenuItem.DropDownItems[1];
                danishItem.Text = "Dansk";
                englishItem.Text = "English";
                danishItem.Checked = language == "da";
                englishItem.Checked = language == "en";
            }
        }
        if (windowsViewMenuItem is not null) windowsViewMenuItem.Text = L("WindowsView");
        if (openWithWindowsMenuItem is not null) openWithWindowsMenuItem.Text = L("OpenWithWindows");
        if (minimizeCloseToTrayMenuItem is not null) minimizeCloseToTrayMenuItem.Text = L("MinimizeCloseToTray");
        if (openMinimizedMenuItem is not null) openMinimizedMenuItem.Text = L("OpenMinimized");
        if (showOnlyInTrayMenuItem is not null) showOnlyInTrayMenuItem.Text = L("ShowOnlyInTray");
        if (minimizeCloseToTrayMenuItem is not null) minimizeCloseToTrayMenuItem.Checked = minimizeToTray && closeToTray;
        if (openMinimizedMenuItem is not null) openMinimizedMenuItem.Checked = openMinimized;
        if (showOnlyInTrayMenuItem is not null) showOnlyInTrayMenuItem.Checked = showOnlyInTray;
        if (showExpiryColumnMenuItem is not null) showExpiryColumnMenuItem.Checked = columns.Contains(ExpiryColumn);
        if (fitWindowMenuItem is not null) { fitWindowMenuItem.Text = "Tilpas vindue"; fitWindowMenuItem.Checked = fitWindowToGrid; }
        if (addButton is not null) addButton.Text = L("AddItem");
        if (editButton is not null) editButton.Text = L("EditItem");
        if (noBudgetButton is not null) noBudgetButton.Text = "Nyt budget";
        if (creditLabel is not null) creditLabel.Text = L("DevelopedBy");
        UpdateTrayMenu();
    }


    private void OnFormShown(object? sender, EventArgs e)
    {
        BeginInvoke(new Action(() =>
        {
            if (!initialWindowStateApplied && openMinimized)
            {
                initialWindowStateApplied = true;
                WindowState = FormWindowState.Minimized;

                if (minimizeToTray)
                    HideToTray();
            }

            grid.ClearSelection();
            grid.CurrentCell = null;
        }));
    }

    private void InitializeTrayIcon()
    {
        trayIcon = new NotifyIcon
        {
            Text = "Budget",
            Icon = Icon ?? SystemIcons.Application,
            Visible = openInTray || minimizeToTray || closeToTray || showOnlyInTray
        };
        trayIcon.DoubleClick += (_, _) => RestoreFromTray();
        UpdateTrayMenu();
    }

    private void UpdateTrayMenu()
    {
        if (trayIcon is null) return;
        var menu = new ContextMenuStrip();
        var closeBudgetItem = menu.Items.Add(L("CloseBudget"), null, (_, _) =>
        {
            isExiting = true;
            trayIcon.Visible = false;
            Close();
        });
        ApplyTrayMenuDarkMode(menu, closeBudgetItem);
        trayIcon.ContextMenuStrip?.Dispose();
        trayIcon.ContextMenuStrip = menu;
    }

    private static void ApplyTrayMenuDarkMode(ContextMenuStrip menu, ToolStripItem closeBudgetItem)
    {
        menu.BackColor = Color.FromArgb(42, 42, 42);
        menu.ForeColor = Color.FromArgb(242, 242, 242);
        menu.Renderer = new DarkMenuRenderer();
        closeBudgetItem.BackColor = menu.BackColor;
        closeBudgetItem.ForeColor = menu.ForeColor;
    }

    private void ApplyTaskbarVisibility()
    {
        ShowInTaskbar = !showOnlyInTray;
    }

    private void UpdateTrayIconVisibility()
    {
        if (trayIcon is not null)
            trayIcon.Visible = openInTray || minimizeToTray || closeToTray || showOnlyInTray || !Visible;
    }

    private void HideToTray()
    {
        if (trayIcon is not null)
            trayIcon.Visible = true;
        Hide();
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        UpdateTrayIconVisibility();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (closeToTray && !isExiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideToTray();
            SaveLocalData();
            return;
        }

        SaveLocalDataImmediately();
        trayIcon?.Dispose();
    }

    private static bool IsStartupEnabled()
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
        return string.Equals(key?.GetValue("Budget") as string, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
    }

    private static void SetStartupEnabled(bool enabled)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (key is null) return;
        if (enabled)
            key.SetValue("Budget", Application.ExecutablePath);
        else
            key.DeleteValue("Budget", false);
    }

    private static void ConfigureSettingsMenuColors(ToolStripMenuItem settings)
    {
        ApplySettingsItemColors(settings);
        settings.DropDown.BackColor = Color.FromArgb(42, 42, 42);
        settings.DropDown.ForeColor = Color.White;
    }

    private static void ApplySettingsItemColors(ToolStripItem item)
    {
        item.ForeColor = Color.White;
        item.BackColor = Color.FromArgb(42, 42, 42);

        if (item is ToolStripMenuItem menuItem)
        {
            menuItem.DropDown.BackColor = Color.FromArgb(42, 42, 42);
            menuItem.DropDown.ForeColor = Color.White;
            foreach (ToolStripItem child in menuItem.DropDownItems)
                ApplySettingsItemColors(child);
        }
    }

    private void ApplyTheme()
    {
        darkMode = true;
        TitleBarTheme.EnableDarkMode(Handle);
        var bg = Color.FromArgb(31, 31, 31);
        var fg = Color.FromArgb(242, 242, 242);
        BackColor = bg;
        ForeColor = fg;
        grid.BackgroundColor = bg;
        grid.DefaultCellStyle.BackColor = Color.FromArgb(39, 39, 39);
        grid.DefaultCellStyle.ForeColor = fg;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0, 120, 215);
        grid.DefaultCellStyle.SelectionForeColor = Color.White;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(53, 53, 53);
        grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = Color.FromArgb(0, 120, 215);
        grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(59, 59, 59);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = fg;
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        grid.EnableHeadersVisualStyles = false;
        grid.AllowUserToResizeColumns = false;
        grid.AllowUserToResizeRows = false;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
        ScrollBarTheme.EnableDarkMode(grid.Handle);
        grid.DefaultCellStyle.Font = new Font(appFontFamily, tableFontSize);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font(appFontFamily, headingFontSize * 1.08f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = grid.ColumnHeadersDefaultCellStyle.BackColor;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = grid.ColumnHeadersDefaultCellStyle.ForeColor;
        totalLabel.Font = new Font(appFontFamily, 16, FontStyle.Bold);
        if (noBudgetPanel is not null) { noBudgetPanel.BackColor = bg; noBudgetPanel.ForeColor = fg; }
        if (noBudgetButton is not null)
        {
            noBudgetButton.BackColor = Color.FromArgb(42, 42, 42);
            noBudgetButton.ForeColor = fg;
            noBudgetButton.FlatAppearance.BorderColor = Color.FromArgb(105, 105, 105);
            noBudgetButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 120, 215);
            noBudgetButton.FlatAppearance.MouseDownBackColor = Color.FromArgb(0, 90, 170);
            noBudgetButton.Font = new Font(appFontFamily, 14f, FontStyle.Bold);
            CenterNoBudgetButton();
        }
        if (MainMenuStrip is not null)
        {
            MainMenuStrip.BackColor = Color.FromArgb(42, 42, 42);
            MainMenuStrip.ForeColor = Color.FromArgb(242, 242, 242);
            MainMenuStrip.Renderer = new DarkMenuRenderer();
        }
        ApplyMenuButtonTheme(bg, fg);
    }

    private void ApplyMenuButtonTheme(Color bg, Color fg)
    {
        foreach (var button in new[] { addButton, editButton })
        {
            if (button is null) continue;
            button.BackColor = Color.FromArgb(42, 42, 42);
            button.ForeColor = fg;
            button.FlatAppearance.BorderColor = Color.FromArgb(105, 105, 105);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 120, 215);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(0, 90, 170);
            button.Font = new Font(appFontFamily, 9f, FontStyle.Regular);
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        TitleBarTheme.EnableDarkMode(Handle);
    }

    private void ChangeTableFontSize()
    {
        var value = Prompt.Show("Vælg tekststørrelse for budgetskema (8-22):", "Tekststørrelse", tableFontSize.ToString());
        if (!int.TryParse(value, out var size)) return;
        tableFontSize = Math.Clamp(size, 8, 22);
        ApplyTheme();
        ApplyTaskbarVisibility();
        RefreshGrid();
    }

    private void ChangeHeadingFontSize()
    {
        var value = Prompt.Show("Vælg skriftstørrelse for kolonneoverskrifter (8-24):", "Skriftstørrelse", headingFontSize.ToString());
        if (!int.TryParse(value, out var size)) return;
        headingFontSize = Math.Clamp(size, 8, 24);
        ApplyTheme();
        ApplyTaskbarVisibility();
        RefreshGrid();
    }

    private void ChangeAppFont()
    {
        var value = Prompt.Show("Skriv navnet på skrifttypen for hele appen:", "Skrifttype", appFontFamily);
        if (string.IsNullOrWhiteSpace(value)) return;
        try
        {
            using var testFont = new Font(value.Trim(), 10);
            appFontFamily = testFont.FontFamily.Name;
            ApplyTheme();
            RefreshGrid();
        }
        catch
        {
            MessageBox.Show("Skrifttypen findes ikke på systemet.", "Fejl");
        }
    }

    private void BuildColumns()
    {
        grid.Columns.Clear();
        foreach (var col in columns)
        {
            var c = new DataGridViewTextBoxColumn { Name = col, HeaderText = ColumnTitle(col), AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells };
            if (col == "Beløb") c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            if (col == ExpiryColumn) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            c.FillWeight = col switch { "Beløb" => 16, ExpiryColumn => 20, "Post" or "Udbyder" => 28, _ => 22 };
            grid.Columns.Add(c);
        }

        if (grid.Columns.Contains(sortColumn))
            grid.Columns[sortColumn].HeaderCell.SortGlyphDirection = sortDesc ? SortOrder.Descending : SortOrder.Ascending;
    }

    private void StartSelectionClearTimer()
    {
        if (grid.SelectedRows.Count == 0)
        {
            selectionClearTimer.Stop();
            return;
        }

        selectionClearTimer.Stop();
        selectionClearTimer.Start();
    }

    private void ClearGridSelection()
    {
        selectionClearTimer.Stop();
        grid.ClearSelection();
        grid.CurrentCell = null;
    }

    private void RegisterDeselectHandlers(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            if (control != grid && control != addButton && control != editButton && control != menu)
            {
                control.MouseDown += (_, _) =>
                {
                    if (grid.Focused || grid.SelectedRows.Count > 0)
                        ClearGridSelection();
                };
            }
            if (control.HasChildren)
                RegisterDeselectHandlers(control);
        }
    }

    private void RefreshGrid()
    {
        UpdateBudgetVisibility();
        if (!HasBudget)
        {
            grid.Rows.Clear();
            totalLabel.Text = FormatDkk("0");
            return;
        }

        SortItems();
        BuildColumns();

        int total = PopulateRows();
        totalLabel.Text = FormatDkk(total.ToString());
        FitColumnsToContent();
        RefreshReminders();
        UpdateGridScrollBarLayout();
        AutoResizeWindowToFitGrid();
        SaveLocalData();
        ClearGridSelection();
    }

    private int PopulateRows()
    {
        grid.SuspendLayout();
        try
        {
            grid.Rows.Clear();
            int total = 0;
            var rows = new List<DataGridViewRow>(items.Count);
            foreach (var item in items)
            {
                total += ParseAmount(item.GetValueOrDefault("Beløb", "0"));
                var values = columns.Select(c => FormatCellValue(c, item.GetValueOrDefault(c, ""))).ToArray();
                var row = new DataGridViewRow();
                row.CreateCells(grid, values);
                rows.Add(row);
            }

            if (rows.Count > 0)
                grid.Rows.AddRange([.. rows]);

            return total;
        }
        finally
        {
            grid.ResumeLayout();
        }
    }

    private void UpdateGridScrollBarLayout()
    {
        gridScrollBar.UpdateFromGrid();
        if (gridScrollColumnStyle is not null)
            gridScrollColumnStyle.Width = gridScrollBar.Visible ? gridScrollBar.Width : 0;
        gridScrollBar.Parent?.PerformLayout();
    }

    private void AutoResizeWindowToFitGrid()
    {
        if (!fitWindowToGrid || grid.Columns.Count == 0)
            return;

        const int contentPadding = 28;
        int desiredGridHeight = grid.ColumnHeadersHeight + grid.Rows.Cast<DataGridViewRow>().Sum(r => r.Height) + 2;
        int nonGridHeight = ClientSize.Height - grid.Height;
        int desiredClientHeight = nonGridHeight + desiredGridHeight;

        var screenBounds = Screen.FromControl(this).WorkingArea;
        int chromeWidth = Width - ClientSize.Width;
        int chromeHeight = Height - ClientSize.Height;
        int maxClientWidth = screenBounds.Width - chromeWidth;
        int maxClientHeight = screenBounds.Height - chromeHeight;

        bool needsVerticalScroll = desiredClientHeight > maxClientHeight;
        int scrollBarWidth = needsVerticalScroll ? gridScrollBar.Width : 0;
        int desiredClientWidth = grid.Columns.Cast<DataGridViewColumn>().Sum(c => c.Width) + scrollBarWidth + contentPadding;

        int targetClientWidth = Math.Min(desiredClientWidth, maxClientWidth);
        int targetClientHeight = Math.Min(desiredClientHeight, maxClientHeight);
        var targetClientSize = new Size(targetClientWidth, targetClientHeight);
        var targetWindowSize = new Size(targetClientWidth + chromeWidth, targetClientHeight + chromeHeight);

        MinimumSize = targetWindowSize;
        MaximumSize = targetWindowSize;

        if (ClientSize != targetClientSize)
            ClientSize = targetClientSize;

        UpdateGridScrollBarLayout();
    }

    private void RefreshReminders()
    {
        reminderPanel.Controls.Clear();
        if (!columns.Contains(ExpiryColumn)) return;
        foreach (var it in items)
        {
            if (!ExpiryDateUtils.TryParse(it.GetValueOrDefault(ExpiryColumn, ""), out var d)) continue;
            int days = (d.Date - DateTime.Today).Days;
            if (days is < 0 or > 5) continue;
            string dayTxt = days == 0 ? "i dag" : $"om {days} dage";
            var lbl = new Label { AutoSize = true, Text = $"'{it.GetValueOrDefault("Post", "Post")}' udløber {dayTxt} ({ExpiryDateUtils.Format(d)})", BackColor = Color.FromArgb(192, 57, 43), ForeColor = Color.White, Padding = new Padding(10, 5, 10, 5), Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            reminderPanel.Controls.Add(lbl);
        }
    }

    private void AddItem() => OpenItemDialog(null, d => { items.Add(d); RefreshGrid(); });
    private void EditItem()
    {
        if (grid.CurrentRow == null) { MessageBox.Show("Vælg en post først.", "Info"); return; }
        selectionClearTimer.Stop();
        int i = grid.CurrentRow.Index; if (i < 0 || i >= items.Count) return;
        OpenItemDialog(items[i], d => { items[i] = d; RefreshGrid(); }, () => { items.RemoveAt(i); RefreshGrid(); });
    }

    private void OpenItemDialog(Dictionary<string, string>? initial, Action<Dictionary<string, string>> onSave, Action? onDelete = null)
    {
        using var dlg = new ItemForm(columns, initial, MethodOptions, appFontFamily, language, onDelete is not null);
        if (dlg.ShowDialog(this) != DialogResult.OK)
            return;

        if (dlg.DeleteRequested)
            onDelete?.Invoke();
        else if (dlg.Result != null)
            onSave(dlg.Result);
    }

    private void SetFitWindowToGrid(bool enabled)
    {
        fitWindowToGrid = enabled;
        if (!fitWindowToGrid)
        {
            MinimumSize = new Size(280, 520);
            MaximumSize = Size.Empty;
        }
        else
        {
            AutoResizeWindowToFitGrid();
        }

        SaveLocalData();
    }

    private void FitColumnsToContent()
    {
        grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells);
        foreach (DataGridViewColumn column in grid.Columns)
            column.Width += 12;
    }

    private void AddCustomColumn()
    {
        var result = ColumnAddForm.Show(this, columns, appFontFamily);
        if (result is null || string.IsNullOrWhiteSpace(result.Name) || columns.Contains(result.Name))
            return;

        int index = Math.Clamp(result.Index, 0, columns.Count);
        columns.Insert(index, result.Name);
        foreach (var it in items)
            it.TryAdd(result.Name, "");
        RefreshGrid();
    }

    private void DeleteCustomColumn()
    {
        var customColumns = columns.Where(IsCustomColumn).ToList();
        if (customColumns.Count == 0)
        {
            MessageBox.Show("Der er ingen brugeroprettede kolonner at slette.", "Slet kolonne");
            return;
        }

        var column = ColumnDeleteForm.Show(this, customColumns, appFontFamily);
        if (string.IsNullOrWhiteSpace(column))
            return;

        if (MessageBox.Show($"Vil du slette kolonnen '{column}'?", "Slet kolonne", MessageBoxButtons.YesNo) != DialogResult.Yes)
            return;

        columns.Remove(column);
        foreach (var it in items)
            it.Remove(column);
        if (sortColumn == column)
            sortColumn = "Post";
        RefreshGrid();
    }

    private static bool IsCustomColumn(string column) => !DefaultColumns.Contains(column) && column != ExpiryColumn;
    private void ClearCacheAndRestart()
    {
        if (MessageBox.Show("Vil du rydde appens cache og genstarte? Dine budgetdata bevares.", "Ryd cache", MessageBoxButtons.YesNo) != DialogResult.Yes)
            return;

        TryDeleteDirectory(CacheDirectory);
        TryDeleteDirectory(TempCacheDirectory);
        isExiting = true;
        SaveLocalDataImmediately();
        Application.Restart();
        Close();
    }

    private static void TryDeleteDirectory(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, true);
    }

    private void SetExpiryColumnVisibility(bool visible)
    {
        if (visible)
        {
            if (!columns.Contains(ExpiryColumn))
                columns.Add(ExpiryColumn);
            foreach (var it in items)
                it.TryAdd(ExpiryColumn, "");
        }
        else
        {
            columns.Remove(ExpiryColumn);
            if (sortColumn == ExpiryColumn)
                sortColumn = "Post";
        }

        RefreshGrid();
    }
    private void ResetData() { if (MessageBox.Show("Slet alle poster og kolonner?", "Nulstil", MessageBoxButtons.YesNo) != DialogResult.Yes) return; columns = [..DefaultColumns]; items = []; RefreshGrid(); }
    private void SortBy(string c)
    {
        if (sortColumn == c) sortDesc = !sortDesc; else { sortColumn = c; sortDesc = false; }
        RefreshRowsForSorting();
    }
    private void SortItems()
    {
        Func<Dictionary<string, string>, object> key = r => sortColumn switch
        {
            "Beløb" => ParseAmount(r.GetValueOrDefault(sortColumn, "0")),
            ExpiryColumn => ExpiryDateUtils.TryParse(r.GetValueOrDefault(sortColumn, ""), out var d) ? d : DateTime.MaxValue,
            _ => r.GetValueOrDefault(sortColumn, "").ToLowerInvariant()
        };
        items = sortDesc ? items.OrderByDescending(key).ToList() : items.OrderBy(key).ToList();
    }
    private void RefreshRowsForSorting()
    {
        SortItems();
        foreach (DataGridViewColumn column in grid.Columns)
            column.HeaderCell.SortGlyphDirection = SortOrder.None;
        if (grid.Columns.Contains(sortColumn))
            grid.Columns[sortColumn].HeaderCell.SortGlyphDirection = sortDesc ? SortOrder.Descending : SortOrder.Ascending;

        int total = PopulateRows();

        totalLabel.Text = FormatDkk(total.ToString());
        FitColumnsToContent();
        RefreshReminders();
        UpdateGridScrollBarLayout();
        AutoResizeWindowToFitGrid();
        SaveLocalData();
        ClearGridSelection();
    }


    private static string FormatCellValue(string column, string value)
    {
        if (column == "Beløb")
            return FormatDkk(value);

        if (column == ExpiryColumn && ExpiryDateUtils.TryParse(value, out var expiryDate))
            return ExpiryDateUtils.Format(expiryDate);

        if (column == "Noter")
            return NotesRichTextBox.GetPlainText(value);

        return value;
    }

    private static int ParseAmount(string s) => int.TryParse(s.Replace(".", "").Replace(" ", "").Replace("kr", "", StringComparison.OrdinalIgnoreCase).Trim(), out var v) ? v : 0;
    private static string FormatDkk(string s) => $"{ParseAmount(s):N0}".Replace(",", ".") + " kr.";

    private void ExportBudget()
    {
        try
        {
            SaveWithDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Kunne ikke eksportere: {ex.Message}", "Fejl");
        }
    }
    private void AddBudget()
    {
        using var sfd = new SaveFileDialog { Filter = "JSON (*.json)|*.json", DefaultExt = "json", Title = "Nyt budget", FileName = "budget.json" };
        if (sfd.ShowDialog(this) != DialogResult.OK)
            return;

        currentBudgetPath = sfd.FileName;
        if (!budgetFiles.Contains(currentBudgetPath, StringComparer.OrdinalIgnoreCase))
            budgetFiles.Add(currentBudgetPath);

        columns = [..DefaultColumns];
        items = [];
        sortColumn = "Post";
        sortDesc = false;
        SaveBudgetIndex();
        SaveLocalDataImmediately();
        RefreshGrid();
    }

    private void OpenBudgetFromDialog()
    {
        using var ofd = new OpenFileDialog { Filter = "Budget-filer (*.json)|*.json|Alle filer|*.*", Title = "Åbn budget" };
        if (ofd.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            var store = JsonSerializer.Deserialize<Store>(File.ReadAllText(ofd.FileName), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (store is null)
                throw new InvalidDataException("Filen indeholder ikke gyldige budgetdata.");

            currentBudgetPath = ofd.FileName;
            if (!budgetFiles.Contains(currentBudgetPath, StringComparer.OrdinalIgnoreCase))
                budgetFiles.Add(currentBudgetPath);
            ApplyLoadedStore(store);
            SaveBudgetIndex();
            ApplyLanguage();
            ApplyTheme();
            RefreshGrid();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Kunne ikke åbne budgettet: {ex.Message}", "Fejl", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RebuildAllBudgetsMenu()
    {
        if (allBudgetsMenuItem is null) return;
        allBudgetsMenuItem.DropDownItems.Clear();
        var existingBudgets = budgetFiles.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        budgetFiles = existingBudgets;
        if (existingBudgets.Count == 0)
        {
            allBudgetsMenuItem.DropDownItems.Add("Ingen budgetter").Enabled = false;
            return;
        }

        foreach (var path in existingBudgets)
        {
            var budgetItem = new ToolStripMenuItem(Path.GetFileNameWithoutExtension(path));
            budgetItem.DropDownItems.Add("Åbn", null, (_, _) => OpenBudget(path));
            budgetItem.DropDownItems.Add("Luk", null, (_, _) => CloseBudget(path));
            budgetItem.DropDownItems.Add("Slet", null, (_, _) => DeleteBudget(path));
            allBudgetsMenuItem.DropDownItems.Add(budgetItem);
        }

        ApplySettingsItemColors(allBudgetsMenuItem);
    }

    private void OpenBudget(string path)
    {
        if (!File.Exists(path))
        {
            budgetFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            SaveBudgetIndex();
            return;
        }

        currentBudgetPath = path;
        LoadBudgetFromPath(path);
        SaveBudgetIndex();
        ApplyLanguage();
        ApplyTheme();
        RefreshGrid();
    }

    private void CloseBudget(string path)
    {
        bool isCurrentBudget = string.Equals(currentBudgetPath, path, StringComparison.OrdinalIgnoreCase);
        if (isCurrentBudget)
            SaveLocalDataImmediately();

        budgetFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        if (isCurrentBudget)
        {
            currentBudgetPath = null;
            columns = [..DefaultColumns];
            items = [];
            sortColumn = "Post";
            sortDesc = false;
        }

        SaveBudgetIndex();
        RefreshGrid();
    }

    private void DeleteBudget(string path)
    {
        if (MessageBox.Show($"Vil du slette budgettet '{Path.GetFileNameWithoutExtension(path)}'? Filen på PC'en slettes også.", "Slet budget", MessageBoxButtons.YesNo) != DialogResult.Yes)
            return;

        if (File.Exists(path))
            File.Delete(path);
        budgetFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));

        if (string.Equals(currentBudgetPath, path, StringComparison.OrdinalIgnoreCase))
        {
            currentBudgetPath = budgetFiles.FirstOrDefault(File.Exists);
            if (HasBudget)
                LoadBudgetFromPath(currentBudgetPath!);
            else
            {
                columns = [..DefaultColumns];
                items = [];
            }
        }

        SaveBudgetIndex();
        RefreshGrid();
    }

    private void LoadBudgetIndex()
    {
        if (!File.Exists(BudgetIndexFile))
            return;

        try
        {
            var index = JsonSerializer.Deserialize<BudgetIndex>(File.ReadAllText(BudgetIndexFile), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            budgetFiles = index?.BudgetFiles?.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
            currentBudgetPath = string.IsNullOrWhiteSpace(index?.CurrentBudgetPath) ? budgetFiles.FirstOrDefault(File.Exists) : index.CurrentBudgetPath;
        }
        catch
        {
            budgetFiles = [];
            currentBudgetPath = null;
        }
    }

    private void SaveBudgetIndex()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(BudgetIndexFile)!);
        budgetFiles = budgetFiles.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var index = new BudgetIndex { CurrentBudgetPath = currentBudgetPath, BudgetFiles = budgetFiles };
        File.WriteAllText(BudgetIndexFile, JsonSerializer.Serialize(index, new JsonSerializerOptions { WriteIndented = true }));
    }

    private void UpdateBudgetVisibility()
    {
        bool hasBudget = HasBudget;
        if (gridHost is not null) gridHost.Visible = hasBudget;
        if (noBudgetPanel is not null) noBudgetPanel.Visible = !hasBudget;
        totalLabel.Visible = hasBudget;
        reminderPanel.Visible = hasBudget;
        CenterNoBudgetButton();
    }

    private void CenterNoBudgetButton()
    {
        if (noBudgetPanel is null || noBudgetButton is null) return;
        noBudgetButton.Location = new Point(
            Math.Max(0, (noBudgetPanel.ClientSize.Width - noBudgetButton.Width) / 2),
            Math.Max(0, (noBudgetPanel.ClientSize.Height - noBudgetButton.Height) / 2));
    }

    private void ImportBudget()
    {
        if (!HasBudget)
        {
            MessageBox.Show("Du skal oprette et budget, før du kan importere budgetdata.", "Intet budget", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            if (LoadFromDialog()) RefreshGrid();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Kunne ikke importere: {ex.Message}", "Fejl");
        }
    }

    private void SaveWithDialog()
    {
        using var sfd = new SaveFileDialog { Filter = "JSON (*.json)|*.json|CSV (*.csv)|*.csv", DefaultExt = "json", Title = "Eksporter budgetdata" };
        if (sfd.ShowDialog() != DialogResult.OK) return;
        if (sfd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var lines = new List<string> { string.Join(",", columns) };
            lines.AddRange(items.Select(it => string.Join(",", columns.Select(c => EscapeCsv(it.GetValueOrDefault(c, ""))))));
            File.WriteAllLines(sfd.FileName, lines);
        }
        else File.WriteAllText(sfd.FileName, JsonSerializer.Serialize(new Store { Columns = columns, Items = items, Settings = BuildSettings() }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private bool LoadFromDialog()
    {
        using var ofd = new OpenFileDialog { Filter = "Budget-filer|*.json;*.csv|Alle filer|*.*", Title = "Importer budgetdata" };
        if (ofd.ShowDialog() != DialogResult.OK) return false;
        if (ofd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var lines = File.ReadAllLines(ofd.FileName);
            if (lines.Length == 0) return false;
            columns = ParseCsvLine(lines[0]).Select(x => x.Trim()).ToList();
            items = lines.Skip(1).Where(x => !string.IsNullOrWhiteSpace(x)).Select(line =>
            {
                var vals = ParseCsvLine(line); var d = new Dictionary<string, string>();
                for (int i = 0; i < columns.Count; i++) d[columns[i]] = i < vals.Count ? vals[i] : "";
                return d;
            }).ToList();
        }
        else
        {
            var store = JsonSerializer.Deserialize<Store>(File.ReadAllText(ofd.FileName), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (store != null)
                ApplyLoadedStore(store);
        }

        EnsureDefaultColumns();

        return true;
    }

    private Settings BuildSettings() => new()
    {
        DarkMode = darkMode,
        SortColumn = sortColumn,
        SortReverse = sortDesc,
        TableFontSize = tableFontSize,
        HeadingFontSize = headingFontSize,
        AppFontFamily = appFontFamily,
        Language = language,
        OpenInTray = openInTray,
        MinimizeToTray = minimizeToTray,
        CloseToTray = closeToTray,
        OpenMinimized = openMinimized,
        ShowOnlyInTray = showOnlyInTray,
        FitWindowToGrid = fitWindowToGrid
    };

    private void SaveLocalData()
    {
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void SaveLocalDataImmediately()
    {
        saveTimer.Stop();
        if (!HasBudget)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(currentBudgetPath!)!);
        var store = new Store { Columns = columns, Items = items, Settings = BuildSettings() };
        File.WriteAllText(currentBudgetPath!, JsonSerializer.Serialize(store, new JsonSerializerOptions { WriteIndented = true }));
        SaveBudgetIndex();
    }
    private void LoadLocalData()
    {
        LoadBudgetIndex();
        if (!HasBudget && File.Exists(LegacyDataFile))
        {
            currentBudgetPath = LegacyDataFile;
            budgetFiles.Add(LegacyDataFile);
            SaveBudgetIndex();
        }

        if (HasBudget && !File.Exists(currentBudgetPath))
        {
            currentBudgetPath = budgetFiles.FirstOrDefault(File.Exists);
            SaveBudgetIndex();
        }

        if (!HasBudget)
        {
            columns = [..DefaultColumns];
            items = [];
            return;
        }

        LoadBudgetFromPath(currentBudgetPath!);
    }

    private void LoadBudgetFromPath(string path)
    {
        try
        {
            var s = JsonSerializer.Deserialize<Store>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (s != null)
                ApplyLoadedStore(s);
        }
        catch
        {
            columns = [..DefaultColumns];
            items = [];
        }
    }

    private void ApplyLoadedStore(Store store)
    {
        columns = store.Columns?.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct().ToList() ?? [..DefaultColumns];
        if (columns.Count == 0)
            columns = [..DefaultColumns];

        items = store.Items?.Where(row => row != null).Select(row => row.ToDictionary(kvp => kvp.Key, kvp => kvp.Value ?? "")).ToList() ?? [];

        var settings = store.Settings ?? new Settings();
        darkMode = true;
        sortColumn = string.IsNullOrWhiteSpace(settings.SortColumn) ? "Post" : settings.SortColumn;
        sortDesc = settings.SortReverse;
        tableFontSize = Math.Clamp(settings.TableFontSize <= 0 ? 9 : settings.TableFontSize, 8, 22);
        headingFontSize = Math.Clamp(settings.HeadingFontSize <= 0 ? 10 : settings.HeadingFontSize, 8, 24);
        appFontFamily = ResolveFontFamily(settings.AppFontFamily, appFontFamily);
        language = settings.Language == "en" ? "en" : "da";
        openInTray = settings.OpenInTray;
        minimizeToTray = settings.MinimizeToTray;
        closeToTray = settings.CloseToTray;
        openMinimized = settings.OpenMinimized;
        showOnlyInTray = settings.ShowOnlyInTray;
        fitWindowToGrid = settings.FitWindowToGrid;

        EnsureDefaultColumns();

        if (!columns.Contains(sortColumn))
            sortColumn = "Post";
    }

    private static string ResolveFontFamily(string? candidate, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(candidate))
        {
            try
            {
                using var testFont = new Font(candidate.Trim(), 10);
                return testFont.FontFamily.Name;
            }
            catch
            {
            }
        }

        return fallback;
    }

    private void EnsureDefaultColumns()
    {
        foreach (var required in DefaultColumns)
        {
            if (!columns.Contains(required))
                columns.Insert(Math.Min(columns.Count, Array.IndexOf(DefaultColumns, required)), required);
        }
        foreach (var row in items)
        {
            foreach (var required in DefaultColumns)
                row.TryAdd(required, required == "Metode" ? MethodOptions[0] : "");
        }
    }

    private static string EscapeCsv(string value) => value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;

    private static List<string> ParseCsvLine(string line)
    {
        var values = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == ',' && !inQuotes)
            {
                values.Add(current.ToString());
                current.Clear();
            }
            else current.Append(ch);
        }
        values.Add(current.ToString());
        return values;
    }
}

public class ItemForm : Form
{
    public Dictionary<string, string>? Result { get; private set; }
    public bool DeleteRequested { get; private set; }
    private readonly Dictionary<string, Control> controls = [];
    private readonly ComboBox methodCombo = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox otherMethod = new();

    public ItemForm(List<string> columns, Dictionary<string, string>? initial, string[] methods, string appFontFamily, string language = "da", bool allowDelete = false)
    {
        Text = language == "en" ? "Add/edit item" : "Tilføj/rediger post"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; StartPosition = FormStartPosition.CenterParent; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(12), ColumnCount = 2 };
        int row = 0;
        foreach (var col in columns)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(new Label { Text = (language == "en" ? BudgetForm.ColumnEnglish.GetValueOrDefault(col, col) : col) + ":", AutoSize = true }, 0, row);
            if (col == "Metode")
            {
                var p = new FlowLayoutPanel { AutoSize = true };
                methodCombo.Items.AddRange(methods.Concat([language == "en" ? "Other" : "Andet"]).ToArray());
                var val = initial?.GetValueOrDefault(col, methods[0]) ?? methods[0];
                methodCombo.SelectedItem = methods.Contains(val) ? val : (language == "en" ? "Other" : "Andet");
                otherMethod.Text = methods.Contains(val) ? "" : val;
                methodCombo.SelectedIndexChanged += (_, _) => otherMethod.Enabled = IsOtherSelected(language);
                otherMethod.Enabled = IsOtherSelected(language);
                p.Controls.Add(methodCombo); p.Controls.Add(otherMethod); layout.Controls.Add(p, 1, row); controls[col] = methodCombo;
            }
            else
            {
                if (col == "Noter")
                {
                    var notes = new NotesRichTextBox(language)
                    {
                        Width = 420,
                        Height = 150,
                        MinimumSize = new Size(420, 100),
                        RtfContent = initial?.GetValueOrDefault(col, "") ?? ""
                    };
                    notes.EditorSizeChanged += (_, _) =>
                    {
                        int wantedHeight = Math.Clamp(notes.ContentHeight + 12, 100, 500);
                        if (notes.Height != wantedHeight)
                        {
                            notes.Height = wantedHeight;
                            PerformLayout();
                        }
                    };
                    layout.Controls.Add(notes, 1, row);
                    controls[col] = notes;
                }
                else if (col == "Udløber")
                {
                    var p = new FlowLayoutPanel { AutoSize = true };
                    var tb = new TextBox { Width = 160, Text = initial?.GetValueOrDefault(col, "") ?? "" };
                    var pick = new Button { Text = language == "en" ? "Choose date" : "Vælg dato", AutoSize = true };
                    pick.Click += (_, _) =>
                    {
                        using var dateForm = new DatePickerForm(tb.Text, appFontFamily);
                        if (dateForm.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dateForm.SelectedDate))
                            tb.Text = dateForm.SelectedDate;
                    };
                    p.Controls.Add(tb);
                    p.Controls.Add(pick);
                    layout.Controls.Add(p, 1, row);
                    controls[col] = tb;
                }
                else
                {
                    var tb = new TextBox { Width = 240, Text = initial?.GetValueOrDefault(col, "") ?? "" };
                    layout.Controls.Add(tb, 1, row); controls[col] = tb;
                }
            }
            row++;
        }
        var btns = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        var cancel = new Button { Text = language == "en" ? "Cancel" : "Annuller", DialogResult = DialogResult.Cancel };
        var save = new Button { Text = language == "en" ? "Save" : "Gem" };
        save.Click += (_, _) => OnSave(columns, language);
        btns.Controls.Add(cancel); btns.Controls.Add(save);
        if (allowDelete)
        {
            var delete = new Button { Text = language == "en" ? "Delete item" : "Slet post", Tag = "danger" };
            delete.Click += (_, _) =>
            {
                if (MessageBox.Show(language == "en" ? "Delete this item?" : "Vil du slette denne post?", language == "en" ? "Delete" : "Slet", MessageBoxButtons.YesNo) != DialogResult.Yes)
                    return;
                DeleteRequested = true;
                DialogResult = DialogResult.OK;
                Close();
            };
            btns.Controls.Add(delete);
        }
        layout.Controls.Add(btns, 0, row); layout.SetColumnSpan(btns, 2);
        Controls.Add(layout);
        DialogTheme.Apply(this, appFontFamily);
        AcceptButton = save; CancelButton = cancel;
    }

    private bool IsOtherSelected(string language) => string.Equals((string?)methodCombo.SelectedItem, language == "en" ? "Other" : "Andet", StringComparison.Ordinal);

    private void OnSave(List<string> columns, string language)
    {
        var d = new Dictionary<string, string>();
        foreach (var col in columns)
            d[col] = controls[col] switch
            {
                NotesRichTextBox notes => notes.RtfContent,
                TextBox tb => tb.Text.Trim(),
                _ => (string?)methodCombo.SelectedItem ?? ""
            };
        if (string.IsNullOrWhiteSpace(d.GetValueOrDefault("Post"))) { MessageBox.Show("'Post' må ikke være tom.", "Fejl"); return; }
        if (string.IsNullOrWhiteSpace(d.GetValueOrDefault("Udbyder"))) { MessageBox.Show("'Udbyder' må ikke være tom.", "Fejl"); return; }
        if (!int.TryParse(d.GetValueOrDefault("Beløb", "").Replace(".", "").Replace(" ", ""), out var amt)) { MessageBox.Show("'Beløb' skal være et helt tal i kroner uden decimaler.", "Fejl"); return; }
        d["Beløb"] = amt.ToString();
        if (IsOtherSelected(language)) { if (string.IsNullOrWhiteSpace(otherMethod.Text)) { MessageBox.Show("Skriv en metode, når du vælger 'Andet'.", "Fejl"); return; } d["Metode"] = otherMethod.Text.Trim(); }
        if (d.TryGetValue("Udløber", out var exp) && !string.IsNullOrWhiteSpace(exp))
        {
            if (!ExpiryDateUtils.TryParse(exp, out var parsedExpiry)) { MessageBox.Show("Udløber skal være en gyldig dato.", "Fejl"); return; }
            d["Udløber"] = ExpiryDateUtils.Format(parsedExpiry);
        }
        Result = d; DialogResult = DialogResult.OK; Close();
    }
}

public sealed class NotesRichTextBox : RichTextBox
{
    private static readonly Regex RtfLinkRegex = new("\\\\field\\s*\\{\\\\\\*\\\\fldinst\\s+HYPERLINK\\s+\\\"(?<url>[^\\\"]+)\\\"\\s*\\}\\s*\\{\\\\fldrslt\\s+(?<text>.*?)\\}", RegexOptions.Compiled | RegexOptions.Singleline);
    private readonly string language;
    private string? contextUrl;
    private string? contextText;

    public event EventHandler? EditorSizeChanged;
    public int ContentHeight { get; private set; } = 100;

    public NotesRichTextBox(string language)
    {
        this.language = language;
        DetectUrls = true;
        AutoWordSelection = false;
        ScrollBars = RichTextBoxScrollBars.Vertical;
        EnableAutoDragDrop = false;
        AcceptsTab = true;
        LinkClicked += (_, e) => OpenLink(e.LinkText);
        ContentsResized += (_, e) =>
        {
            ContentHeight = Math.Max(100, e.NewRectangle.Height);
            EditorSizeChanged?.Invoke(this, EventArgs.Empty);
        };
        MouseDown += OnEditorMouseDown;
    }

    public string RtfContent
    {
        get => Rtf;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                Clear();
            else if (value.StartsWith(@"{\rtf", StringComparison.Ordinal))
                Rtf = value;
            else
                Text = value; // Compatibility with notes saved by older versions.
        }
    }

    public static string GetPlainText(string value)
    {
        if (!value.StartsWith(@"{\rtf", StringComparison.Ordinal))
            return value;
        using var box = new RichTextBox();
        try { box.Rtf = value; return box.Text.Replace("\r\n", " ").Trim(); }
        catch (ArgumentException) { return value; }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.V) && Clipboard.ContainsText())
        {
            string pasted = Clipboard.GetText().Trim();
            if (Uri.TryCreate(pasted, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                InsertLink(CreateLinkCaption(uri), uri.AbsoluteUri);
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static string CreateLinkCaption(Uri uri)
    {
        string path = Uri.UnescapeDataString(uri.AbsolutePath).Trim('/');
        string lastPart = path.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
        return string.IsNullOrWhiteSpace(lastPart) ? uri.Host : $"{uri.Host} – {lastPart.Replace('-', ' ').Replace('_', ' ')}";
    }

    private void InsertLink(string caption, string url)
    {
        static string Escape(string value) => value.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}").Replace("\"", "\\\"");
        string fragment = "{\\rtf1\\ansi{\\field{\\*\\fldinst HYPERLINK \\\"" + Escape(url) + "\\\"}{\\fldrslt " + Escape(caption) + "}}}";
        SelectedRtf = fragment;
        SelectionStart = Math.Min(TextLength, SelectionStart + caption.Length);
    }

    private void OnEditorMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right)
            return;

        int position = GetCharIndexFromPosition(e.Location);
        (contextText, contextUrl) = FindLinkAt(position);
        if (contextUrl is null)
            return;

        var menu = new ContextMenuStrip();
        menu.Items.Add(language == "en" ? "Open link" : "Åbn link", null, (_, _) => OpenLink(contextUrl));
        menu.Items.Add(language == "en" ? "Copy full link" : "Kopier hele linket", null, (_, _) => Clipboard.SetText(contextUrl));
        menu.Items.Add(language == "en" ? "Remove link" : "Fjern link", null, (_, _) => RemoveContextLink());
        menu.Show(this, e.Location);
    }

    private (string? Text, string? Url) FindLinkAt(int position)
    {
        foreach (Match match in RtfLinkRegex.Matches(Rtf))
        {
            string display = Regex.Replace(match.Groups["text"].Value, @"\\[a-z]+\d* ?|[{}]", "");
            int start = Text.IndexOf(display, StringComparison.Ordinal);
            if (start >= 0 && position >= start && position <= start + display.Length)
                return (display, match.Groups["url"].Value.Replace(@"\\", "\\"));
        }
        return (null, null);
    }

    private void RemoveContextLink()
    {
        if (contextText is null) return;
        int start = Text.IndexOf(contextText, StringComparison.Ordinal);
        if (start < 0) return;
        Select(start, contextText.Length);
        SelectedText = contextText;
    }

    private static void OpenLink(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}



public static class ExpiryDateUtils
{
    private static readonly CultureInfo DanishCulture = CultureInfo.GetCultureInfo("da-DK");
    public const string DisplayFormat = "dd. MMM yyyy";
    private static readonly string[] AcceptedFormats = [DisplayFormat, "dd-MM-yyyy"];

    public static bool TryParse(string? value, out DateTime date) =>
        DateTime.TryParseExact(value, AcceptedFormats, DanishCulture, DateTimeStyles.AllowWhiteSpaces, out date);

    public static string Format(DateTime date)
    {
        var month = date.ToString("MMMM", DanishCulture).ToLowerInvariant();
        var shortMonth = month.Length >= 3 ? month[..3] : month;
        return $"{date:dd}. {shortMonth}. {date:yyyy}";
    }
}

public class BudgetIndex { public string? CurrentBudgetPath { get; set; } public List<string> BudgetFiles { get; set; } = []; }
public class Store { public List<string> Columns { get; set; } = []; public List<Dictionary<string, string>> Items { get; set; } = []; public Settings Settings { get; set; } = new(); }
public class Settings {
    [JsonPropertyName("dark_mode")] public bool DarkMode { get; set; }
    [JsonPropertyName("sort_column")] public string SortColumn { get; set; } = "Post";
    [JsonPropertyName("sort_reverse")] public bool SortReverse { get; set; }
    [JsonPropertyName("table_font_size")] public int TableFontSize { get; set; } = 9;
    [JsonPropertyName("heading_font_size")] public int HeadingFontSize { get; set; } = 10;
    [JsonPropertyName("app_font_family")] public string AppFontFamily { get; set; } = "Segoe UI";
    [JsonPropertyName("language")] public string Language { get; set; } = "da";
    [JsonPropertyName("open_in_tray")] public bool OpenInTray { get; set; }
    [JsonPropertyName("minimize_to_tray")] public bool MinimizeToTray { get; set; }
    [JsonPropertyName("close_to_tray")] public bool CloseToTray { get; set; }
    [JsonPropertyName("open_minimized")] public bool OpenMinimized { get; set; }
    [JsonPropertyName("show_only_in_tray")] public bool ShowOnlyInTray { get; set; }
    [JsonPropertyName("fit_window_to_grid")] public bool FitWindowToGrid { get; set; } = true;
}

public class DatePickerForm : Form
{
    public string? SelectedDate { get; private set; }
    public DatePickerForm(string initialValue, string appFontFamily)
    {
        Text = "Vælg udløbsdato";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        var picker = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = ExpiryDateUtils.DisplayFormat, Width = 140 };
        if (ExpiryDateUtils.TryParse(initialValue, out var dt)) picker.Value = dt;
        var ok = new Button { Text = "Vælg", DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Annuller", DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) => SelectedDate = ExpiryDateUtils.Format(picker.Value);
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(12) };
        panel.Controls.Add(picker); panel.Controls.Add(ok); panel.Controls.Add(cancel);
        Controls.Add(panel);
        DialogTheme.Apply(this, appFontFamily);
        Font = new Font(appFontFamily, 10);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}

public sealed record ColumnAddResult(string Name, int Index);

public class ColumnAddForm : Form
{
    private readonly TextBox nameTextBox = new() { Width = 240 };
    private readonly ComboBox placementComboBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly IReadOnlyList<string> columns;

    private ColumnAddForm(IReadOnlyList<string> columns, string appFontFamily)
    {
        this.columns = columns;
        Text = "Tilføj kolonne";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(12), ColumnCount = 2 };
        layout.Controls.Add(new Label { Text = "Navn:", AutoSize = true }, 0, 0);
        layout.Controls.Add(nameTextBox, 1, 0);
        layout.Controls.Add(new Label { Text = "Placering:", AutoSize = true }, 0, 1);
        placementComboBox.Items.Add("Sidst");
        foreach (var column in columns)
            placementComboBox.Items.Add($"Før {column}");
        placementComboBox.SelectedIndex = 0;
        layout.Controls.Add(placementComboBox, 1, 1);

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        var cancel = new Button { Text = "Annuller", DialogResult = DialogResult.Cancel };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        layout.Controls.Add(buttons, 0, 2);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        DialogTheme.Apply(this, appFontFamily);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    public static ColumnAddResult? Show(IWin32Window owner, IReadOnlyList<string> columns, string appFontFamily)
    {
        using var form = new ColumnAddForm(columns, appFontFamily);
        if (form.ShowDialog(owner) != DialogResult.OK)
            return null;

        string name = form.nameTextBox.Text.Trim();
        int index = form.placementComboBox.SelectedIndex <= 0 ? columns.Count : form.placementComboBox.SelectedIndex - 1;
        return new ColumnAddResult(name, index);
    }
}

public class ColumnDeleteForm : Form
{
    private readonly ComboBox columnComboBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };

    private ColumnDeleteForm(IReadOnlyList<string> customColumns, string appFontFamily)
    {
        Text = "Slet kolonne";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(12), ColumnCount = 2 };
        layout.Controls.Add(new Label { Text = "Kolonne:", AutoSize = true }, 0, 0);
        columnComboBox.Items.AddRange(customColumns.Cast<object>().ToArray());
        columnComboBox.SelectedIndex = 0;
        layout.Controls.Add(columnComboBox, 1, 0);

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        var cancel = new Button { Text = "Annuller", DialogResult = DialogResult.Cancel };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        layout.Controls.Add(buttons, 0, 1);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        DialogTheme.Apply(this, appFontFamily);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    public static string? Show(IWin32Window owner, IReadOnlyList<string> customColumns, string appFontFamily)
    {
        using var form = new ColumnDeleteForm(customColumns, appFontFamily);
        return form.ShowDialog(owner) == DialogResult.OK ? (string?)form.columnComboBox.SelectedItem : null;
    }
}

public static class DialogTheme
{
    private static readonly Color Background = Color.FromArgb(31, 31, 31);
    private static readonly Color PanelBackground = Color.FromArgb(42, 42, 42);
    private static readonly Color FieldBackground = Color.FromArgb(39, 39, 39);
    private static readonly Color Foreground = Color.FromArgb(242, 242, 242);
    private static readonly Color Border = Color.FromArgb(105, 105, 105);

    public static void Apply(Form form, string fontFamily)
    {
        form.BackColor = Background;
        form.ForeColor = Foreground;
        form.Font = new Font(fontFamily, 10f);
        TitleBarTheme.EnableDarkMode(form.Handle);
        ApplyToControls(form.Controls);
        form.HandleCreated += (_, _) => TitleBarTheme.EnableDarkMode(form.Handle);
    }

    private static void ApplyToControls(Control.ControlCollection controls)
    {
        foreach (Control control in controls)
        {
            switch (control)
            {
                case TextBox textBox:
                    textBox.BackColor = FieldBackground;
                    textBox.ForeColor = Foreground;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case ComboBox comboBox:
                    comboBox.BackColor = FieldBackground;
                    comboBox.ForeColor = Foreground;
                    break;
                case Button button:
                    bool isDanger = string.Equals(button.Tag as string, "danger", StringComparison.OrdinalIgnoreCase);
                    button.BackColor = isDanger ? Color.FromArgb(192, 57, 43) : PanelBackground;
                    button.ForeColor = Color.White;
                    button.FlatStyle = FlatStyle.Flat;
                    button.AutoSize = true;
                    button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    button.MinimumSize = new Size(Math.Max(button.MinimumSize.Width, 90), Math.Max(button.MinimumSize.Height, 28));
                    button.Padding = new Padding(10, 3, 10, 3);
                    button.FlatAppearance.BorderColor = Border;
                    button.FlatAppearance.MouseOverBackColor = isDanger ? Color.FromArgb(231, 76, 60) : Color.FromArgb(0, 120, 215);
                    button.FlatAppearance.MouseDownBackColor = isDanger ? Color.FromArgb(146, 43, 33) : Color.FromArgb(0, 90, 170);
                    break;
                case DateTimePicker picker:
                    picker.CalendarMonthBackground = FieldBackground;
                    picker.CalendarForeColor = Foreground;
                    picker.CalendarTitleBackColor = PanelBackground;
                    picker.CalendarTitleForeColor = Foreground;
                    break;
                case Panel or TableLayoutPanel or FlowLayoutPanel:
                    control.BackColor = Background;
                    control.ForeColor = Foreground;
                    break;
                default:
                    control.BackColor = Background;
                    control.ForeColor = Foreground;
                    break;
            }

            if (control.HasChildren)
                ApplyToControls(control.Controls);
        }
    }
}

public static class Prompt
{
    public static string? Show(string text, string caption, string initialValue = "")
    {
        using var f = new Form() { Width = 420, Height = 150, Text = caption, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog };
        var l = new Label() { Left = 12, Top = 12, Text = text, AutoSize = true };
        var t = new TextBox() { Left = 12, Top = 36, Width = 380, Text = initialValue };
        var ok = new Button() { Text = "OK", Left = 200, Width = 90, Top = 72, DialogResult = DialogResult.OK };
        var cancel = new Button() { Text = "Annuller", Left = 296, Width = 96, Top = 72, DialogResult = DialogResult.Cancel };
        f.Controls.AddRange([l, t, ok, cancel]); f.AcceptButton = ok; f.CancelButton = cancel;
        DialogTheme.Apply(f, "Segoe UI");
        return f.ShowDialog() == DialogResult.OK ? t.Text : null;
    }
}

public static class AppIconLoader
{
    private const string IconFileName = "ikon.ico";

    public static Icon? LoadIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, IconFileName);
        return File.Exists(iconPath) ? new Icon(iconPath) : null;
    }
}

public static class MenuIconLoader
{
    private const string ImageFileName = "menu.png";

    public static Image? LoadImage()
    {
        var imagePath = Path.Combine(AppContext.BaseDirectory, ImageFileName);
        return File.Exists(imagePath) ? Image.FromFile(imagePath) : null;
    }
}

public static class TitleBarTheme
{
    private const int DwmWindowAttributeUseImmersiveDarkMode = 20;
    private const int DwmWindowAttributeUseImmersiveDarkModeBefore20H1 = 19;

    public static void EnableDarkMode(IntPtr handle)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763) || handle == IntPtr.Zero)
            return;

        var enabled = 1;
        var attribute = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18985)
            ? DwmWindowAttributeUseImmersiveDarkMode
            : DwmWindowAttributeUseImmersiveDarkModeBefore20H1;

        DwmSetWindowAttribute(handle, attribute, ref enabled, Marshal.SizeOf<int>());
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);
}

public class DarkGridScrollBar : Control
{
    private readonly DataGridView grid;
    private Rectangle thumbBounds = Rectangle.Empty;
    private bool dragging;
    private int dragOffset;

    public DarkGridScrollBar(DataGridView grid)
    {
        this.grid = grid;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(31, 31, 31);
        ForeColor = Color.FromArgb(112, 112, 112);
        Cursor = Cursors.Hand;
    }

    public void UpdateFromGrid()
    {
        Visible = grid.Rows.Count > SafeDisplayedRowCount();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.Clear(Color.FromArgb(31, 31, 31));
        using var trackBrush = new SolidBrush(Color.FromArgb(31, 31, 31));
        e.Graphics.FillRectangle(trackBrush, ClientRectangle);

        thumbBounds = CalculateThumbBounds();
        if (thumbBounds == Rectangle.Empty)
            return;

        using var thumbBrush = new SolidBrush(Color.FromArgb(112, 112, 112));
        e.Graphics.FillRectangle(thumbBrush, thumbBounds);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || thumbBounds == Rectangle.Empty)
            return;

        if (thumbBounds.Contains(e.Location))
        {
            dragging = true;
            dragOffset = e.Y - thumbBounds.Top;
            Capture = true;
        }
        else
        {
            ScrollToValue(ValueFromY(e.Y - thumbBounds.Height / 2));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging)
            ScrollToValue(ValueFromY(e.Y - dragOffset));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        dragging = false;
        Capture = false;
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        ScrollWheel(e.Delta);
    }

    public void ScrollWheel(int delta)
    {
        int direction = delta > 0 ? -1 : 1;
        ScrollToValue(SafeFirstDisplayedRowIndex() + direction * SystemInformation.MouseWheelScrollLines);
    }

    private Rectangle CalculateThumbBounds()
    {
        int rowCount = grid.Rows.Count;
        int visibleRows = SafeDisplayedRowCount();
        int maxValue = Math.Max(0, rowCount - visibleRows);
        if (rowCount == 0 || maxValue == 0 || ClientSize.Height <= 0)
            return Rectangle.Empty;

        int thumbHeight = Math.Clamp((int)Math.Round(ClientSize.Height * (visibleRows / (double)rowCount)), 32, ClientSize.Height);
        int travel = Math.Max(1, ClientSize.Height - thumbHeight);
        int top = (int)Math.Round(travel * (SafeFirstDisplayedRowIndex() / (double)maxValue));
        return new Rectangle(Width / 2 - 2, top, 4, thumbHeight);
    }

    private int ValueFromY(int y)
    {
        int visibleRows = SafeDisplayedRowCount();
        int maxValue = Math.Max(0, grid.Rows.Count - visibleRows);
        int travel = Math.Max(1, ClientSize.Height - Math.Max(thumbBounds.Height, 32));
        return Math.Clamp((int)Math.Round(maxValue * (y / (double)travel)), 0, maxValue);
    }

    private void ScrollToValue(int value)
    {
        if (grid.Rows.Count == 0)
            return;

        int maxValue = Math.Max(0, grid.Rows.Count - SafeDisplayedRowCount());
        int target = Math.Clamp(value, 0, maxValue);
        try
        {
            grid.FirstDisplayedScrollingRowIndex = target;
        }
        catch (InvalidOperationException)
        {
            return;
        }

        Invalidate();
    }

    private int SafeDisplayedRowCount()
    {
        try
        {
            return Math.Max(1, grid.DisplayedRowCount(false));
        }
        catch (InvalidOperationException)
        {
            return Math.Max(1, grid.Height / Math.Max(1, grid.RowTemplate.Height));
        }
    }

    private int SafeFirstDisplayedRowIndex()
    {
        try
        {
            return grid.FirstDisplayedScrollingRowIndex < 0 ? 0 : grid.FirstDisplayedScrollingRowIndex;
        }
        catch (InvalidOperationException)
        {
            return 0;
        }
    }
}

public static class ScrollBarTheme
{
    public static void EnableDarkMode(IntPtr handle)
    {
        if (!OperatingSystem.IsWindows() || handle == IntPtr.Zero)
            return;

        SetWindowTheme(handle, "DarkMode_Explorer", null);
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string? pszSubAppName, string? pszSubIdList);
}

public class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkMenuColorTable()) { }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Color.White;
        base.OnRenderArrow(e);
    }
}

public class DarkMenuColorTable : ProfessionalColorTable
{
    public override Color MenuItemSelected => Color.FromArgb(0, 120, 215);
    public override Color MenuItemSelectedGradientBegin => Color.FromArgb(0, 120, 215);
    public override Color MenuItemSelectedGradientEnd => Color.FromArgb(0, 120, 215);
    public override Color MenuItemPressedGradientBegin => Color.FromArgb(0, 90, 170);
    public override Color MenuItemPressedGradientMiddle => Color.FromArgb(0, 90, 170);
    public override Color MenuItemPressedGradientEnd => Color.FromArgb(0, 90, 170);
    public override Color MenuItemBorder => Color.FromArgb(0, 120, 215);
    public override Color MenuBorder => Color.FromArgb(90, 90, 90);
    public override Color ToolStripDropDownBackground => Color.FromArgb(42, 42, 42);
    public override Color ImageMarginGradientBegin => Color.FromArgb(42, 42, 42);
    public override Color ImageMarginGradientMiddle => Color.FromArgb(42, 42, 42);
    public override Color ImageMarginGradientEnd => Color.FromArgb(42, 42, 42);
}
