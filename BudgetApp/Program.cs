using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Data;

namespace BudgetApp;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

public class MainForm : Form
{
    private const string AppTitle = "Budget";
    private static readonly string[] DefaultColumns = ["Post", "Udbyder", "Metode", "Beløb"];
    private static readonly string[] MethodOptions = ["Mastercard", "Betalingsservice", "PayPal", "Bankoverførsel"];

    private readonly string dataFile;
    private readonly DataGridView grid = new();
    private readonly Label totalLabel = new();
    private readonly FlowLayoutPanel reminders = new();
    private readonly List<Dictionary<string, string>> items = [];
    private readonly List<string> columns = [..DefaultColumns];
    private MenuStrip? menuStrip;
    private FlowLayoutPanel? buttonBar;
    private bool darkMode = true;
    private float gridFontSize = 10f;

    public MainForm()
    {
        Text = AppTitle;
        Width = 980; Height = 620; MinimumSize = new Size(860, 520);
        dataFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Budget", "budget_data.json");
        BuildUi();
        LoadData();
        RefreshTable();
    }

    private void BuildUi()
    {
        var menu = new MenuStrip();
        menuStrip = menu;
        menu.Renderer = new SettingsMenuRenderer();
        var settings = new ToolStripMenuItem("Indstillinger");
        settings.DropDownItems.Add("Importer budget...", null, (_, _) => ImportBudget());
        settings.DropDownItems.Add("Eksporter budget...", null, (_, _) => ExportBudget());
        settings.DropDownItems.Add("Tilføj 'Udløber'-kolonne", null, (_, _) => AddExpiryColumn());
        settings.DropDownItems.Add("Tilføj kolonne...", null, (_, _) => AddColumn());
        settings.DropDownItems.Add("Skriftstørrelse i skema...", null, (_, _) => ChangeGridFontSize());
        settings.DropDownItems.Add("Dark mode", null, (_, _) => { darkMode = !darkMode; ApplyTheme(); SaveData(); });
        settings.DropDownItems.Add("Nulstil data", null, (_, _) => { items.Clear(); columns.Clear(); columns.AddRange(DefaultColumns); RefreshTable(); SaveData(); });
        menu.Items.Add(settings);
        MainMenuStrip = menu;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(10) };
        buttonBar = buttons;
        buttons.Controls.Add(MakeButton("Tilføj post", (_, _) => AddItem()));
        buttons.Controls.Add(MakeButton("Rediger post", (_, _) => EditItem()));
        buttons.Controls.Add(MakeButton("Slet post", (_, _) => DeleteItem()));

        reminders.Dock = DockStyle.Fill; reminders.FlowDirection = FlowDirection.TopDown; reminders.AutoScroll = true; reminders.WrapContents = false;
        reminders.Padding = new Padding(4, 2, 4, 2);
        buttons.Controls.Add(reminders);
        reminders.SizeChanged += (_, _) => DrawReminders();

