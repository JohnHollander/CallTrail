# Granskning av CallTrail: sammanfattning

CallTrail är ett tillägg till Visual Studio som visar vilka metoder en metod anropar, som ett träd. Koden (`main`, commit
`3d79844`) har granskats ur tre perspektiv. Beteckningar som B1 och S1 hänvisar till de fullständiga rapporterna:
[upg2b_1.md](upg2b_1.md), [upg2b_2.md](upg2b_2.md) och [upg2b_3.md](upg2b_3.md).

**Helhetsbild:** projektet har en bra struktur och är överlag lättläst. Inga hemligheter hittades. Men trädet kan i vissa
fall visa fel eller ofullständig information, och en felskriven kodrad kan krascha processen. Alla 104 tester går
igenom, men de täcker inte de allvarligaste felen. Ingen kod ändrades under granskningen.

**Tre saker bör rättas före publicering:**

1. Metoder i olika projekt blandas ihop, så att trädet visar anrop som inte finns (B1).
2. Vissa anrop saknas i trädet utan att det syns (B2).
3. En variabel som refererar till sig själv ger en krasch (S1).

De viktigaste felen bekräftades genom att köra små exempel mot koden. Tillägget kördes inte i Visual Studio.

---

## Arkitektur

**Strukturen följer principerna i CLAUDE.md väl. Bristerna finns i trädets korrekthet**, alltså i projektets centrala löfte
att varje visat anrop är verkligt.

### I linje med principerna

- **Ren kärna:** `CallTrail.Core` har inga fil-, konsol- eller nätverksanrop och inga referenser till Visual Studio.
- **Tunna värdar:** tillägget och CLI:t hämtar en lösning, anropar Core och visar resultatet.
- **En modell, flera vyer:** text, Mermaid och trädvyn läser samma oföränderliga modell och analyserar aldrig kod.
- **Bakgrundskörning:** analysen körs utanför UI-tråden och kan avbrytas av en ny körning.
- **Säkert slut:** rekursion markeras, djupet begränsas till 10 och ramverksanrop expanderas inte.
- **Paketering:** Roslyn följer inte med i tillägget, precis som det ska vara.

### Brott mot principerna

| # | Brott | Var |
|---|---|---|
| **B1** | Metoder med samma fullständiga namn i olika projekt får samma nyckel. I ett test visade trädet att `OrdersJob` anropar `BillingOnly()`, vilket är fel. En av två implementationer kan också försvinna. | `SymbolClassifier.cs:34-41` |
| **B2** | Anrop saknas utan förvarning: metodgrupper som `Select(F)`, baskonstruktorer som anropas implicit, operatorer, `using`, `foreach` och fältinitierare. | `InvocationCollector.cs:124-206` |
| **B3** | En verklig implementation kan filtreras bort, och trädet påstår då att ingen finns. För ramverksinterface framgår det inte att även kod utanför lösningen kan köras. | `TypeCompatibility.cs:34-38` |
| **B4** | En route visas som säker fast prefixet är okänt: `GET /orders` i stället för `/api/v1/orders`. | `MinimalApiDetector.cs:148` |
| **B5** | Raderna till trädvyn byggs på UI-tråden. Det märks bara för mycket stora träd. | `CallTreeViewModel.cs:62` |
| **B6** | Trädets storlek är obegränsad. I ett konstruerat värstafall gav 11 metoder 1,4 miljoner noder. Användaren kan inte heller avbryta utan att starta en ny körning. | `CallTreeBuilder.cs:147-162` |

B1 är allvarligast eftersom trädet blir direkt felaktigt. B2–B4 bryter mot principen att vara tydlig med osäkerhet.

### Mindre avvikelser

- Sökningen efter startmetoden ligger i Core, inte i värdarna som CLAUDE.md säger. Det gör koden testbar, så det är
  dokumentet som bör ändras.
