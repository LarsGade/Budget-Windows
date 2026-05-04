using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Windows.Forms;

namespace Budget;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new BudgetForm());
    }
}

public sealed class BudgetForm : Form
{
    private static readonly string[] DefaultColumns = ["Post", "Udbyder", "Metode", "Beløb"];
    private static readonly string[] MethodOptions = ["Mastercard", "Betalingsservice", "PayPal", "Bankoverførsel"];

    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AllowUserToAddRows = false, RowHeadersVisible = false };
    private readonly Label _totalLabel = new() { Dock = DockStyle.Right, AutoSize = true, Font = new Font("Segoe UI", 12, FontStyle.Bold) };
    private readonly CheckBox _darkMode = new() { Text = "Dark mode", AutoSize = true };
    private readonly List<Dictionary<string, string>> _items = [];
    private readonly List<string> _columns = [..DefaultColumns];

    private string DataFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Budget", "budget_data.json");

    public BudgetForm()
    {
        Text = "Budget";
        Width = 1000;
        Height = 640;

        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 45, Padding = new Padding(10, 10, 10, 0) };
        var add = new Button { Text = "Tilføj post" };
        var edit = new Button { Text = "Rediger post" };
        var del = new Button { Text = "Slet post" };
        var addCol = new Button { Text = "Tilføj kolonne" };
        var addExpiry = new Button { Text = "Tilføj Udløber" };
        var import = new Button { Text = "Importer" };
        var export = new Button { Text = "Eksporter" };

        add.Click += (_, _) => AddItem();
        edit.Click += (_, _) => EditItem();
        del.Click += (_, _) => DeleteItem();
        addCol.Click += (_, _) => AddColumn();
        addExpiry.Click += (_, _) => AddExpiryColumn();
        import.Click += (_, _) => ImportBudget();
        export.Click += (_, _) => ExportBudget();
        _darkMode.CheckedChanged += (_, _) => ApplyTheme();

        top.Controls.AddRange([add, edit, del, addCol, addExpiry, import, export, _darkMode]);

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(10, 8, 10, 8) };
        bottom.Controls.Add(_totalLabel);

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(bottom);

        _grid.CellDoubleClick += (_, _) => EditItem();

        RebuildColumns();
        LoadData();
        ApplyTheme();
        RefreshGrid();

        FormClosing += (_, _) => SaveData();
    }

    private void RebuildColumns()
    {
        _grid.Columns.Clear();
        foreach (var c in _columns)
        {
            var col = new DataGridViewTextBoxColumn { Name = c, HeaderText = c, SortMode = DataGridViewColumnSortMode.Automatic };
            if (c == "Beløb") col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _grid.Columns.Add(col);
        }
    }

    private void RefreshGrid()
    {
        _items.Sort((a, b) => string.Compare(a.GetValueOrDefault("Post", ""), b.GetValueOrDefault("Post", ""), StringComparison.OrdinalIgnoreCase));
        _grid.Rows.Clear();
        long sum = 0;
        foreach (var item in _items)
        {
            var values = _columns.Select(col => item.GetValueOrDefault(col, "")).ToArray();
            if (Array.IndexOf(_columns.ToArray(), "Beløb") >= 0)
            {
                var i = _columns.IndexOf("Beløb");
                if (long.TryParse(values[i].Replace(".", ""), out var amount))
                {
                    sum += amount;
                    values[i] = FormatDkk(amount);
                }
            }
            _grid.Rows.Add(values);
        }
        _totalLabel.Text = FormatDkk(sum);
    }

    private static string FormatDkk(long amount) => $"{amount.ToString("N0", new CultureInfo("da-DK"))} kr.";

    private void AddItem()
    {
        var dlg = new ItemDialog(_columns, null);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Result is null) return;
        _items.Add(dlg.Result);
        RefreshGrid();
    }

    private int SelectedRow() => _grid.SelectedRows.Count > 0 ? _grid.SelectedRows[0].Index : -1;

    private void EditItem()
    {
        var idx = SelectedRow();
        if (idx < 0 || idx >= _items.Count) return;
        var dlg = new ItemDialog(_columns, _items[idx]);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Result is null) return;
        _items[idx] = dlg.Result;
        RefreshGrid();
    }

    private void DeleteItem()
    {
        var idx = SelectedRow();
        if (idx < 0 || idx >= _items.Count) return;
        _items.RemoveAt(idx);
        RefreshGrid();
    }

    private void AddColumn()
    {
        var name = Microsoft.VisualBasic.Interaction.InputBox("Navn på ny kolonne", "Ny kolonne", "").Trim();
        if (string.IsNullOrWhiteSpace(name) || _columns.Contains(name)) return;
        _columns.Add(name);
        foreach (var item in _items) item.TryAdd(name, "");
        RebuildColumns();
        RefreshGrid();
    }

    private void AddExpiryColumn()
    {
        if (_columns.Contains("Udløber")) return;
        _columns.Add("Udløber");
        foreach (var item in _items) item.TryAdd("Udløber", "");
        RebuildColumns();
        RefreshGrid();
    }

    private void ExportBudget()
    {
        using var sfd = new SaveFileDialog { Filter = "JSON (*.json)|*.json|CSV (*.csv)|*.csv", FileName = "budget.json" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        if (sfd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", _columns));
            foreach (var row in _items)
                sb.AppendLine(string.Join(",", _columns.Select(c => CsvEscape(row.GetValueOrDefault(c, "")))));
            File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
        }
        else
        {
            var payload = new PersistedState(_columns, _items, _darkMode.Checked);
            var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };
            File.WriteAllText(sfd.FileName, JsonSerializer.Serialize(payload, options), Encoding.UTF8);
        }
    }

    private void ImportBudget()
    {
        using var ofd = new OpenFileDialog { Filter = "Budget files (*.json;*.csv)|*.json;*.csv" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        if (ofd.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var lines = File.ReadAllLines(ofd.FileName, Encoding.UTF8);
            if (lines.Length == 0) return;
            var cols = lines[0].Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            if (!DefaultColumns.All(cols.Contains)) return;
            _columns.Clear(); _columns.AddRange(cols);
            _items.Clear();
            foreach (var line in lines.Skip(1))
            {
                var parts = line.Split(',');
                var row = new Dictionary<string, string>();
                for (var i = 0; i < _columns.Count; i++) row[_columns[i]] = i < parts.Length ? parts[i].Trim('"') : "";
                _items.Add(row);
            }
        }
        else
        {
            var state = JsonSerializer.Deserialize<PersistedState>(File.ReadAllText(ofd.FileName, Encoding.UTF8));
            if (state is null || state.Columns is null || !DefaultColumns.All(state.Columns.Contains)) return;
            _columns.Clear(); _columns.AddRange(state.Columns);
            _items.Clear(); _items.AddRange(state.Items ?? []);
            _darkMode.Checked = state.DarkMode;
        }

        RebuildColumns();
        RefreshGrid();
    }

    private static string CsvEscape(string v) => v.Contains(',') ? $"\"{v.Replace("\"", "\"\"")}\"" : v;

    private void SaveData()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DataFile)!);
        var state = new PersistedState(_columns, _items, _darkMode.Checked);
        var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };
        File.WriteAllText(DataFile, JsonSerializer.Serialize(state, options), Encoding.UTF8);
    }

    private void LoadData()
    {
        if (!File.Exists(DataFile)) return;
        var state = JsonSerializer.Deserialize<PersistedState>(File.ReadAllText(DataFile, Encoding.UTF8));
        if (state is null || state.Columns is null || !DefaultColumns.All(state.Columns.Contains)) return;
        _columns.Clear(); _columns.AddRange(state.Columns);
        _items.Clear(); _items.AddRange(state.Items ?? []);
        _darkMode.Checked = state.DarkMode;
        RebuildColumns();
    }

    private void ApplyTheme()
    {
        var dark = _darkMode.Checked;
        var bg = dark ? Color.FromArgb(31, 31, 31) : Color.FromArgb(244, 244, 244);
        var fg = dark ? Color.Gainsboro : Color.FromArgb(16, 16, 16);
        BackColor = bg;
        ForeColor = fg;
        _grid.BackgroundColor = dark ? Color.FromArgb(39, 39, 39) : Color.White;
        _grid.DefaultCellStyle.BackColor = _grid.BackgroundColor;
        _grid.DefaultCellStyle.ForeColor = fg;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = dark ? Color.FromArgb(59, 59, 59) : Color.FromArgb(220, 220, 220);
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = fg;
        _grid.EnableHeadersVisualStyles = false;
    }
}

