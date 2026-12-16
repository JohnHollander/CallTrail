# Granskning av CallTrail mot arkitekturprinciperna i CLAUDE.md

Granskad version: `main`, commit `3d79844`, 2026-12-16. Ingen kod har ändrats.

## Sammanfattning

**Strukturen följer principerna väl.** Core är ren, beroendena går åt rätt håll, modellen är oföränderlig och
renderarna analyserar aldrig kod.

**Bristerna finns i trädets korrekthet.** Det allvarligaste är att trädet i vissa lösningar visar kanter som inte
finns, vilket bryter mot projektets centrala löfte: "every edge is real". Dessutom saknas vissa anrop helt utan att
användaren får veta det.

| Princip | Bedömning |
|---|---|
| Core är ren | Följs |
| Tunna värdar | Följs, med en medveten avvikelse |
| Blockera aldrig UI-tråden | Följs i huvudsak, ett brott (B5) |
| En modell, många renderare | Följs |
| Deterministisk utdata, stabila ID:n | Delvis: ID:n är inte unika mellan projekt (B1) |
| Var tydlig med osäkerhet | **Bryts på flera ställen** (B2, B3, B4) |
| Terminerar alltid | Följs formellt, men trädets storlek är obegränsad (B6) |
| Ramverksanrop är löv | Följs |
| Ingen global eller statisk muterbar state | Följs |
| Inga undantag sväljs | Följs, med en mindre lucka (M2) |
| Kodkonventioner och tester | Följs i huvudsak (M4, M5) |

### Så gjordes granskningen

- All kod i `src/` lästes, liksom testinfrastrukturen och de flesta analystesterna och fixturerna.
- `dotnet test`: 104 av 104 tester går igenom.
- B1–B4 och B6 är **bekräftade genom körning**: små exempellösningar kördes mot Core i ett tillfälligt projekt
  utanför repot. B5 och de mindre avvikelserna bygger på kodläsning, där inget annat anges.
- Tillägget kördes inte i Visual Studio.

---

## Var koden bryter mot principerna

### B1. Metoder i olika projekt blandas ihop och ger felaktiga kanter (allvarlig)

**Principer:** "every edge is real", "stable IDs", "list all implementations … never guess a single one".

**Var:** `src/CallTrail.Core/Analysis/SymbolClassifier.cs:34-41`. `Key` använder Roslyns dokumentations-ID, till exempel
`M:Common.Helper.Do`. Det innehåller inte vilket projekt metoden ligger i. Två projekt som har varsin klass med
samma fullständiga namn får därför samma nyckel.

Nyckeln används på flera ställen:

| Fil | Följd vid krock |
|---|---|
| `InvocationCollector.cs:41-45` | Cachen ger den ena metodens anrop åt den andra |
| `CallTargetResolver.cs:176-180` | Den ena av två implementationer försvinner |
| `CallTreeBuilder.cs:131` | En metod kan felaktigt markeras som rekursiv (kodläsning) |
| `MethodLocator.cs:54-58` | Den första träffen väljs tyst, i stället för att namnet rapporteras som tvetydigt |

**Bekräftat:** projekten `Orders` och `Billing` har varsin intern `Common.Helper`. `OrdersJob` anropar i verkligheten
`OrdersOnly()`, men trädet visar:

```
Runner.Go(IJob)
└── [interface] IJob.Run()
    ├── BillingJob.Run()
    │   └── Helper.Do()
    │       └── Helper.BillingOnly()
    ├── Job.Run()                      <- finns i båda projekten, bara en visas
    └── OrdersJob.Run()
        └── Helper.Do()
            └── Helper.BillingOnly()   <- FEL: ska vara OrdersOnly()
```

Det är rimligt att anta att detta förekommer i verkliga lösningar, till exempel med flera tjänster som har kopierade
hjälpklasser, eller typer utan namnrymd.

**Förslag:** låt nyckeln även innehålla projektets eller assemblyts identitet. Samma projekt byggt för flera målramverk
ska fortfarande räknas som ett. Lägg till en fixtur med två projekt som har samma typnamn.

### B2. Anrop utelämnas utan att det syns (allvarlig)

**Principer:** "Be explicit about uncertainty", och löftet om ett "complete outgoing call tree".