- En gammal körning kan i vissa lägen skriva över nyare innehåll i fönstret.
- Egenskaper som skrivs till (setters med kod) och CLI:ts argumenttolkning saknar tester.
- Reglerna för kodstil kontrolleras inte i bygget, och egenskapen `IsBusy` används inte.

### Rekommendation

Rätta B1 först och därefter B2, båda före publiceringen. Sedan B4 och B3, följt av B5 som är en liten ändring. B6 kräver ett
designbeslut och bör först mätas på en stor lösning. Varje rättning bör få ett eget testfall.

---

## Säkerhet

**Inga hårdkodade hemligheter hittades, varken i filerna eller i git-historiken.** Verktyget körs lokalt, utan server, databas
eller nätverkstrafik. Det opålitliga är i stället *koden som analyseras*, till exempel ett okänt repo. Allvaret är
bedömt utifrån det.

### Fynd

| # | Fynd | Var | Allvar |
|---|---|---|---|
| **S1** | Oändlig rekursion ger stacköverflöd | `MinimalApiDetector.cs:143-146` | **Hög** |
| **S2** | CLI:t kör byggkommandon ur lösningen det analyserar | `WorkspaceLoader.cs:24-29` | Medel |
| **S3** | Inget tak för `--max-depth`; 5 000 nivåer gav stacköverflöd | `CliArguments.cs:83-84` | Låg |
| **S4** | Tomma eller felaktiga argument ger ohanterade undantag, och `--format 7` godtas | `CliArguments.cs:69-78` | Låg |
| **S5** | Styrtecken ur källkoden följer med till textutdatan | `TextRenderer.cs:39, 93` | Låg |
| **S6** | Mermaid-escapningen missar `&`, `#` och radbrytningar | `MermaidRenderer.cs:153-156` | Låg |
| **S7** | Sökvägar och kodnamn skrivs i loggar och felmeddelanden | `CallTreeViewModel.cs:80-82, 99` | Låg |
| **S8** | Debugsymboler med byggdatorns sökvägar följer med i tillägget | `CallTrail.Vsix.csproj:27` | Låg |
| **S9** | `MessagePack 2.2.85` har 13 kända sårbarheter | Transitivt beroende i `CallTrail.Vsix` | Låg |

**S1** är det viktigaste fyndet. Den här raden räcker, följd av ett `MapGet`-anrop på `g`:

```csharp
RouteGroupBuilder g = g.MapGroup("/x");
```

Raden kompilerar inte, men tillägget analyserar även ofärdig kod. Ett skrivfel kan därför räcka. Felet kan inte fångas med
`try/catch`. Kraschen är bekräftad i Core. I tillägget bör den ta med sig hela Visual Studio och osparat arbete.

**S2** är så MSBuild fungerar, men det är inte uppenbart för den som bara vill läsa okänd kod. I ett test kördes ett
kommando ur projektfilen när trädet skulle visas. CLI:t publiceras inte, vilket begränsar risken. Tillägget använder
lösningen som Visual Studio redan har laddat.

**S7:** allt stannar på den egna datorn, och inga lösenord eller hela källfiler loggas. Utdatan bör ändå ses över innan
den klistras in i ett publikt ärende, eftersom den kan innehålla användarnamn och namn ur kundkod.

**S9:** paketet skickas inte med i tillägget och används inte direkt av koden, så fyndet är främst en varning i verktyg.

### Kontrollerat utan fynd

- **SQL- och kommandoinjektion:** `src/` har ingen databaskod och startar inga processer.
- **Path traversal:** CLI:t öppnar den fil användaren själv anger, och tillägget bara filer ur lösningen.
- **Nätverk, deserialisering och kryptografi:** inga nätverksanrop och ingen riskabel användning.
- **Standardvärden:** paket hämtas bara från nuget.org, och paketversionerna är centralt låsta.

`.gitignore` bör kompletteras med `*.snk` och `*.pem` om tillägget ska signeras.

