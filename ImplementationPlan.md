# CallTrail – Implementation Plan

## Context
The repo is greenfield: only `CLAUDE.md` exists (plus an untracked `.vs/`). The goal is a VS 2022+
extension that shows the outgoing call tree of a method, built from Roslyn's semantic model. This plan
turns the six milestones in CLAUDE.md into concrete steps, projects, classes and NuGet packages.
Every step happens on its own feature branch (never on `main`), with tests written together with the code.

---

## NuGet packages (need your approval, per CLAUDE.md rules)

| Project | Package | Version / note |
|---|---|---|
| Core | `Microsoft.CodeAnalysis.CSharp.Workspaces` | **4.0.1**: the Roslyn version in VS 2022 17.0 (the lowest supported VS). Compile-time only; it is not bundled into the VSIX. |
| Core | `System.Collections.Immutable` | comes in with Roslyn; no separate reference needed |
| Vsix | `Microsoft.VisualStudio.SDK` | 17.0.x (`ExcludeAssets=runtime`) |
| Vsix | `Microsoft.VSSDK.BuildTools` | 17.x |
| Vsix | `Community.VisualStudio.Toolkit.17` | latest 17.0.x |
| Vsix | `Microsoft.VisualStudio.LanguageServices` | 4.0.1, for `VisualStudioWorkspace` (`ExcludeAssets=runtime`) |
| Cli + Tests | `Microsoft.Build.Locator` | latest |
| Cli + Tests | `Microsoft.CodeAnalysis.Workspaces.MSBuild` | see open decision 1 |
| Tests | `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk` | latest |

No CLI-parsing library: the dev CLI parses its few arguments by hand. No snapshot library: a small
helper compares output with `.txt`/`.mmd` files (see open decision 2).

---

## Target structure

```
/
├── .gitignore  .editorconfig  Directory.Build.props  Directory.Packages.props  CallTrail.slnx
├── src/
│   ├── CallTrail.Core/
│   │   ├── Model/        CallTree.cs, CallNode.cs, CallEdge.cs, CallKind.cs, NodeFlags.cs,
│   │   │                 SourceLocation.cs, NodeId.cs, EndpointInfo.cs
│   │   ├── Analysis/     CallTreeBuilder.cs, CallTreeOptions.cs, InvocationCollector.cs,
│   │   │                 CallTargetResolver.cs, ImplementationFinder.cs, SymbolClassifier.cs,
│   │   │                 MethodLocator.cs, EndpointDetector.cs
│   │   └── Rendering/    ICallTreeRenderer.cs, TextRenderer.cs, MermaidRenderer.cs
│   ├── CallTrail.Cli/    Program.cs, CliArguments.cs, WorkspaceLoader.cs
│   └── CallTrail.Vsix/   CallTrailPackage.cs, source.extension.vsixmanifest, VSCommandTable.vsct,
│                         Commands/ShowCallTreeCommand.cs,
│                         ToolWindows/CallTreeToolWindow.cs, CallTreeControl.xaml(.cs),
│                         ViewModels/CallTreeViewModel.cs, CallNodeViewModel.cs,
│                         Services/SymbolAtCaretService.cs, NavigationService.cs, OutputPaneLogger.cs
└── tests/
    ├── CallTrail.Core.Tests/   Analysis/*Tests.cs, Rendering/*Tests.cs, Snapshots/*.txt|*.mmd,
    │                           Infrastructure/FixtureWorkspace.cs, SnapshotAssert.cs
    └── Fixtures/               Fixtures.sln with SimpleCalls/, WebApiSample/ (more added per milestone)
```

`Directory.Build.props` sets `Nullable=enable`, `TreatWarningsAsErrors=true`, `LangVersion=latest`.
`Directory.Packages.props` gives central package versions, which makes the Roslyn pin visible in one place.
The fixtures are **not** part of `CallTrail.slnx`. The test project excludes `Fixtures/**` from
compilation; fixtures are loaded at runtime through `MSBuildWorkspace`.

---

## Step 0: Repo scaffolding (done, together with Step 1)
- `.editorconfig`, `Directory.Build.props`, `Directory.Packages.props`, `global.json` (.NET 10 SDK),
  `nuget.config` (nuget.org only).
- `CallTrail.slnx` with Core and Core.Tests. Cli is added in Step 2, Vsix in Step 3.