**Var:** `src/CallTrail.Core/Analysis/InvocationCollector.cs:124-206`. `CallSiteWalker` hanterar bara vanliga anrop,
objektskapande, egenskaper, dynamiska anrop och ogiltig kod. Detta saknas i trädet, bekräftat genom körning:

| Kod | Vad som saknas | Dokumenterat? |
|---|---|---|
| `v.Select(F)` (metodgrupp) | `F` och allt den anropar | **Nej** |
| `new Derived()` där `Base()` anropar `Setup()` | `Base()` och `Setup()` | Delvis: att implicit `base()` döljs, men inte följden |
| `a + b`, implicit konvertering | Operatorn och dess anrop | Ja |
| `using var r = ...` | `Dispose()` | Ja |
| `foreach` över egen samling | `GetEnumerator()` | Ja |
| Fält med `= Start()` | `Start()` när objektet skapas | Ja |

"Ja" betyder att det står i `ImplementationConclusion.md` (Step 2, "Known limits"). Användaren av tillägget ser det inte.

Metodgruppen är värst, eftersom den är så vanlig. `v.Select(x => F(x))` visar `F`, men den likvärdiga `v.Select(F)`
gör det inte. Den implicita `base()` hoppas över medvetet på rad 148-151 för att slippa `object.Object()`, men regeln
döljer även baskonstruktorer som har egen kod i lösningen.

**Förslag:** ta med metodgrupper (markerade som delegat), och implicit `base()` när baskonstruktorn har kod i lösningen.
Hantera resten stegvis, eller visa begränsningen för användaren.

### B3. Möjliga mål filtreras bort, ibland med felaktig förklaring

**Princip:** "list all implementations found in the solution as possible targets".

- **En riktig implementation kan döljas.** `TypeCompatibility.cs:34-38` (`MayImplement`) utesluter en basklass som
  implementerar samma generiska interface med andra typargument. Exempel: `HBase : IHandler<string>` har även
  `Handle(int)`, och `HDerived : HBase, IHandler<int>` ärver den.
  - Roslyn hittar `HBase.Handle(int)`, men filtret i `CallTargetResolver.cs:74-76` tar bort den.
  - Trädet påstår då `(no implementations found in solution)`, vilket är fel.
  - Begränsningen är dokumenterad under Step 4, men kommentaren på `TypeCompatibility.cs:9` säger motsatsen:
    "a real target is never hidden".
- **Externa mål nämns inte.** `CallTargetResolver.cs:151-155` tar bara med implementationer i lösningen när interfacet
  kommer från ramverket. Det är rimligt, men `RenderText.cs:55` säger "Any of the implementations below may run".
  För `IDisposable.Dispose()` kan även en ramverksklass köras, och det framgår inte.

**Förslag:** gör filtret försiktigare och ändra förklaringen för ramverksinterface, till exempel "eller en
implementation utanför lösningen".

### B4. En ofullständig route visas som om den vore säker

**Princip:** "Be explicit about uncertainty … never guess".

**Var:** `src/CallTrail.Core/Analysis/MinimalApiDetector.cs:148`. När en `IEndpointRouteBuilder` skickas in till en metod
antas den sakna prefix. Mönstret är vanligt:

```csharp
app.MapGroup("/api/v1").MapOrders();
static void MapOrders(this IEndpointRouteBuilder b) { b.MapGet("/orders", ...); }
```

**Bekräftat:** resultatet blir `GET /orders`, fast den riktiga routen är `/api/v1/orders`. Kodens egen lösning för okända
delar, `<uttryck>`, används inte här. Antagandet står i kodkommentaren på rad 18-19 men syns inte i trädet.

**Förslag:** markera prefixet som okänt när byggaren är en parameter, eller följ anropen till metoden.

### B5. Hela trädvyn byggs på UI-tråden

**Princip:** "Never block the UI thread."

**Var:** `src/CallTrail.Vsix/ViewModels/CallTreeViewModel.cs:62`. `CallTreeOutline.Build(tree)` går rekursivt igenom hela
trädet, och anropas efter bytet till UI-tråden i `ShowCallTreeCommand.cs:68-75`. Kommentaren i `CallNodeViewModel.cs:10-11`
säger att stora träd förblir billiga eftersom rader skapas vid behov. Det gäller bara vymodellerna, inte underliggande
`OutlineRow`.