### Rekommendation

Rätta S1 före publiceringen: håll reda på vilka variabler som redan har besökts och lägg till ett test. Ta S8 och S7 i
samband med publiceringen, och därefter S3–S5. S6 bör lösas innan "Copy as Mermaid" byggs. S2 och S9 räcker det att
dokumentera. Kör inte CLI:t på kod du inte litar på.

---

## Kodkvalitet

**Kodbasen är överlag lättläst**, med korta metoder, bra namn och kommentarer som förklarar varför. De fem problemen nedan är
undantag, rangordnade efter hur mycket de påverkar användaren och risken vid framtida ändringar.

### 1. CLI:t rapporterar framgång fast projekt inte kunde läsas in
*Felhantering: `WorkspaceLoader.cs:24-36`, `Program.cs:26-45`*

Fel från MSBuild skrivs ut, men körningen fortsätter. Ett test med ett trasigt beroende gav ett ofullständigt träd och
slutkod 0, så ett skript som använder CLI:t märker ingenting. Vissa andra inläsningsfel ger i stället en rå stackspårning.
**Förslag:** skriv en tydlig varning, använd en egen slutkod och fånga övriga inläsningsfel.

### 2. Kommandots `ExecuteAsync` gör för mycket, utanför felhanteringen
*Flera ansvar, felhantering: `ShowCallTreeCommand.cs:27-53`*

Metoden öppnar fönstret, validerar dokumentet, läser markören, hämtar lösningen och startar analysen. Anropen till Visual
Studio ligger utanför `try`-blocket. Community Toolkit loggar felen, men de visas inte i CallTrails fönster.
**Förslag:** dela upp metoden och låt felhanteringen omfatta allt efter att fönstret öppnats.

### 3. `Prefix` döljer gissningar och rekursion
*Svårläst, flera ansvar: `MinimalApiDetector.cs:123-149`*

Metoden hanterar fem fall och anropar sig själv från tre ställen. En tom sträng betyder både "inget prefix" och "vi vet
inte". Både kraschen (S1) och den felaktiga routen (B4) finns här.
**Förslag:** en metod per fall, och skilj på "inget" och "okänt" i returtypen.

### 4. `SymbolClassifier` gör annat än namnet säger
*Namngivning, flera ansvar: `SymbolClassifier.cs:11-100`*

Klassen hanterar även identitet, normalisering, visning och positioner. `Definition` och `Declaration` är lätta att
förväxla, och `Key` berättar inte att den inte är unik mellan projekt, vilket är orsaken till B1. Modellen har liknande
otydligheter: `CallSite` är både en typ och en egenskap med annan betydelse, och `CallNode.Children` innehåller inte noder
utan `CallEdge`.
**Förslag:** dela upp klassen och samla normalisering och nyckel i en metod. Byt namn i de publika typerna före publiceringen.

### 5. `FindAllAsync` gör fyra saker och hoppar tyst över projekt
*Flera ansvar, felhantering: `EndpointLocator.cs:63-110`*

Metoden söker efter controllers och minimal API:er, tar bort dubbletter och sorterar. De två sista stegen är en svårläst
LINQ-kedja. Projekt som Roslyn inte kan kompilera hoppas över utan meddelande, vilket även gäller `MethodLocator`.
**Förslag:** dela upp metoden och rapportera projekt som inte kunde analyseras.

### Nästan på listan

`ControllerEndpointDetector.ActionRoutes`, `CliArguments.Parse` och `CallTreeBuilder.BuildNodeAsync` är långa eller täta men går
att följa. `SymbolAtCaretService` och `MethodLookupException` har något missvisande namn.

### Rekommendation

Börja med problem 3 och 4, trots att 1 och 2 rankas högre. De hänger ihop med S1, B4 och B1, så struktur och fel kan rättas
samtidigt. Därefter 2 och 1, som är små ändringar, och sist 5.
