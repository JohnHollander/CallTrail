# Kodkvalitet i CallTrail: de fem allvarligaste problemen

Granskad version: `main`, commit `3d79844`, 2026-12-16. Ingen kod har ändrats.

## Sammanfattning

Kodbasen är överlag lättläst: metoderna är korta, namnen oftast bra och kommentarerna förklarar *varför*. Problemen
nedan är undantag från det.

| # | Problem | Kategori | Fil och rad |
|---|---|---|---|
| 1 | CLI:t rapporterar framgång fast projekt inte kunde läsas in | Felhantering | `src/CallTrail.Cli/WorkspaceLoader.cs:24-36`, `Program.cs:26-45` |
| 2 | Kommandots `ExecuteAsync` gör för mycket, utanför felhanteringen | Flera ansvar, felhantering | `src/CallTrail.Vsix/Commands/ShowCallTreeCommand.cs:27-53` |
| 3 | `Prefix` döljer gissningar och rekursion | Svårläst, flera ansvar | `src/CallTrail.Core/Analysis/MinimalApiDetector.cs:123-149` |
| 4 | `SymbolClassifier` gör annat än namnet säger | Namngivning, flera ansvar | `src/CallTrail.Core/Analysis/SymbolClassifier.cs:11-100` |
| 5 | `FindAllAsync` gör fyra saker och hoppar tyst över projekt | Flera ansvar, felhantering | `src/CallTrail.Core/Analysis/EndpointLocator.cs:63-110` |

**Rangordning:** problem som ger användaren fel eller saknad information väger tyngst, därefter risken för nya fel när
koden ändras. 1 bekräftades genom körning och felhanteringen i 2 genom inspektion av Toolkits DLL. Resten bygger på
kodläsning och på körningarna i `upg2b_1.md` och `upg2b_2.md`.

---

## 1. CLI:t rapporterar framgång fast projekt inte kunde läsas in

**Kategori:** saknad felhantering för externa anrop (MSBuild)

**Var:** `src/CallTrail.Cli/WorkspaceLoader.cs:24-36` och `src/CallTrail.Cli/Program.cs:8, 26-45`

```csharp
foreach (var diagnostic in workspace.Diagnostics)
{
    log.WriteLine($"{diagnostic.Kind}: {diagnostic.Message}");
}

return (workspace, solution);
```

`Failure` och `Warning` behandlas lika: de skrivs till stderr och körningen fortsätter. **Bekräftat** med ett projekt vars
beroende hade en trasig `.csproj`: CLI:t skrev ut ett ofullständigt träd och avslutade med **kod 0**.

```
A.M()
├── [call] L.B.X
│   └── (target could not be resolved)
└── A.Own()
```

Här syns det i trädet att något saknas. För ett interfaceanrop skulle implementationer i det trasiga projektet däremot
bara saknas. Ett skript som läser utdata och slutkod märker ingenting.

**Andra luckor i samma kedja:**

- `Program.cs:31-45` fångar tre undantagstyper. Fel från MSBuild, till exempel när `--solution` pekar på en textfil,
  blir en stackspårning.
- `MSBuildLocator.RegisterDefaults()` på rad 8 ligger utanför `try`. Om ingen .NET SDK hittas får användaren ett ohanterat
  undantag (inte testat).

Testernas `FixtureWorkspace.cs` gör rätt: där avbryts körningen om ett projekt inte kan läsas in.

**Förslag:** behåll trädet men skriv en tydlig varning och returnera en egen slutkod när något projekt misslyckats. Fånga
övriga inläsningsfel i `WorkspaceLoader` och ge dem ett begripligt meddelande.

## 2. Kommandots `ExecuteAsync` gör för mycket, utanför felhanteringen

**Kategori:** flera ansvar, saknad felhantering för externa anrop (Visual Studio)

**Var:** `src/CallTrail.Vsix/Commands/ShowCallTreeCommand.cs:27-53`

Metoden gör fem saker:

