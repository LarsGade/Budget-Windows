# Budget (klassisk Windows app i C#)

En simpel budget-app i klassisk desktop-stil bygget i **C# (WinForms)**.

## Funktioner

- Kolonner: **Post**, **Udbyder**, **Metode**, **Beløb**
- Metode-valg: **Mastercard**, **Betalingsservice**, **PayPal**, **Bankoverførsel**
- Metode-valg inkluderer også **Andet**, hvor du selv kan skrive en metode
- Tilføj, rediger og slet poster
- Klik på kolonneoverskrifter for at sortere stigende/faldende efter den kolonne
- Beløb vises i danske kroner uden decimaler (fx `1.250 kr`)
- Stor **I alt**-visning nederst
- Tilføj egne ekstra kolonner via **Indstillinger**
- Appen kører altid i **dark mode**, inklusive mørk Windows-titellinje på understøttede Windows-versioner
- Tilføj kolonnen **Udløber** via **Indstillinger**
- Grønne reminder-bokse vises for poster der udløber indenfor 5 dage
- Import/eksport af budget i JSON eller CSV
- Lokal autosave i `%APPDATA%/Budget/budget_data.json`
- `ikon.ico` i rodmappen bruges som appens ikon og favicon/titellinjeikon ved build

## Kør app lokalt (C#)

```bash
dotnet run
```

## Build (Windows)

```bash
dotnet build -c Release
```


## Build .exe (Windows)

Kør fra projektmappen:

```bat
build_exe.bat
```

Dette laver en standalone `dist\Budget.exe`.
