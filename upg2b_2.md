# Säkerhetsgranskning av CallTrail

Granskad version: `main`, commit `3d79844`, 2026-12-16. Ingen kod har ändrats.

## Sammanfattning

**Inga hemligheter och inga SQL- eller kommandoinjektioner hittades.** Det allvarligaste fyndet är saknad validering av
den kod som analyseras: en felskriven rad C# kan krascha processen, och i tillägget är processen Visual Studio.

| # | Fynd | Fil och rad | Kategori | Allvar |
|---|---|---|---|---|
| S1 | Oändlig rekursion ger stacköverflöd | `src/CallTrail.Core/Analysis/MinimalApiDetector.cs:143-146` | Inputvalidering | **Hög** |
| S2 | CLI:t kör kod ur lösningen det analyserar | `src/CallTrail.Cli/WorkspaceLoader.cs:24-29` | Osäkert standardvärde | Medel |
| S3 | Inget tak för `--max-depth` | `src/CallTrail.Cli/CliArguments.cs:83-84` | Inputvalidering | Låg |
| S4 | Felaktiga argument ger ohanterade undantag | `src/CallTrail.Cli/CliArguments.cs:69-74` | Inputvalidering | Låg |
| S5 | Styrtecken ur källkoden skrivs ut ofiltrerade | `src/CallTrail.Core/Rendering/TextRenderer.cs:39, 93` | Injektion (utdata) | Låg |
| S6 | Mermaid-escapningen är ofullständig | `src/CallTrail.Core/Rendering/MermaidRenderer.cs:153-156` | Injektion (utdata) | Låg |
| S7 | Sökvägar och kodnamn i loggar och felmeddelanden | `src/CallTrail.Vsix/ViewModels/CallTreeViewModel.cs:80-82` | Känsliga data i loggar | Låg |
| S8 | Debugsymboler paketeras i tillägget | `src/CallTrail.Vsix/CallTrail.Vsix.csproj:27` | Osäkert standardvärde | Låg |
| S9 | Transitivt paket med kända sårbarheter | `Directory.Packages.props:25-26` | Beroenden | Låg |

**Hotbild:** verktyget är lokalt, utan server, databas eller nätverkstrafik. Det som är opålitligt är *källkoden som
analyseras*, till exempel ett okänt repo. Allvaret är bedömt utifrån det.

**Metod:** all kod i `src/` lästes. Filer och hela git-historiken söktes igenom med mönster för hemligheter. S1–S6
bekräftades genom körning i tillfälliga projekt utanför repot. Tillägget kördes inte i Visual Studio.

---

## Fynd

### S1. En felskriven rad kan krascha Visual Studio (hög)

**Var:** `src/CallTrail.Core/Analysis/MinimalApiDetector.cs:143-146`, via `InitialValue` på rad 154-160.

`Prefix` följer en lokal variabel till dess startvärde, utan att kontrollera om variabeln redan har besökts. Om variabeln
refererar till sig själv tar rekursionen aldrig slut:

```csharp
RouteGroupBuilder g = g.MapGroup("/x");
g.MapGet("/a", () => 1);
```

**Bekräftat:** Core avslutas med `Stack overflow`. Koden kompilerar inte (`CS0165`), men tillägget analyserar även osparad
och ofärdig kod, så det räcker med ett skrivfel. Varianten med `var` kraschar inte.

**Följd:** ett stacköverflöd kan inte fångas med `try/catch`, så felhanteringen i `ShowCallTreeCommand.cs:82` hjälper inte.
Tillägget använder samma kod när markören står på `MapGet`-anropet. Då bör hela Visual Studio avslutas, och osparat
arbete kan gå förlorat. CLI:t påverkas av `--endpoint`, som går igenom hela lösningen.

**Åtgärd:** håll reda på besökta variabler och visa prefixet som okänt vid en cykel. Lägg till ett test.

### S2. CLI:t kör kod ur lösningen det analyserar (medel)

**Var:** `src/CallTrail.Cli/WorkspaceLoader.cs:24-29`

`MSBuildWorkspace` kör projektets MSBuild-filer. **Bekräftat:** ett projekt med ett `<Exec>`-kommando fick kommandot
kört när CLI:t bara skulle visa ett anropsträd.