        grid.Dock = DockStyle.Fill; grid.AllowUserToAddRows = false; grid.ReadOnly = true; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.RowHeadersVisible = false;
        grid.MultiSelect = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.AllowUserToResizeColumns = false;
        grid.AllowUserToResizeRows = false;
        grid.RowTemplate.Height = 30;
        grid.ColumnHeaderMouseClick += (_, e) => SortBy(columns[e.ColumnIndex]);
        grid.MouseDown += (_, e) =>
        {
            var hit = grid.HitTest(e.X, e.Y);
            if (hit.Type == DataGridViewHitTestType.None || hit.Type == DataGridViewHitTestType.ColumnHeader)
            {
                grid.ClearSelection();
                grid.CurrentCell = null;
            }
        };

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 45 };
        totalLabel.Dock = DockStyle.Right; totalLabel.Font = new Font("Segoe UI", 16, FontStyle.Bold); totalLabel.Padding = new Padding(0,8,10,0);
        bottom.Controls.Add(totalLabel);

        var gridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 10, 0) };
        gridHost.Controls.Add(grid);
        Controls.Add(gridHost); Controls.Add(bottom); Controls.Add(buttons); Controls.Add(menu);
        ApplyTheme();
        FormClosing += (_, _) => SaveData();
        MouseDown += (_, _) => { grid.ClearSelection(); grid.CurrentCell = null; };
    }

    private Button MakeButton(string txt, EventHandler onClick)
    {
        var b = new Button { Text = txt, AutoSize = true, Margin = new Padding(0,0,8,0) }; b.Click += onClick; return b;
    }

    private void RefreshTable()
    {
        NormalizeColumnOrder();
        grid.Columns.Clear();
        foreach (var c in columns) grid.Columns.Add(c, c);
        foreach (DataGridViewColumn col in grid.Columns) col.FillWeight = col.Name == "Post" ? 140 : 100;
        foreach (DataGridViewColumn col in grid.Columns) col.SortMode = DataGridViewColumnSortMode.Programmatic;
        grid.Rows.Clear();
        foreach (var row in items)
        {
            grid.Rows.Add(columns.Select(c => c == "Beløb" ? FormatDkk(Get(row,c)) : Get(row,c)).ToArray());
        }
        var total = items.Sum(i => ParseInt(Get(i, "Beløb")));
        totalLabel.Text = FormatDkk(total.ToString());
        DrawReminders();
    }

    private void DrawReminders()
    {
        reminders.Controls.Clear();
        if (!columns.Contains("Udløber")) return;
        var today = DateOnly.FromDateTime(DateTime.Today);
        var upcoming = items.Select(i => new { Post = Get(i,"Post"), D = ParseDate(Get(i,"Udløber")) })
            .Where(x => x.D is not null)
            .Select(x => new { x.Post, D=x.D!.Value, Days=(x.D.Value.DayNumber-today.DayNumber) })
            .Where(x => x.Days >= 0 && x.Days <= 5)
            .OrderBy(x => x.Days).ThenBy(x => x.Post);
        foreach (var u in upcoming)
        {
            var lbl = new Label { AutoSize = true, MaximumSize = new Size(Math.Max(120, reminders.ClientSize.Width - 16), 0), BackColor = Color.FromArgb(146,225,138), ForeColor = Color.FromArgb(0,59,0), Padding = new Padding(8),
                Text = $"Reminder: '{u.Post}' udløber {(u.Days==0?"i dag":$"om {u.Days} dage")} ({u.D:dd-MM-yyyy})"};
            reminders.Controls.Add(lbl);
        }
    }

    private void AddItem() => OpenItemDialog(null);
    private void EditItem() { if (grid.SelectedRows.Count == 0) return; OpenItemDialog(items[grid.SelectedRows[0].Index], grid.SelectedRows[0].Index); }
    private void DeleteItem() { if (grid.SelectedRows.Count == 0) return; items.RemoveAt(grid.SelectedRows[0].Index); RefreshTable(); SaveData(); }

    private void OpenItemDialog(Dictionary<string,string>? existing, int? index = null)
    {
        using var f = new Form { Text = "Tilføj/rediger post", Width = 430, Height = 80 + columns.Count * 36, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent };
        var inputs = new Dictionary<string, Control>();
        int y = 10;
        foreach (var c in columns)
        {
            f.Controls.Add(new Label { Text = c + ":", Left = 10, Top = y+4, Width = 100 });
            Control inp;
            if (c == "Metode")
            {
                var cb = new ComboBox { Left = 120, Top = y, Width = 200, DropDownStyle = ComboBoxStyle.DropDown };
                cb.Items.AddRange(MethodOptions.Cast<object>().ToArray());
                cb.Text = existing is null ? MethodOptions[0] : Get(existing, c);
                inp = cb;
            }
            else if (c == "Udløber")
            {
                inp = new DateTimePicker { Left = 120, Top = y, Width = 200, Format = DateTimePickerFormat.Custom, CustomFormat = "dd-MM-yyyy" };
                if (ParseDate(existing is null ? "" : Get(existing,c)) is DateOnly d) ((DateTimePicker)inp).Value = d.ToDateTime(TimeOnly.MinValue);
            }
            else
            {
                inp = new TextBox { Left = 120, Top = y, Width = 200, Text = existing is null ? "" : Get(existing, c) };
            }
            f.Controls.Add(inp); inputs[c] = inp; y += 34;
        }
        var ok = new Button { Text = "Gem", Left = 245, Top = y + 5, DialogResult = DialogResult.OK };
        f.Controls.Add(ok); f.AcceptButton = ok;
        if (f.ShowDialog(this) != DialogResult.OK) return;

        var row = new Dictionary<string, string>();
        foreach (var c in columns)
        {
            var val = inputs[c] switch
            {
                TextBox t => t.Text.Trim(),
                ComboBox cb => cb.Text.Trim(),
                DateTimePicker dt => DateOnly.FromDateTime(dt.Value).ToString("dd-MM-yyyy"),
                _ => ""
            };
            row[c] = val;
        }
        if (!row.ContainsKey("Post") || string.IsNullOrWhiteSpace(row["Post"])) { MessageBox.Show("'Post' må ikke være tom."); return; }
        if (!row.ContainsKey("Udbyder") || string.IsNullOrWhiteSpace(row["Udbyder"])) { MessageBox.Show("'Udbyder' må ikke være tom."); return; }
        row["Beløb"] = ParseInt(Get(row,"Beløb")).ToString();

        if (index is null) items.Add(row); else items[index.Value] = row;
        SortBy("Post", false); SaveData();
    }

    private void SortBy(string column, bool toggle = true)
    {
        items.Sort((a,b) =>
        {
            var av = Get(a,column); var bv = Get(b,column);
            if (column == "Beløb") return ParseInt(av).CompareTo(ParseInt(bv));
            if (column == "Udløber") return Nullable.Compare(ParseDate(av), ParseDate(bv));
            return string.Compare(av, bv, StringComparison.OrdinalIgnoreCase);
        });
        RefreshTable();
    }

    private void AddColumn()
    {
        var name = Microsoft.VisualBasic.Interaction.InputBox("Navn på ny kolonne:", "Ny kolonne", "").Trim();
        if (string.IsNullOrWhiteSpace(name) || columns.Contains(name)) return;
        columns.Add(name); foreach (var it in items) it[name] = ""; RefreshTable(); SaveData();
    }
    private void AddExpiryColumn() { if (!columns.Contains("Udløber")) { columns.Add("Udløber"); foreach (var it in items) it["Udløber"] = ""; RefreshTable(); SaveData(); } }
    private void ChangeGridFontSize()
    {
        var current = gridFontSize.ToString(CultureInfo.InvariantCulture);
        var input = Microsoft.VisualBasic.Interaction.InputBox("Angiv skriftstørrelse for skema (fx 10 eller 11.5):", "Skriftstørrelse", current).Trim();
        if (string.IsNullOrWhiteSpace(input)) return;
        if (!float.TryParse(input.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var newSize))
        {
            MessageBox.Show("Ugyldig skriftstørrelse.");
            return;
        }
        gridFontSize = Math.Clamp(newSize, 8f, 24f);
        grid.RowTemplate.Height = (int)Math.Ceiling(gridFontSize * 2.2f);
        ApplyTheme();
        RefreshTable();
        SaveData();
    }

    private void NormalizeColumnOrder()
    {
        var postIdx = columns.IndexOf("Post");
        if (postIdx > 0)
        {
            columns.RemoveAt(postIdx);
            columns.Insert(0, "Post");
        }
    }

    private void ExportBudget()
    {
        using var sfd = new SaveFileDialog { Filter = "JSON|*.json|CSV|*.csv", DefaultExt = "json" };
        if (sfd.ShowDialog() != DialogResult.OK) return;
        if (sfd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var lines = new List<string> { string.Join(",", columns) };
            lines.AddRange(items.Select(i => string.Join(",", columns.Select(c => EscapeCsv(Get(i,c))))));
            File.WriteAllLines(sfd.FileName, lines);
        }
        else
        {
            File.WriteAllText(sfd.FileName, JsonSerializer.Serialize(new Persisted{ Columns=columns, Items=items, DarkMode=darkMode, GridFontSize=gridFontSize }, new JsonSerializerOptions{WriteIndented=true}));
        }
    }

    private void ImportBudget()
    {
        using var ofd = new OpenFileDialog { Filter = "Budget|*.json;*.csv" };
        if (ofd.ShowDialog() != DialogResult.OK) return;
        if (ofd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var lines = File.ReadAllLines(ofd.FileName);
            var cols = lines[0].Split(',').ToList();
            var imported = new List<Dictionary<string,string>>();
            foreach (var l in lines.Skip(1)) { var v = l.Split(','); var d = new Dictionary<string,string>(); for (int i=0;i<cols.Count;i++) d[cols[i]] = i<v.Length?v[i]:""; imported.Add(d); }
            columns.Clear(); columns.AddRange(cols); items.Clear(); items.AddRange(imported);
        }
        else
        {
            var p = JsonSerializer.Deserialize<Persisted>(File.ReadAllText(ofd.FileName));
            if (p is null) return;
            columns.Clear(); columns.AddRange(p.Columns); items.Clear(); items.AddRange(p.Items); darkMode = p.DarkMode; gridFontSize = p.GridFontSize <= 0 ? 10f : p.GridFontSize;
        }
        ApplyTheme(); RefreshTable(); SaveData();
    }

    private void SaveData()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dataFile)!);
        File.WriteAllText(dataFile, JsonSerializer.Serialize(new Persisted{ Columns=columns, Items=items, DarkMode=darkMode, GridFontSize=gridFontSize }, new JsonSerializerOptions{WriteIndented=true}));
    }

    private void LoadData()
    {
        if (!File.Exists(dataFile)) return;
        var p = JsonSerializer.Deserialize<Persisted>(File.ReadAllText(dataFile));
        if (p is null) return;
        columns.Clear(); columns.AddRange(p.Columns); items.Clear(); items.AddRange(p.Items); darkMode = p.DarkMode; gridFontSize = p.GridFontSize <= 0 ? 10f : p.GridFontSize;
    }

    private void ApplyTheme()
    {
        var bg = darkMode ? Color.FromArgb(24, 27, 33) : Color.FromArgb(244, 244, 244);
        var fg = darkMode ? Color.FromArgb(230, 233, 239) : Color.FromArgb(16, 16, 16);
        var panelBg = darkMode ? Color.FromArgb(34, 34, 34) : Color.FromArgb(244, 244, 244);
        var accent = darkMode ? Color.FromArgb(88, 88, 88) : Color.FromArgb(0, 120, 215);
        BackColor = bg; ForeColor = fg; totalLabel.ForeColor = fg;
        if (menuStrip is not null)
        {
            menuStrip.BackColor = panelBg;
            menuStrip.ForeColor = fg;
            foreach (ToolStripMenuItem topItem in menuStrip.Items.OfType<ToolStripMenuItem>())
            {
                foreach (ToolStripItem dropItem in topItem.DropDownItems)
                {
                    dropItem.ForeColor = Color.Black;
                }
            }
        }
        if (buttonBar is not null)
        {
            buttonBar.BackColor = panelBg;
            foreach (var b in buttonBar.Controls.OfType<Button>())
            {
                b.BackColor = darkMode ? Color.FromArgb(48, 54, 64) : Color.FromArgb(248, 248, 248);
                b.ForeColor = fg;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = darkMode ? Color.FromArgb(70, 76, 90) : Color.FromArgb(210, 210, 210);
            }
        }

        grid.BackgroundColor = darkMode ? Color.FromArgb(33, 37, 46) : Color.White;
        grid.DefaultCellStyle.BackColor = darkMode ? Color.FromArgb(33, 37, 46) : Color.White;
        grid.DefaultCellStyle.ForeColor = fg;
        grid.DefaultCellStyle.Font = new Font("Segoe UI", gridFontSize, FontStyle.Regular);
        grid.RowTemplate.Height = (int)Math.Ceiling(gridFontSize * 2.2f);
        grid.ColumnHeadersHeight = (int)Math.Ceiling(gridFontSize * 2.6f);
        grid.DefaultCellStyle.SelectionBackColor = accent;
        grid.DefaultCellStyle.SelectionForeColor = darkMode ? Color.White : Color.White;
        grid.AlternatingRowsDefaultCellStyle.BackColor = darkMode ? Color.FromArgb(40, 45, 56) : Color.FromArgb(236, 236, 236);
        grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = accent;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", gridFontSize, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.BackColor = darkMode ? Color.FromArgb(43, 48, 60) : Color.FromArgb(240, 240, 240);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = fg;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = grid.ColumnHeadersDefaultCellStyle.BackColor;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = grid.ColumnHeadersDefaultCellStyle.ForeColor;

        foreach (var lbl in reminders.Controls.OfType<Label>())
        {
            lbl.BackColor = darkMode ? Color.FromArgb(56, 83, 63) : Color.FromArgb(146, 225, 138);
            lbl.ForeColor = darkMode ? Color.FromArgb(229, 255, 220) : Color.FromArgb(0, 59, 0);
        }
    }

    private static string Get(Dictionary<string,string> row, string key) => row.TryGetValue(key, out var v) ? v : "";
    private static int ParseInt(string s) => int.TryParse(s.Replace(".","").Replace("kr","").Trim(), out var n) ? n : 0;
    private static string FormatDkk(string n) => $"{ParseInt(n).ToString("N0", new CultureInfo("da-DK"))} kr.";
    private static DateOnly? ParseDate(string s) => DateOnly.TryParseExact(s, ["dd-MM-yyyy","yyyy-MM-dd"], out var d) ? d : null;
    private static string EscapeCsv(string s) => s.Contains(',') || s.Contains('"') ? $"\"{s.Replace("\"","\"\"")}\"" : s;

    private class Persisted
    {
        public List<string> Columns { get; set; } = [];
        public List<Dictionary<string,string>> Items { get; set; } = [];
        public bool DarkMode { get; set; } = true;
        public float GridFontSize { get; set; } = 10f;
    }

    private class SettingsMenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderMenuItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item is ToolStripMenuItem && e.Item.Selected)
            {
                e.TextColor = Color.Black;
            }
            base.OnRenderMenuItemText(e);
        }
    }
}