## Step 1: Core model + renderers (Milestone 1a, done)
**Model** (immutable records with XML docs):
- `CallTree(CallNode Root, EndpointInfo? Endpoint)`
- `CallNode(NodeId Id, string ContainingType, string DisplayName, SourceLocation? Location, NodeFlags Flags, ImmutableArray<CallEdge> Children)`
- `CallEdge(CallKind Kind, string CalledMember, SourceLocation CallSite, ImmutableArray<CallNode> Targets)`.
  `CalledMember` is the member named at the call site (for example the interface method). `Targets` are the
  methods that may run: exactly one for a direct call, all candidates for interface/virtual calls, and empty when
  nothing could be found.
- `CallKind`: `Direct, Interface, Virtual, Delegate`. This is how the call is dispatched. Whether a method is
  external is a fact about the node, so it is a flag.
- `NodeFlags` (flags enum): `Recursive, DepthLimitReached, External`. "No implementations" and "unresolved
  delegate" are an edge with no targets.
- `SourceLocation(string FilePath, int Line, int Column)`, 1-based. Plain data with no Roslyn types.
- `NodeId`: holds the stable ID string. The builder in Step 2 creates it.

**Renderers** (`ICallTreeRenderer.Render(CallTree) → string`, always `\n` line endings):
- `TextRenderer`: an indented tree with markers such as `[interface]`, `(recursive)` and `[external]`.
- `MermaidRenderer`: `flowchart TD` with node IDs `n0, n1, …` in depth-first order. Interface, virtual and
  delegate calls are drawn as a hexagon with dotted arrows to each candidate.

Tests: hand-built trees (`SampleTrees`) compared with snapshot files in `Rendering/Snapshots/` using
`SnapshotAssert`.

## Step 2: Core analysis, direct calls + dev CLI (Milestone 1b)
- `CallTreeOptions(int MaxDepth = 10, bool IncludeExternalCalls = true)`
- `MethodLocator.FindAsync(Solution, string fullyQualifiedName)` → `IMethodSymbol`. Used by the CLI and tests.
- `InvocationCollector`: for a method, gets its `DeclaringSyntaxReferences` and walks the bodies for `InvocationExpressionSyntax`, `ObjectCreationExpressionSyntax`, property accessors and local functions. It uses `SemanticModel.GetSymbolInfo` and returns `(IMethodSymbol, callSite)` in source order.
- `SymbolClassifier`: decides whether a symbol is in source (`Locations.Any(l => l.IsInSource)`) or external.
- `CallTreeBuilder.BuildAsync(Solution, IMethodSymbol, CallTreeOptions, CancellationToken)`: the entry point. It recurses depth-first, tracks the current path for cycle detection, never expands external calls, and sorts children by call-site position (deterministic).
- **Cli**: `Program.cs` → `MSBuildLocator.RegisterDefaults()` → `WorkspaceLoader` opens the solution → `MethodLocator` → `CallTreeBuilder` → prints the result as `--format text|mermaid`.
- **Fixture** `SimpleCalls`: a chain A→B→C, a branch, a static call and a BCL call.
- Tests: `FixtureWorkspace` loads the fixture solution once per test class (xUnit class fixture), then snapshot tests check the tree.

## Step 3: VSIX MVP (Milestone 2)
- Create from the Community Toolkit "VSIX Project w/Command (Community)" template. It is a non-SDK-style net48 csproj, the most reliable option for VSIX, and gets added to the slnx.
- `CallTrailPackage`: `ToolkitPackage`, `AsyncPackage` with background load. Registers the tool window.
- `VSCommandTable.vsct`: **Show Call Tree** in the code-window context menu (`IDM_VS_CTXT_CODEWIN`).
- `ShowCallTreeCommand` (`BaseCommand<T>`):
  1. On the UI thread: get the active document and caret position (`VS.Documents.GetActiveDocumentViewAsync`).
  2. Switch to a background thread with `TaskScheduler.Default` and get `VisualStudioWorkspace` through `IComponentModel`.
  3. `SymbolAtCaretService`: finds the `Document` → `SemanticModel` → enclosing `IMethodSymbol` (works with unsaved changes).
  4. `CallTreeBuilder.BuildAsync` with a `CancellationToken`. Starting a new run cancels the previous one.
  5. Switch back to the UI thread and show the result in the tool window.