Det är så MSBuild fungerar och inget misstag i koden, men det är inte uppenbart för den som bara vill *läsa* okänd kod.
Hjälptexten (`CliArguments.cs:29`) nämner det inte. CLI:t publiceras inte, vilket begränsar risken. Tillägget använder
lösningen som Visual Studio redan har laddat och gör ingen egen laddning.

**Åtgärd:** varna i hjälptexten, och kör bara CLI:t på kod du litar på.

### S3. Inget tak för `--max-depth` (låg)

**Var:** `src/CallTrail.Cli/CliArguments.cs:83-84`. Core kontrollerar bara negativa värden
(`src/CallTrail.Core/Analysis/CallTreeBuilder.cs:78-81`).

**Bekräftat i Core:** med obegränsat djup gick en anropskedja på 1 000 metoder bra, medan 5 000 gav stacköverflöd. Stort
djup kan också ge exponentiellt många noder. Tillägget använder alltid 10 (`ShowCallTreeCommand.cs:98`) och nås inte av
djupproblemet, men **antalet noder** saknar gräns även där. Se B6 i `upg2b_1.md`.

**Åtgärd:** sätt ett rimligt tak, till exempel 100, och en gräns för antalet noder.

### S4. Felaktiga argument ger ohanterade undantag (låg)

**Var:** `src/CallTrail.Cli/CliArguments.cs:69-74` och `src/CallTrail.Cli/Program.cs:31-45`

| Indata | Resultat |
|---|---|
| `--solution ""` | Ohanterat `ArgumentException` |
| `--method ""` | Ohanterat `ArgumentException` |
| `--solution x.txt` | Ohanterat `Exception` |
| `--format 7` | Accepteras och ger textformat (`CliArguments.cs:78`) |

De tre första skriver ut en stackspårning med lokala sökvägar i stället för ett begripligt fel. `--format 7` godtas
eftersom `Enum.TryParse` även accepterar siffror.

**Åtgärd:** avvisa tomma värden och okända filändelser i `Parse`, och kontrollera formatet med `Enum.IsDefined` eller namn.

### S5. Styrtecken ur källkoden skrivs ut ofiltrerade (låg)

**Var:** `src/CallTrail.Core/Rendering/TextRenderer.cs:39` (endpoints) och `:93` (rader). Utskriften sker i
`src/CallTrail.Cli/Program.cs:28`. Routen hämtas i `MinimalApiDetector.cs:118-119`.

**Bekräftat:** en route-sträng med radbrytning och ESC-tecken följer med oförändrad till textutdatan. Ett okänt repo kan
alltså lägga in falska rader i trädet eller skicka styrkoder till terminalen.

**Åtgärd:** ersätt styrtecken med synliga tecken, förslagsvis i `RenderText` så att alla renderare omfattas.

### S6. Mermaid-escapningen är ofullständig (låg)

**Var:** `src/CallTrail.Core/Rendering/MermaidRenderer.cs:153-156`

`"`, `<` och `>` ersätts, men inte `&`, `#` eller radbrytningar. **Bekräftat:** `&#60;` och en radbrytning i en route
följer med till diagrammet. Citattecknen escapas, så testet lyckades inte bryta sig ut ur etiketten. Risken är därför
främst trasiga eller missvisande diagram. Den beror också på hur strikt Mermaid är inställt där diagrammet visas,
vilket inte har testats.

**Åtgärd:** escapa `#` först, sedan `&`, och ersätt radbrytningar. Bör göras före "Copy as Mermaid" (milstolpe 6).

### S7. Sökvägar och kodnamn i loggar och felmeddelanden (låg)

| Fil och rad | Vad som skrivs |
|---|---|
| `src/CallTrail.Vsix/ViewModels/CallTreeViewModel.cs:80-82` | Hela undantaget till utdatapanelen, meddelandet i fönstret |
| `src/CallTrail.Vsix/ViewModels/CallTreeViewModel.cs:99` | Full filsökväg |
| `src/CallTrail.Core/Analysis/InvocationCollector.cs:59-61, 116-118` | Metodnamn och filsökväg i undantaget |
| `src/CallTrail.Cli/WorkspaceLoader.cs:33` | MSBuild-diagnostik till stderr |

Allt stannar på den egna datorn, och inga lösenord eller hela källfiler loggas. Utdatan kan ändå innehålla användarnamn
(`C:\Users\...`) och namn ur kundkod, vilket spelar roll om någon klistrar in den i ett publikt ärende.

