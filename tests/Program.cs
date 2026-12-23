using System.Reflection;
using System.Text.Json;

internal static class RegressionTests
{
    private const string Valid = """
        {"Columns":["Post","Udbyder","Metode","Beløb"],"Items":[{"Post":"Test","Udbyder":"Fixture","Metode":"Mastercard","Beløb":"42"}],"Settings":{}}
        """;

    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        foreach (var invalid in new[] { "{broken JSON", "null", "{}", "{\"Items\":null}" })
            WithFixture(root => FailedStartup(root, invalid));
        WithFixture(LockedStartup);
        WithFixture(FailedIndexedOpenAndRecovery);
        Console.WriteLine("Budget load/save regression tests passed.");
    }

    private static void WithFixture(Action<string> test)
    {
        var root = Path.Combine(Path.GetTempPath(), "BudgetTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try { test(root); }
        finally { Directory.Delete(root, true); }
    }

    private static void Index(string root, string current, params string[] paths)
    {
        File.WriteAllText(Path.Combine(root, "budget_index.json"),
            JsonSerializer.Serialize(new BudgetIndex { CurrentBudgetPath = current, BudgetFiles = paths.ToList() }));
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static object? Invoke(BudgetForm form, string name, params object?[] args) =>
        typeof(BudgetForm).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!.Invoke(form, args);

    private static T Field<T>(BudgetForm form, string name) =>
        (T)typeof(BudgetForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;

    private static void VerifyNoSave(BudgetForm form, string path, string before)
    {
        Assert(Field<string?>(form, "currentBudgetPath") is null, "Failed file became active.");
        Invoke(form, "RefreshGrid");
        Invoke(form, "SaveLocalData");
        Assert(!Field<System.Windows.Forms.Timer>(form, "saveTimer").Enabled, "Autosave was scheduled.");
        Thread.Sleep(400);
        Application.DoEvents();
        Invoke(form, "SaveLocalDataImmediately");
        Invoke(form, "OnFormClosing", form, new FormClosingEventArgs(CloseReason.ApplicationExitCall, false));
        Assert(File.ReadAllText(path) == before, "Failed file was overwritten.");
    }

    private static void FailedStartup(string root, string invalid)
    {
        string path = Path.Combine(root, "invalid.json");
        File.WriteAllText(path, invalid);
        Index(root, path, path);
        var errors = new List<string>();
        using var form = new BudgetForm(root, errors.Add);
        Assert(errors.Count == 1, "Startup load failure was not reported.");
        VerifyNoSave(form, path, invalid);
    }

    private static void LockedStartup(string root)
    {
        string path = Path.Combine(root, "locked.json");
        File.WriteAllText(path, Valid);
        Index(root, path, path);
        var errors = new List<string>();
        BudgetForm form;
        using (var locked = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            form = new BudgetForm(root, errors.Add);
        using (form)
        {
            Assert(errors.Count == 1, "Locked file failure was not reported.");
            VerifyNoSave(form, path, Valid);
        }
    }

    private static void FailedIndexedOpenAndRecovery(string root)
    {
        string good = Path.Combine(root, "good.json");
        string bad = Path.Combine(root, "bad.json");
        File.WriteAllText(good, Valid);
        const string broken = "{broken JSON";
        File.WriteAllText(bad, broken);
        Index(root, good, good, bad);
        var errors = new List<string>();
        using var form = new BudgetForm(root, errors.Add);
        Assert(Field<string?>(form, "currentBudgetPath") == good, "Readable budget did not open.");
        Invoke(form, "OpenBudget", bad);
        Assert(errors.Count == 1, "Indexed load failure was not reported.");
        Assert(Field<string?>(form, "currentBudgetPath") == good, "Previous valid budget was lost.");
        Invoke(form, "SaveLocalDataImmediately");
        Assert(File.ReadAllText(bad) == broken, "Indexed failed file was overwritten.");

        // Repair the failed file and reopen it; normal saving must resume.
        File.WriteAllText(bad, Valid);
        Invoke(form, "OpenBudget", bad);
        Assert(Field<string?>(form, "currentBudgetPath") == bad, "Repaired file did not open.");
        var rows = Field<List<Dictionary<string, string>>>(form, "items");
        rows[0]["Beløb"] = "75";
        Invoke(form, "SaveLocalDataImmediately");
        Assert(JsonSerializer.Deserialize<Store>(File.ReadAllText(bad))!.Items[0]["Beløb"] == "75",
            "Normal save did not persist an edit.");

        // An external change makes a currently active file unreadable on reopen.
        File.WriteAllText(bad, broken);
        Invoke(form, "OpenBudget", bad);
        Assert(errors.Count == 2, "Active file reload failure was not reported.");
        VerifyNoSave(form, bad, broken);
    }
}
