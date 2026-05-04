# Budget (C# / WinForms)

Appen er omskrevet til **C# WinForms** og kan bygges til en selvstændig `.exe`.

## Krav
- Windows
- .NET 8 SDK

## Kør lokalt
```bash
dotnet run
```

## Byg EXE (anbefalet)
Kør i projektmappen:
```bat
build_exe.bat
```

Output:
- `bin\Release\net8.0-windows\win-x64\publish\Budget.exe`

## Manuel publish (alternativ)
```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Funktioner
- Tilføj / rediger / slet budgetposter
- Dynamiske kolonner + valgfri `Udløber`
- Import/eksport i JSON/CSV
- Dark mode
- Autosave i `%APPDATA%/Budget/budget_data.json`
