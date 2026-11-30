# MyMcD Shifts – automatické přihlášení a výběr dne (.NET 8)

Aplikace načítá pouze skutečné směny z interního endpointu MyMcD:

`GET /api/eshift/floorplan/{restaurantId}/{date}/employees`

ID restaurace je v této sestavě nastavené na `400`.

## Jak aplikace funguje

1. Po spuštění aplikace se automaticky otevře samostatné okno Chromium na MyMcD Floorplanu. Pokud nejsi přihlášený, MyMcD zobrazí přihlašovací obrazovku.
2. Přihlas se běžným způsobem.
3. Aplikace průběžně ověřuje přístup k employees API pro restauraci `400` a dnešní datum.
4. Jakmile API vrátí platný JSON Floorplanu, viditelné okno MyMcD se zavře a trvalý Chromium profil se znovu otevře na pozadí v headless režimu.
5. V lokální aplikaci se zobrazí pouze výběr data. Po změně data se automaticky načtou skutečné směny zaměstnanců včetně přestávek.

Přihlašovací údaje ani cookies se nekopírují do konfigurace aplikace. Trvalý profil je uložen v:

`%LOCALAPPDATA%\MyMcDShifts\ChromiumProfile`

## Instalace a spuštění ve Windows

V kořenové složce projektu:

```powershell
dotnet restore
dotnet run
```

Při prvním spuštění aplikace si sama stáhne odpovídající verzi Chromium do `%LOCALAPPDATA%\ms-playwright`. Na prvním spuštění je proto nutné připojení k internetu. Další spuštění už prohlížeč znovu nestahují.

Aplikace sama otevře lokální rozhraní v běžném prohlížeči na `http://127.0.0.1:5000` po spuštění webového serveru. Platí to jak pro `dotnet run`, tak při přímém spuštění `MyMcDShifts.exe` z výstupní složky `bin`. Rozhraní nejprve zobrazí čekání na přihlášení; po úspěšném přihlášení se samo přepne na výběr data a směny.

## Nastavení restaurace

ID restaurace je ve spouštěné aplikaci nastavené na `400`; soubor `appsettings.json` není potřeba při publikování a nekopíruje se vedle EXE.

## API

- `GET /auth/status` – stav přihlášení (používá jej lokální UI)
- `GET /api/shifts/{restaurantId}/{date}` – skutečné směny pro den
- `GET /health` – kontrola běhu

Příklad:

`http://127.0.0.1:5000/api/shifts/400/2026-11-30`

## Stavy směn

- `Completed`: zaznamenán začátek i konec
- `InProgress`: zaznamenán začátek, konec zatím chybí
- `NotStarted`: skutečný začátek zatím chybí
- `NotRecorded`: `eshiftReal` je `null`
- `Canceled`: směna je zrušena

## Poznámky

- Při expiraci session aplikace automaticky znovu otevře přihlášení; po přihlášení se znovu vrátí k výběru data.
- Jde o neoficiální integraci interního API MyMcD. Endpoint a formát dat se mohou změnit.
- Aplikaci provozuj pouze lokálně. Chromium profil obsahuje přihlašovací session; nesdílej jej.
- Používej data pouze v rozsahu svého oprávnění a interních pravidel zaměstnavatele.


## Automatické načtení dnešního dne

Po ověření přihlášení aplikace automaticky načte směny pro dnešní datum podle lokálního data počítače. Výběr data zůstává stále nahoře; změnou data se automaticky načtou směny pro vybraný den.

## Hodinový výpočet

Tlačítko **Vypočítat** vytvoří hodinový přehled. Počítá překryv celé směny s každou hodinou včetně přestávek. Přestávky se zobrazují u zaměstnance, ale z hodinového součtu se neodečítají. Směny přes půlnoc pokračují do následujícího dne; konec v 00:00 se proto nezamění za neplatnou směnu.

U každé hodiny se zobrazuje počet zaměstnanců včetně těch, kteří mají právě přestávku, počet zaškrtnutých zaměstnanců přítomných ve směně a jeho polovina. Odečítat lze po 0,5 a tlačítkem **+ 0,5** lze odečet vrátit. Součet odečtů za celý den nikdy nepřekročí polovinu celkového počtu zaškrtnutých aktivních směn. Zaškrtnutí i ruční odečty se drží pouze v paměti aktuálně otevřené stránky. Nikam se neukládají; po novém otevření nebo obnovení aplikace a po novém načtení data se vše resetuje. Přehled má vždy 18 řádků od 06:00–07:00 do 23:00–00:00.

## Filtrování směn s poznámkou A

Zaměstnanci, jejichž `shiftPlan.note` obsahuje samostatnou hodnotu `A` (po oříznutí mezer, bez rozlišení velikosti písmen), jsou vyřazeni už při zpracování API odpovědi. Nezobrazují se v seznamu a nejsou zahrnuti do hodinových součtů ani do počtu zaškrtnutých zaměstnanců.


## Spuštění přímo přes EXE

Při přímém spuštění `MyMcDShifts.exe` se `launchSettings.json` nepoužívá. Proto aplikace nyní sama otevře lokální rozhraní na `http://127.0.0.1:5000`. Pokud se výchozí prohlížeč neotevře automaticky, zadej tuto adresu ručně. Přihlášení MyMcD probíhá v samostatném okně Chromium.

## Spuštění bez konzole (Windows)

Projekt je nastavený jako `WinExe`, takže aplikace nezobrazí konzolové okno. Pro vytvoření jediného samostatně spustitelného souboru pro 64bitové Windows spusť v kořenové složce projektu:

```powershell
dotnet publish -c Release -p:PublishProfile=WinX64SingleFile
```

Výsledný soubor bude v:

`bin\Release\net8.0\win-x64\publish\MyMcDShifts.exe`

Publikace obsahuje .NET 8 runtime i závislosti aplikace a nekopíruje `appsettings.json` ani další konfigurační soubory. Na cílovém počítači není nutné instalovat .NET. Při prvním spuštění si aplikace automaticky stáhne Chromium; to a přihlašovací profil se ukládají do uživatelského `%LOCALAPPDATA%`, nikoli vedle EXE. Proto je první spuštění na novém počítači závislé na internetu.

Výsledný EXE je určený pro Windows x64. Pro ARM64 nebo jiný systém by se musela vytvořit samostatná publikace.