Uppmätt tid för `Build` på .NET 10 (Visual Studio kör .NET Framework 4.8, så tiderna där kan skilja sig): 38 ms för
cirka 89 000 noder och 931 ms för 1,4 miljoner. Problemet märks alltså bara för mycket stora träd, men se B6.

**Förslag:** bygg `OutlineRow` i bakgrunden, i `BuildAsync`, och skicka den färdiga raden till vymodellen. En liten ändring.

### B6. Trädets storlek är obegränsad

**Princip:** "Always terminate". Den uppfylls formellt genom cykeldetektering och maxdjup, men inte alltid i praktiken.

**Var:** `src/CallTrail.Core/Analysis/CallTreeBuilder.cs:147-162`. Varje anropsställe får en egen kopia av hela delträdet,
så storleken växer exponentiellt. Mätning med bara 11 metoder och standarddjupet 10:

| Anrop per metod | Noder | Tid för analysen |
|---|---|---|
| 2 | 2 047 | 16 ms |
| 3 | 88 573 | 509 ms |
| 4 | 1 398 101 | 3 938 ms |

Testet är en konstruerad värsta situation, men interface med många implementationer ger samma effekt. Kodbasens egen
dokumentation nämner risken och att den inte är mätt på en stor lösning.

Användaren kan inte heller avbryta: `CallTreeViewModel.cs:47-56` avbryter bara när en ny körning startar. Att stänga
fönstret avbryter inte.

**Förslag:** en gräns för antalet noder med en tydlig markering, eller delträd som expanderas en gång och sedan hänvisas
till. Lägg till en avbryt-knapp (ändrar fönstrets beteende, så det behöver beslutas först).

---

## Mindre avvikelser

- **M1. Lokalisering av startmetoden ligger i Core.** CLAUDE.md säger att värdarna ska hitta startmetoden, men
  `MethodLocator`, `EndpointLocator`, `EnclosingMethodFinder` och `StartPointFinder` ligger i Core. Det följer i stället
  regeln "Keep logic out of the extension" och gör koden testbar. *Rekommendation: behåll koden och uppdatera CLAUDE.md.*
- **M2. Tillägget fångar inte alla fel själv.** I `ShowCallTreeCommand.cs:29-51` ligger hämtningen av fönster, dokument
  och workspace utanför `try`-blocket, som börjar i `RunAsync` på rad 63. Sådana fel når därför inte CallTrails egen
  felvisning. Hur Community Toolkit hanterar dem har inte kontrollerats.
- **M3. En gammal körning kan skriva över nyare innehåll.**
  - `ShowCallTreeCommand.cs:82-86` kontrollerar inte om körningen har ersatts innan felet visas.
  - Avslutet på rad 40-44 avbryter inte en pågående körning, så dess resultat kan ersätta meddelandet.
- **M4. Testluckor.** Regeln är en fixtur per anropstyp som stöds. Egenskaper som skrivs till (setter, `+=`, `??=`)
  stöds i `InvocationCollector.cs:224-241`, men ingen fixtur har en setter med kod. `CliArguments.cs` saknar tester.
- **M5. Kodstilen kontrolleras inte i bygget.** `.editorconfig` har regler på varningsnivå, men
  `EnforceCodeStyleInBuild` är inte satt i `Directory.Build.props`. "Warnings as errors" omfattar därför inte alla
  stilregler. `dotnet format --verify-no-changes` rapporterade inga avvikelser, men varnade vid inläsningen.
- **M6. Död kod.** `IsBusy` (`CallTreeViewModel.cs:37`) sätts men används inte, varken i XAML eller annan kod.
- **M7. En lång metod.** `CliArguments.Parse` (`CliArguments.cs:39-99`) både tolkar och validerar på cirka 60 rader.
  Det är den tydligaste avvikelsen från "Functions do one thing", men har liten betydelse i ett utvecklingsverktyg.

---

## Var koden är i linje med principerna

