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
```bash
dotnet publish -c Release -r win-x64 --self-contained false
```

Output ligger under `bin/Release/net8.0-windows/win-x64/publish/`.