1. öppnar verktygsfönstret
2. hämtar det aktiva dokumentet och validerar det
3. läser markörens position
4. hämtar Roslyns workspace
5. startar körningen

Steg 1–4 anropar Visual Studio, men `try`-blocket börjar först i `RunAsync` på rad 63. Undantag där når därför inte
`ReportErrorAsync`. Toolkits `BaseCommand` fångar dem och anropar sin egen `LogAsync`, så de försvinner inte helt. Men
CallTrails fönster visar inget fel och användaren hänvisas inte till någon logg. CLAUDE.md kräver att fel visas
för användaren.

Två följdproblem:

- Avslutet på rad 40-44 avbryter inte en pågående körning, vars resultat sedan kan ersätta meddelandet.
- Namnet `RunAsync` säger inte att metoden både analyserar, visar resultatet och hanterar fel.

**Förslag:** bryt ut hämtningen och låt felhanteringen omfatta allt efter att fönstret öppnats:

```csharp
var caret = await GetCaretAsync();              // null om ingen C#-fil är öppen
var solution = await GetCurrentSolutionAsync();
await BuildAndShowTreeAsync(viewModel, solution, caret);
```

## 3. `Prefix` döljer gissningar och rekursion

**Kategori:** svårläst kod, flera ansvar

**Var:** `src/CallTrail.Core/Analysis/MinimalApiDetector.cs:123-149`

Metoden beskrivs med en rad: "The route prefix of the object an endpoint is mapped on." I själva verket hanterar den fem
fall och anropar sig själv från tre ställen:

| Rad | Fall | Dold regel |
|---|---|---|
| 129-133 | `MapGroup(...)` | Lägger ihop med förälderns prefix |
| 135-140 | `WithTags(...)` och liknande | Antar att varje anrop på en grupp returnerar *samma* grupp |
| 143-146 | Lokal variabel | Använder startvärdet och ignorerar senare tilldelningar |
| 148 | Okänd grupp | Visas som `<uttryck>` |
| 148 | Allt annat | Tom sträng, alltså "inget prefix" |

Det sista fallet är viktigast men syns knappt. Samma returvärde betyder både "det finns inget prefix" och "vi vet inte". De
två betydelserna ryms i ett villkorsuttryck utan kommentar på raden.

**Att det är svårläst har redan fått följder.** Två fel som tidigare granskningar hittade finns i just denna metod:

- Fel route visas när gruppen skickas till en annan metod (B4 i `upg2b_1.md`).
- `RouteGroupBuilder g = g.MapGroup("/x");` ger oändlig rekursion och stacköverflöd (S1 i `upg2b_2.md`).

**Förslag:** ge varje fall en egen metod med beskrivande namn, till exempel `PrefixOfMapGroup` och
`PrefixOfLocalVariable`. Skilj på "inget" och "okänt" i returtypen, och skicka med redan besökta variabler.

## 4. `SymbolClassifier` gör annat än namnet säger

**Kategori:** otydlig namngivning, flera ansvar

**Var:** `src/CallTrail.Core/Analysis/SymbolClassifier.cs:11-100`

Namnet antyder klassificering, men bara `IsInSource` och `DispatchKind` gör det. Klassen ansvarar även för identitet
(`Key`), normalisering (`Definition`), visning (`ForDisplay`) och positioner (`Declaration`, `ToSourceLocation`). Den
används i fem andra filer, så otydligheten sprids.

| Namn | Problem | Förslag |
|---|---|---|
| `Definition` / `Declaration` (rad 17, 88) | Nästan samma ord, men den ena ger en metodsymbol och den andra en filposition | `AnalyzedMethod` / `DeclarationLocation` |
| `Key` (rad 34) | Dokumenterad som "stable identifier", men säger inte att den **inte är unik mellan projekt** | `MethodIdentity`, med projektet inkluderat |
| `ForDisplay` (rad 26) | Ger en symbol, inte en text | `DisplayedSymbol` |

Uttryck som `SymbolClassifier.Key(SymbolClassifier.Definition(t))` upprepas i flera filer. Den som glömmer `Definition` får
en annan nyckel utan att något varnar. `Key` ligger också bakom de felaktiga kanterna i B1 (`upg2b_1.md`).