**Åtgärd:** ingen kodändring behövs. Påminn om detta i instruktionerna för felrapportering.

### S8. Debugsymboler paketeras i tillägget (låg)

**Var:** `src/CallTrail.Vsix/CallTrail.Vsix.csproj:27`. `IncludeDebugSymbolsInVSIXContainer` är `true` för alla
byggkonfigurationer, alltså även Release.

Den byggda `.vsix`-filen innehåller `.pdb`-filer med byggdatorns sökvägar (`C:\AI-kurs\CallTrail\...`). Här avslöjar de
inget känsligt, men på en annan dator kan de innehålla ett användarnamn. Även själva DLL-filerna innehåller sökvägen till
sin `.pdb`.

**Åtgärd:** stäng av det för Release eller sätt `PathMap`, innan tillägget publiceras. Att behålla symbolerna är ett
rimligt val om koden ändå är öppen.

### S9. Transitivt paket med kända sårbarheter (låg)

**Var:** följer med `CallTrail.Vsix` beroenden, troligen via Visual Studio SDK (`Directory.Packages.props:25-26`,
`CallTrail.Vsix.csproj:94-95`).

`dotnet list package --vulnerable` rapporterar `MessagePack 2.2.85` med 13 sårbarheter, varav 2 med hög allvarlighetsgrad.
Övriga projekt har inga kända sårbara paket.

Paketet **skickas inte med**: `ExcludeAssets="runtime"` används, och den byggda `.vsix`-filen innehåller det inte. CallTrails
kod använder det inte heller direkt. Det är därför främst en varning i verktyg.

**Åtgärd:** dokumentera varför den accepteras. Versionerna är medvetet låsta till Visual Studio 17.0, så uppgradera inte
utan att ta ett beslut om det.

---

## Kontrollerat utan fynd

- **Hemligheter:** inga träffar på lösenord, nycklar, tokens eller anslutningssträngar i filerna eller i git-historiken.
  Alla träffar på "token" gällde `CancellationToken` eller syntaxtokens. GUID:erna i `VSCommandTable.vsct:31` och
  `CallTreeToolWindow.cs:34` är identifierare, inte hemligheter.
- **`launchSettings.json`** (`tests/Fixtures/WebApiSample/Properties/`): bara localhost-adresser och `Development`, i en fixtur.
- **Skärmbilderna i repots rot** (inte incheckade): visar bara kommandon och lokala sökvägar.
- **SQL-injektion:** ingen databaskod finns.
- **Kommandoinjektion:** `src/` startar inga processer. Det enda `Exec`-anropet, `CallTrail.Core.Tests.csproj:36`,
  har ett fast kommando utan användarindata.
- **Path traversal:** ingen sårbarhet. CLI:t öppnar filen som användaren själv anger, med användarens egna rättigheter
  (`WorkspaceLoader.cs:18-22`). Tillägget öppnar bara sökvägar från lösningen (`NavigationService.cs:23`). Dessa hämtas med
  `GetLineSpan` (`SymbolClassifier.cs:97`), som inte påverkas av `#line`-direktiv i koden.
- **Nätverk:** inga nätverksanrop i `src/`, vilket stämmer med regeln i CLAUDE.md.
- **Deserialisering, reflektion och kryptografi:** ingen riskabel användning.
- **Validering som finns:** null-kontroller i Cores publika API, negativt djup avvisas, och markörpositioner begränsas
  (`NavigationService.cs:28-30`, `EnclosingMethodFinder.cs:41`).
- **Säkra standardvärden:** `nuget.config` tillåter bara nuget.org över HTTPS, paketversionerna är centralt låsta och
  standarddjupet är 10.
- **`.gitignore`** täcker `.env`, `*.pfx` och `*.publishsettings`. Den täcker inte `*.snk` och `*.pem`, vilket är bra att
  lägga till om tillägget ska signeras.

Mönstersökning kan missa hemligheter med ovanligt format.

---

## Rekommenderad ordning

1. **S1** före publicering: en liten ändring som förhindrar att Visual Studio kraschar.
2. **S8** och **S7** i samband med publiceringen.
3. **S3, S4 och S5:** små ändringar i CLI:t och renderarna.
4. **S6** innan "Copy as Mermaid" byggs.
5. **S2 och S9:** dokumentera.