public sealed class ItemDialog : Form
{
    private readonly Dictionary<string, TextBox> _boxes = [];
    public Dictionary<string, string>? Result { get; private set; }

    public ItemDialog(List<string> columns, Dictionary<string, string>? initial)
    {
        Text = "Tilføj/rediger post";
        Width = 420;
        Height = 120 + (columns.Count * 35);

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = columns.Count + 1, ColumnCount = 2, AutoScroll = true };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        for (var i = 0; i < columns.Count; i++)
        {
            var col = columns[i];
            panel.Controls.Add(new Label { Text = col, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, i);
            var box = new TextBox { Dock = DockStyle.Fill, Text = initial?.GetValueOrDefault(col, "") ?? "" };
            panel.Controls.Add(box, 1, i);
            _boxes[col] = box;
        }

        var save = new Button { Text = "Gem", DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Annuller", DialogResult = DialogResult.Cancel };
        save.Click += (_, _) => OnSave();

        var bp = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        bp.Controls.Add(cancel); bp.Controls.Add(save);
        panel.Controls.Add(bp, 0, columns.Count);
        panel.SetColumnSpan(bp, 2);

        Controls.Add(panel);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void OnSave()
    {
        var result = _boxes.ToDictionary(kv => kv.Key, kv => kv.Value.Text.Trim());
        if (!result.TryGetValue("Post", out var post) || string.IsNullOrWhiteSpace(post)) { DialogResult = DialogResult.None; return; }
        if (!result.TryGetValue("Udbyder", out var provider) || string.IsNullOrWhiteSpace(provider)) { DialogResult = DialogResult.None; return; }
        if (!result.TryGetValue("Beløb", out var amount) || !long.TryParse(amount.Replace(".", "").Trim(), out var parsed)) { DialogResult = DialogResult.None; return; }
        result["Beløb"] = parsed.ToString();
        if (result.TryGetValue("Metode", out var method) && string.IsNullOrWhiteSpace(method)) result["Metode"] = "Mastercard";
        Result = result;
    }
}

public sealed record PersistedState(List<string> Columns, List<Dictionary<string, string>> Items, bool DarkMode);