- `CallTreeToolWindow` (`BaseToolWindow<T>`) + `CallTreeControl.xaml`: a `TreeView` bound to `CallNodeViewModel`, plus a status line for loading, error and "no method at caret" messages.
- `NavigationService`: double-click or Enter → `VS.Documents.OpenAsync(path)` and move the caret to line/column.
- `OutputPaneLogger`: errors go to the "CallTrail" output pane and appear in the tool window too. No swallowed exceptions.
- Check that `Microsoft.CodeAnalysis*.dll` is **not** in the built `.vsix`: open it as a zip and look.

## Step 4: Interfaces, virtual, delegates, cycles, depth (Milestone 3, done)
- `CallTargetResolver`: decides the `CallKind`:
  - interface member → `ImplementationFinder` uses `SymbolFinder.FindImplementationsAsync` and lists **all** implementations in the solution. None found → an edge with no targets.
  - `virtual`/`abstract`/`override` → `SymbolFinder.FindOverridesAsync` + the base method itself.
  - delegate `Invoke` / `Func`/`Action` → `Delegate` edge with no targets. Lambdas declared inside the method body are walked as part of the parent.
- Finish the `Recursive` and `DepthLimitReached` flags. The UI gets icons and tooltips for each `CallKind`/flag.
- Fixture `WebApiSample` (part 1): a service behind an interface with 2 implementations, an abstract base with an override, direct and indirect recursion, a lambda, and `Func<>` passed as an argument.

## Step 5: HTTP endpoints (Milestone 4, done)
- `EndpointDetector`:
  - Controllers: the class derives from `ControllerBase` or has `[ApiController]`. Combines the class `[Route]` with the method's `[HttpGet("…")]` etc. → `EndpointInfo(HttpMethod, RouteTemplate)`. Matched by attribute **metadata name**, so there is no ASP.NET reference in Core.
  - Minimal APIs: when the caret is on `app.MapGet("/x", handler)`, take the route and the `MapGroup` prefixes and resolve the handler (method group or lambda) as the root.
- The root node shows `GET /api/orders/{id}`. The CLI gets `--endpoint "GET /api/orders/{id}"` as an alternative to `--method`.
- Fixture `WebApiSample` (part 2): a controller and minimal API endpoints. It needs the `Microsoft.NET.Sdk.Web` SDK in the fixture only.

## Step 6: Publish (Milestone 5)
- Finish the manifest: icon, description, tags, `InstallationTarget [17.0,)` for amd64 and arm64.
- `README.md` with screenshots, `LICENSE`, `CHANGELOG.md`.
- GitHub Actions: build + test on PRs; a release workflow builds the VSIX on `windows-latest` and attaches it to the GitHub Release. Marketplace publishing (`VsixPublisher.exe`) is a manual step at first.

## Step 7 (stretch): Visited marks + Copy as Mermaid (Milestone 6)
- `IsVisited` on `CallNodeViewModel` (UI state only, not in the Core model). Set when the user navigates.
- A context-menu item **Copy as Mermaid** in the tool window → `MermaidRenderer` → clipboard.

---

## Open decisions (I'll ask before implementing)
1. **Roslyn version in CLI/tests.** `Workspaces.MSBuild` 4.0.1 may fail to load projects with the .NET 10 SDK.
   My recommendation: pin Core to 4.0.1, and let the CLI and tests use a recent `Microsoft.CodeAnalysis.Workspaces.MSBuild`
   (Core compiled against 4.0.1 runs fine on newer Roslyn). The pin still guards what the VSIX depends on.
2. **Snapshot testing.** A handwritten `SnapshotAssert` (no dependency), or the `Verify.Xunit` package? I recommend the handwritten one.
3. **VSIX project style.** Non-SDK-style (from the template, recommended) or SDK-style csproj?

## Verification
- After every step: `dotnet build` and `dotnet test` are green with warnings treated as errors.
- Step 2+: `dotnet run --project src/CallTrail.Cli -- tree --solution tests/Fixtures/Fixtures.sln --method …` prints the expected tree.
- Step 3+: F5 on CallTrail.Vsix opens the experimental instance. Open the fixture solution, right-click a method, choose Show Call Tree, check the tree, click a node and confirm it jumps to the code. Edit code without saving and confirm the tree reflects the change.
- Step 6: install the built `.vsix` in a clean VS 2022 17.0-level instance.