**Samma sorts otydlighet i modellen:** `CallSite` är både en typ som beskriver ett helt anrop
(`Analysis/CallSite.cs:17`) och en egenskap som bara är en filposition (`Model/CallEdge.cs:23`,
`Rendering/CallTreeOutline.cs:45`). `CallNode.Children` (`Model/CallNode.cs:20`) innehåller inte noder utan `CallEdge`.

**Förslag:** dela upp klassen i identitet, klassificering och positioner. Låt en enda metod både normalisera symbolen och
skapa nyckeln. `CallNode` och `CallEdge` är publika, så byt namn på deras egenskaper före publiceringen om det ska göras.

## 5. `FindAllAsync` gör fyra saker och hoppar tyst över projekt

**Kategori:** flera ansvar, saknad felhantering, svårläst kod

**Var:** `src/CallTrail.Core/Analysis/EndpointLocator.cs:63-110`

Metoden på cirka 45 rader:

1. söker efter controllers
2. söker efter minimal API:er
3. tar bort dubbletter från projekt med flera målramverk
4. sorterar i fem nivåer

**Svårläst:** steg 3 och 4 är en enda LINQ-kedja på 14 rader. Den packar upp varje `StartPoint` till en tuple, packar om den med
exakt en endpoint, grupperar, sorterar och packar upp igen.

**Dold regel:** resultatet har alltid exakt en endpoint, och `FindAsync` (rad 45) och `Describe` (rad 119) förlitar sig på det
med `Endpoints[0]`. Regeln står i XML-kommentaren men syns inte i typen `StartPoint`, som tillåter noll eller flera.

**Saknad felhantering:** om Roslyn inte kan skapa en kompilering hoppas projektet över utan spår (rad 76-79):

```csharp
if (compilation is null)
{
    continue;
}
```

Samma mönster finns i `MethodLocator.cs:47-50`. Användaren får då "No endpoint … was found" i stället för att veta att ett
projekt inte kunde läsas. Projekten är redan filtrerade till C#, så fallet bör vara ovanligt. Men `InvocationCollector.cs:114-119`
kastar ett tydligt undantag i motsvarande läge, så hanteringen är inkonsekvent.

**Förslag:** dela upp i `ControllerEndpoints`, `MinimalApiEndpoints` och `DistinctAndSorted`. Returnera en egen typ med exakt
en endpoint, och rapportera projekt som inte kunde analyseras.

---

## Nästan på listan

- **`ControllerEndpointDetector.ActionRoutes`** (`ControllerEndpointDetector.cs:79-106`): kodar ASP.NET:s regler för hur
  `[Route]` och `[HttpGet]` kombineras. Svår att följa utan att kunna reglerna, men den har en förklarande kommentar.
- **`CliArguments.Parse`** (`CliArguments.cs:39-99`): tolkar och validerar i en metod på 60 rader, men är rak och lätt att läsa.
- **`CallTreeBuilder.BuildNodeAsync`** (`CallTreeBuilder.cs:110-155`): avgör nodens typ och expanderar den. Villkoren står i en
  tydlig ordning, så metoden fungerar som den är.
- **`SymbolAtCaretService`** (`SymbolAtCaretService.cs:14`): returnerar en `StartPoint`, inte en symbol.
- **`MethodLookupException`** (`MethodLookupException.cs:9`): kastas även när en *endpoint* inte hittas.

## Rekommenderad ordning

1. **Problem 3**, tillsammans med rättningen av stacköverflödet (S1). Metoden måste ändå skrivas om.
2. **Problem 4**, tillsammans med rättningen av felaktiga kanter (B1), av samma skäl.
3. **Problem 2 och 1:** små, avgränsade ändringar i värdarna.
4. **Problem 5:** ren omstrukturering som skyddas av befintliga tester.

Ordningen skiljer sig från rangordningen eftersom 3 och 4 kan göras samtidigt som kända fel rättas.
