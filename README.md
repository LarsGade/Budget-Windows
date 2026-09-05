# Budget (klassisk Windows app i C#)

En simpel budget-app i klassisk desktop-stil bygget i **C# (WinForms)**.

## Funktioner

- Kolonner: **Post**, **Udbyder**, **Metode**, **Beløb**
- Metode-valg: **Mastercard**, **Betalingsservice**, **PayPal**, **Bankoverførsel**
- Metode-valg inkluderer også **Andet**, hvor du selv kan skrive en metode
- Tilføj, rediger og slet poster
- Skriv formaterede noter med klikbare links; indsatte webadresser vises med en læsbar tekst og har genveje til at åbne, kopiere eller fjerne linket
- Indsæt billeder direkte i noter og tilpas dem med Rich Text-editorens håndtag; notefeltet og dialogen følger indholdets højde
- Klik på kolonneoverskrifter for at sortere stigende/faldende efter den kolonne
- Beløb vises i danske kroner uden decimaler (fx `1.250 kr`)
- Stor **I alt**-visning nederst
- Tilføj egne ekstra kolonner via **Indstillinger**
- Appen kører altid i **dark mode**, inklusive mørk Windows-titellinje på understøttede Windows-versioner
- Tilføj kolonnen **Udløber** via **Indstillinger**
- Grønne reminder-bokse vises for poster der udløber indenfor 5 dage
- Opret og åbn budgetfiler, som automatisk gemmes på den valgte placering
- Luk et budget i appen uden at slette budgetfilen
- Import/eksport af budgetdata i JSON eller CSV
- Kun én instans af appen kan køre ad gangen
- `ikon.ico` i rodmappen bruges som appens ikon og favicon/titellinjeikon ved build
- `menu.png` i rodmappen bruges som ikon for burgermenuen

## Kør app lokalt (C#)

```bash
dotnet run
```

## Build (Windows)

```bash
dotnet build -c Release
```


## Build .exe

Kør fra projektmappen på Windows:

```bat
build_exe.bat
```

Eller fra bash/Linux/macOS med .NET SDK installeret:

```bash
./build_exe.sh
```

Begge scripts kræver, at `ikon.ico` ligger i rodmappen ved siden af `Budget.csproj`. De laver en standalone Windows-EXE som `dist\Budget.exe`, bruger `ikon.ico` som app-ikon og fejler tydeligt, hvis filen ikke bliver oprettet.
