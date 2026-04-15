# Budget (klassisk Windows app)

En simpel budget-app i klassisk desktop-stil med:

- Kolonner: **Post**, **Udbyder**, **Metode**, **Beløb**
- Metode-valg: **Mastercard**, **Betalingsservice**, **PayPal**, **Bankoverførsel**
- Metode-valg inkluderer også **Andet**, hvor du selv kan skrive en metode
- Tilføj, rediger og slet poster
- Automatisk **alfabetisk sortering** på `Post`
- Klik på kolonneoverskrifter for at sortere stigende/faldende efter den kolonne
- Beløb vises i danske kroner uden decimaler (fx `1.250 kr`)
- Stor **I alt**-visning nederst
- Tilføj egne ekstra kolonner via **Indstillinger**
- Hver anden linje i tabellen er lysegrå for bedre overblik
- Dark mode kan slås til/fra i **Indstillinger**
- Tekststørrelse i budgetskema kan justeres i **Indstillinger**
- Scrollbar vises kun når der er flere poster end visningspladsen
- Markering af linje fjernes når du klikker udenfor tabellen
- Under **Indstillinger** kan du tilføje kolonnen **Udløber** med datovælger
- Grønne reminder-bokse vises ved siden af **Slet post** for alle poster der udløber indenfor 5 dage (sorteret efter nærmeste udløb)
- Import/eksport af budget i JSON eller CSV
- Lokal autosave i `budget_data.json`

## Kør app lokalt (Python)

```bash
python app.py
```

## Byg .exe (Windows)

> Tip: Læg din ikonfil som `app.ico` i projektmappen (samme mappe som `app.py`).

1. Åbn **Command Prompt** i projektmappen.
2. Kør:

```bat
build_exe.bat
```

Efter build ligger filen her:

- `dist\Budget.exe`

## Import/eksport

- Gå til menuen **Indstillinger**
  - **Importer budget...**
  - **Eksporter budget...**

JSON-format gemmer både kolonner og poster.
CSV-format gemmer tabellen som den ser ud.