- **Core är ren.** `CallTrail.Core.csproj` har bara två paket: Roslyn och `System.Collections.Immutable`. Sökning i Core
  gav inga träffar på konsol-, fil- eller nätverksanrop eller Visual Studio-referenser. ASP.NET-typer matchas på namn
  (`ControllerEndpointDetector.cs:16-27`), så ingen sådan referens behövs.
- **Beroendena går åt rätt håll.** `CallTrail.Vsix.csproj` och `CallTrail.Cli.csproj` refererar till Core, aldrig tvärtom.
- **Värdarna är tunna.** `SymbolAtCaretService.cs:24-39` hittar bara dokumentet och anropar Core. CLI:ts
  `Program.cs:53-74` laddar, anropar Core och skriver ut.
- **Analysen körs i bakgrunden.** `ShowCallTreeCommand.cs:65-68` byter till en bakgrundstråd och sedan tillbaka via
  `JoinableTaskFactory`. Avbrytning skickas genom hela analysen (`CallTreeBuilder.cs:112, 174`).
- **En modell, många renderare.** `TextRenderer`, `MermaidRenderer` och `CallTreeOutline` läser bara `CallTree`.
  `RenderText.cs` ger gemensamma formuleringar.
- **Oföränderlig modell.** Records och `ImmutableArray` används i hela `Model/`, och standardvärden normaliseras
  (`CallNode.cs:23-24`).
- **Deterministisk ordning.** Anrop sorteras i `InvocationCollector.cs:67-72`, mål i `CallTargetResolver.cs:181-182` och
  endpoints i `EndpointLocator.cs:103-107`. Renderarna använder alltid `\n`.
- **Osäkerhet visas när anropet väl är hittat.** `CallKind` skiljer på direkta, interface-, virtuella och delegatanrop.
  Delegater och olösta anrop får inga gissade mål (`CallTargetResolver.cs:40-50`).
- **Rekursion och djup.** Cykler markeras och expanderas inte (`CallTreeBuilder.cs:131-134`). Djupgränsen är 10
  (`CallTreeOptions.cs:15`) och markeras bara när metoden faktiskt gör anrop (`CallTreeBuilder.cs:136-145`).
- **Ramverksanrop är löv** (`CallTreeBuilder.cs:126-129`) och kan väljas bort med `IncludeExternalCalls`. Valet finns i
  CLI:t men inte i tillägget, som alltid använder standardvärdena (`ShowCallTreeCommand.cs:98`).
- **Ingen muterbar statisk state i `src/`.** Statiska fält är `readonly` och ändras aldrig. Cacharna skapas per
  trädbygge (`CallTreeBuilder.cs:83`).
- **Fel visas.** `CallTreeViewModel.cs:78-83` visar fel i fönstret och skriver hela undantaget till utdatapanelen. Det
  enda undantag som ignoreras är en avbruten körning (`ShowCallTreeCommand.cs:78-81`), med motivering.
- **Roslyn paketeras inte.** Versionen är låst till 4.0.1 i `Directory.Packages.props`, och målet
  `ExcludeVisualStudioProvidedAssemblies` i `CallTrail.Vsix.csproj` tar bort resten. Den byggda `.vsix`-filen i
  `bin/Debug` innehåller bara CallTrails egna assemblies och Toolkit.
- **Konventioner.** `Nullable` och `TreatWarningsAsErrors` gäller alla projekt i `src/` och testprojektet
  (`Directory.Build.props`). XML-kommentarer på Cores publika API krävs av bygget (`CallTrail.Core.csproj`).
- **Arbetssätt.** Efter den första committen har allt gått via feature-brancher. Inga befintliga C#-fixturer verkar ha
  ändrats för att få tester gröna: historiken visar bara utökningar i samband med nya steg.

---

## Rekommenderad ordning

1. **B1:** felaktiga kanter är värst, och rättningen är avgränsad till nyckeln.
2. **B2:** börja med metodgrupper och implicit `base()`.
3. **B4 och B3:** sluta visa osäkra uppgifter som säkra.
4. **B5:** liten ändring med tydlig nytta.
5. **B6:** kräver ett designbeslut. Mät på en stor lösning först.

B1 och B2 bör vara lösta före publiceringen (milstolpe 5), eftersom korrekta och kompletta träd är verktygets
viktigaste argument gentemot AI-assistenter. Varje rättning bör få en egen fixtur.
