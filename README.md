# Budget (C# Windows Forms app)

Appen er omskrevet fra Python til **C#** og kører som klassisk Windows desktop-app.

## Funktioner
- Samme hovedfunktioner som før: poster, kolonner, sortering, total, reminders, import/eksport, dark mode, autosave.
- Data gemmes i `%APPDATA%\Budget\budget_data.json`.

## Kør lokalt
```bash
dotnet run
```

## Byg exe
Du kan bygge via batch-fil (som i den gamle version):

```bat
build_exe.bat
```

Den kører internt:

```bash
dotnet publish Budget.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Output ligger under `bin/Release/net8.0-windows/win-x64/publish/` (inkl. `Budget.exe`).
