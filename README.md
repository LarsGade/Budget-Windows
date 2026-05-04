# Budget (C# / WinForms)

Appen er nu omskrevet fra Python til **C# WinForms**.

## Krav
- .NET 8 SDK
- Windows (WinForms)

## Kør appen
```bash
dotnet run
```

## Byg release
```bash
dotnet publish -c Release -r win-x64 --self-contained false
```

## Funktioner
- Kolonner: Post, Udbyder, Metode, Beløb
- Tilføj / rediger / slet poster
- Tilføj brugerdefinerede kolonner
- Mulighed for kolonnen `Udløber`
- Import/Eksport i JSON/CSV
- Dark mode toggle
- Total i DKK nederst
- Lokal autosave i `%APPDATA%/Budget/budget_data.json`
