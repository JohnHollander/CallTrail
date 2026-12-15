# CallTrail – slutsats av implementationen (steg 0–5)

## Vad identifierade agenten?

Agenten delade upp arbetet enligt planen och byggde en analyskärna, ett CLI och ett Visual Studio-tillägg som visar en
metods anropsträd. Den såg tidigt att kärnan måste låsas till Roslyn 4.0.1 för att fungera i Visual Studio 2022, medan
CLI och tester behöver en nyare version. Den hanterade också svårare fall: rekursion, djupgräns, anrop via interface
och virtuella metoder, samt HTTP-endpoints.

Flera egna fel hittade agenten själv. Genom att granska snapshots före godkännande upptäckte den att kompilatorns
implicita `object()`-anrop visades i trädet, och att ett test inte täckte det som namnet lovade. Den dokumenterade även
kända begränsningar och val som den gjort utan att fråga.


## Vad ville agenten göra som du stoppade och varför?
I planen ville agenten bygga verktyget som en nuget.  Jag valde att ändra planen till att bygga en extension istället.
Agenten ville också publicera tillägget men jag avvaktar med det för vidare bedömning innan jag väljer licens, copyright och
utgivare.


## Vad missade den?

- **Arbetssätt:** den försökte lägga till ett NuGet-paket utan godkännande (stoppades av Claude Codes säkerhetskontroll),
  började på en testfil utanför planen (stoppades av användaren) och committade två skärmdumpar av misstag.
- **Miljön:** den använde ett API som saknas i Roslyn 4.0.1 och byggde först med fel MSBuild-version, trots att
  `global.json` kräver .NET 10.
- **Noggrannhet:** den lämnade platshållare i koden, och en skriptad ändring misslyckades utan att det märktes direkt.
- **Kvarvarande luckor:** konventionella routes (`MapControllerRoute`) och vissa minimal API-fall stöds inte, och
  prestandan är inte mätt på en stor solution.

De flesta felen rättades före merge. Lärdomen är att bygge, tester och mänsklig granskning alla behövdes.

## Är projektet körbart efter implementationen?

**Ja.** Vid kontroll 2026-12-15 passerade alla 104 tester, CLI:t skrev ut ett korrekt anropsträd och tillägget byggdes
till en `.vsix` (med versionskonfliktvarningar). Tillägget startades inte vid kontrollen, men enligt dokumentationen är
det manuellt testat med godkänt resultat i Visual Studio. Att bygga tillägget kräver Visual Studio 2026; `dotnet build`
hoppar över det.

Projektet är däremot inte färdigt för publicering: steg 6 (publicering) och det valfria steg 7 återstår, och
installation i Visual Studio 2022 är inte redovisad som testad.
