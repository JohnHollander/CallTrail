# CallTrail – Implementation Conclusion (Steps 0–5)

This summarizes what has been built so far against [ImplementationPlan.md](ImplementationPlan.md).

| Step | Content | Status |
|---|---|---|
| 0 | Repo scaffolding | Done, merged to `main` |
| 1 | Core model + Text/Mermaid renderers (Milestone 1a) | Done, merged to `main` |
| 2 | Core analysis for direct calls + dev CLI (Milestone 1b) | Done: 43/43 tests pass. Merged to `main` (`411f32f`) |
| 3 | Visual Studio extension MVP (Milestone 2) | Done: 60/60 tests pass, manual test in Visual Studio 2026 passed. Merged to `main` from `feature/vsix-mvp` |
| 4 | Interfaces, virtual calls, icons and tooltips (Milestone 3) | Done: 80/80 tests pass, manual test in Visual Studio passed. Merged to `main` from `feature/interface-and-virtual-calls` |
| 5 | HTTP endpoints (Milestone 4) | Done: 104/104 tests pass, manual test in Visual Studio passed. Merged to `main` from `feature/http-endpoints` |

> **Sources for Steps 0 and 1:** the session that built them is not available any more. Their sections
> are based on the git history (commit `c480af7` "Add Core model and text/Mermaid renderers (steps 0-1)",
> merged in `0109f8f`), the files in the repo and the plan. The test results from that session were not
> available, so they are not reported here.

---

## Step 0: Repo scaffolding

Added in commit `c480af7`, together with Step 1:

- `CallTrail.slnx` with `CallTrail.Core` and `CallTrail.Core.Tests`.
- `Directory.Build.props`: `Nullable=enable`, `TreatWarningsAsErrors=true`, `LangVersion=latest`, `Deterministic=true`.
- `Directory.Packages.props`: central package versions. `System.Collections.Immutable` is pinned to **5.0.0**,
  the version shipped with Visual Studio 17.0, the lowest version the extension will support.
- `global.json`: .NET SDK **10.0.405** (`rollForward: latestFeature`).
- `nuget.config`: only nuget.org, whatever feeds are set up on the developer's machine.
- `.editorconfig`: file-scoped namespaces, braces required, `_camelCase` private fields, CRLF line endings.
- `.gitignore`: the standard .NET template, plus `*.received.*` snapshot output and personal Claude settings.
  It was added in a separate commit, `d018f47`.

## Step 1: Core model + renderers (Milestone 1a)

**Model** (`src/CallTrail.Core/Model/`, netstandard2.0, immutable records with XML docs):

- `CallTree(CallNode Root, EndpointInfo? Endpoint)`
- `CallNode(NodeId Id, string ContainingType, string DisplayName, SourceLocation? Location, NodeFlags Flags, ImmutableArray<CallEdge> Children)`.
  It also has a `FullName` property: the type and method together.
- `CallEdge(CallKind Kind, string CalledMember, SourceLocation CallSite, ImmutableArray<CallNode> Targets)`.
  `CalledMember` is the member named at the call site. `Targets` are the methods that may run, and is empty when
  none are known. A default `ImmutableArray` is normalized to empty.
- `CallKind`: `Direct, Interface, Virtual, Delegate`
- `NodeFlags`: `Recursive, DepthLimitReached, External`
- `SourceLocation(FilePath, Line, Column)`, 1-based, with no Roslyn types. Also `NodeId` and `EndpointInfo(HttpMethod, RouteTemplate)`.
- `Polyfills/IsExternalInit.cs` so records compile on netstandard2.0.

**Renderers** (`src/CallTrail.Core/Rendering/`): both implement `ICallTreeRenderer.Render(CallTree) → string`
and always use `\n` line endings.

- `TextRenderer`: an indented tree (`├──`, `└──`) with markers such as `[interface]`, `[external]`, `(recursive)`
  and `(depth limit reached)`.
- `MermaidRenderer`: `flowchart TD` output.
- `RenderText`: shared wording, so both renderers describe the same facts the same way.

**Tests** (`tests/CallTrail.Core.Tests`, net10.0, xUnit):

- `SnapshotAssert`: a handwritten snapshot helper (open decision 2). On a mismatch it writes
  `<name>.received.<ext>` and fails; it never accepts output automatically.
- `SampleTrees` / `TreeBuilder`: hand-built trees.
- 18 test cases: `ModelTests` (4), `TextRendererTests` (7) and `MermaidRendererTests` (7), with 10 snapshot files.

---

## Step 2: Core analysis, direct calls + dev CLI (Milestone 1b)

### Decisions made with the user

- **Roslyn version (open decision 1):** Core is pinned to `Microsoft.CodeAnalysis.CSharp.Workspaces` **4.0.1**, the
  Roslyn in VS 17.0. The CLI and tests use **5.12.0** through `VersionOverride="$(RoslynHostVersion)"`, so they can
  load projects with the .NET 10 SDK. Core compiled against 4.0.1 runs on the newer Roslyn.
- **New packages (approved):** `Microsoft.CodeAnalysis.CSharp.Workspaces` 4.0.1 (Core);
  `Microsoft.Build.Locator` 1.11.2 and `Microsoft.CodeAnalysis.Workspaces.MSBuild` 5.12.0 (CLI and tests);
  `Microsoft.Build.Framework` and `Microsoft.NET.StringTools` 18.7.1 with `ExcludeAssets="runtime" PrivateAssets="all"`.
  These two are already pulled in by Workspaces.MSBuild. MSBuildLocator requires the explicit references so that
  MSBuild is loaded from the installed SDK and not copied to the output.

### What was implemented

**Core analysis** (`src/CallTrail.Core/Analysis/`):

| File | Purpose |
|---|---|
| `CallTreeOptions` | `MaxDepth = 10`, `IncludeExternalCalls = true` |
| `CallTreeBuilder` | Public entry point `BuildAsync(Solution, IMethodSymbol, CallTreeOptions, CancellationToken)`. Builds the tree depth first and honors cancellation. |
| `InvocationCollector` | Finds the calls in a method body using Roslyn's `IOperation` tree, sorted by call-site position. Results are cached per build. |
| `CallSite` | Internal record for one call found in a method body. |
| `SymbolClassifier` | In source or external; stable keys (documentation IDs); dispatch kind; declaration locations. |
| `SymbolNames` | Short, C#-style display names, such as `Cache<string, Node>.Get(string)`. |
| `MethodLocator` | Public `FindAsync(Solution, "Ns.Type.Method[(params)]")`. Lists the candidates when a name is ambiguous. |
| `MethodLookupException` | Thrown when the name is not found or is ambiguous, with a message the user can act on. |

What the analysis does:

- **Collected:** method calls, object creation, constructor initializers (`: base(...)`), and property or indexer
  accessors that have a body in source. Auto-properties and framework properties are not shown. The compiler's
  implicit `base()` call (for example `object.Object()`) is not shown, because it is not in the code.
- **Lambdas:** calls inside them are listed under the method that declares the lambda.
- **Local functions:** each gets its own node and is expanded where it is called.
- **External calls** (BCL/NuGet): leaves marked `External`, with no location. They can be left out with
  `IncludeExternalCalls = false`.
- **Termination:** recursion, direct or indirect, is marked `Recursive` and not expanded. At `MaxDepth`, a method
  that makes calls is marked `DepthLimitReached`.
- **Determinism:** children are sorted by file, line, column and name. Node IDs are Roslyn documentation IDs, such as
  `M:SimpleCalls.OrderController.Get(System.Int32)`.
- **Done earlier than the plan:**
  - Each call already gets the right `CallKind` (Interface, Virtual or Delegate). A call on `base.`, or on a sealed
    member or type, counts as `Direct`.
  - Delegate calls, `dynamic` calls and calls Roslyn cannot resolve are edges with no targets.
  - **Until Step 4**, an interface or virtual call shows the declared member as its only target, not all the
    implementations.

**Fixture** (`tests/Fixtures/`, kept out of `CallTrail.slnx`):

- `Fixtures.sln` with the `SimpleCalls` project (net10.0). It has its own `Directory.Build.props` and
  `Directory.Packages.props`, so the repo's build settings don't apply to it.
- Cases:
  - chain with branches, static calls and BCL calls (`OrderController.Get`)
  - constructor and a property with a body (`Order`)
  - lambda and local function (`Pipeline.Run`)
  - direct and mutual recursion (`Recursion`)
  - deep chain for the depth limit (`Levels`)
  - interface, delegate and `dynamic` calls (`Dispatcher`)
  - overloads (`Overloads`)
- The fixture builds with no errors or warnings.

**Tests** (`tests/CallTrail.Core.Tests/`):

- `FixtureWorkspace` loads the fixture solution through `MSBuildWorkspace` once, shared by an xUnit collection
  fixture. If any project fails to load, the tests fail.
- The test project restores the fixtures before each build, because `MSBuildWorkspace` does not restore.
- `CallTreeBuilderTests` (16 test methods, 6 of them text snapshots) cover:
  - the snapshots: direct calls, no external calls, lambda and local function, both kinds of recursion, depth limit,
    and interface/delegate calls
  - depth limit 0
  - dynamic calls
  - declaration and call-site locations
  - external nodes
  - stable IDs
  - determinism
  - cancellation
  - negative depth
- `MethodLocatorTests` (5 test methods): full name, ambiguous overloads, picking an overload by parameter types,
  unknown names, and an unbalanced parameter list.

**Dev CLI** (`src/CallTrail.Cli/`, net10.0, assembly name `calltrail`, added to `CallTrail.slnx`):

```
dotnet run --project src/CallTrail.Cli -- tree --solution <sln|slnx|csproj> --method <Ns.Type.Method[(params)]>
    [--format text|mermaid] [--max-depth <n>] [--no-external]
```

- `CliArguments`: arguments are parsed by hand, as the plan says.
- `WorkspaceLoader`: opens a solution or a single project and writes workspace diagnostics to stderr.
- `Program`: registers MSBuild before using Roslyn's MSBuild workspace, supports Ctrl+C, and writes errors to
  stderr. Exit codes: 0 success, 1 not found, 2 invalid arguments, 130 cancelled.

### Verification

- `dotnet build` (Core, CLI, tests): **succeeds**, with warnings treated as errors.
- `dotnet test`: **43 passed, 0 failed.** Breakdown:
  - 18 from Step 1
  - 16 in `CallTreeBuilderTests`
  - 9 in `MethodLocatorTests` (its 5 test methods, with each theory row counted separately)
- Seven text snapshots were reviewed and accepted, in `tests/CallTrail.Core.Tests/Analysis/Snapshots/`. The main
  one, `OrderController.Get`:

  ```
  OrderController.Get(int)
  ├── OrderService.Load(int)
  │   ├── Audit.Write(string)
  │   │   └── Console.WriteLine(string) [external]
  │   ├── OrderRepository.Find(int)
  │   │   ├── Order.Order(int, int)
  │   │   └── Math.Max(int, int) [external]
  │   └── OrderService.Validate(Order)
  │       ├── Order.IsLarge.get
  │       │   └── Order.Threshold()
  │       └── Audit.Write(string)
  │           └── Console.WriteLine(string) [external]
  ├── Audit.Write(string)
  │   └── Console.WriteLine(string) [external]
  └── OrderController.Format(Order)
      └── Order.Describe()
          └── Order.IsLarge.get
              └── Order.Threshold()
  ```

- The dev CLI was run against `tests/Fixtures/Fixtures.sln`:
  - text output: correct
  - Mermaid output: correct
  - an ambiguous overload: lists the candidates, exit code 1
  - `--max-depth 1 --no-external`: correct
  - missing arguments: shows the usage, exit code 2

### What is left

- **Not tested:** an explicit `: base(...)` / `: this(...)` call is shown, but the fixture has no case for it yet.
  It should be added when inheritance is added to the fixtures in Step 4.

See [ImplementationCorrections.md](ImplementationCorrections.md) for mistakes made along the way and how they were fixed.

### Known limits (planned for later steps)

- Interface and virtual calls do not list their implementations yet (Step 4).
- Calls that are not visible in the method body are not shown: user-defined operators and conversions,
  `foreach`/`using` pattern calls, and field initializers run by constructors.
- The same method called from several places is analyzed once, but its subtree is rebuilt for every call site.
  Large solutions may need memoization later.

### Suggested follow-ups to the plan

- The "Context" section of `ImplementationPlan.md` still describes the repo as greenfield.
- Step 3 in the plan says to create the project from the Community Toolkit template and doesn't mention which
  Visual Studio builds it. It should say that the project was written by hand and is built with Visual Studio 18.

---

## Step 3: Visual Studio extension MVP (Milestone 2)

### Decisions made with the user

- **New packages (approved), in `CallTrail.Vsix` only:**
  - `Microsoft.VisualStudio.SDK` **17.0.32112.339** and `Microsoft.VisualStudio.LanguageServices` **4.0.1**, both
    with `ExcludeAssets="runtime"`. They are compile-time only; Visual Studio supplies them.
  - `Community.VisualStudio.Toolkit.17` **17.0.551**, the only package bundled into the `.vsix`.
  - `Microsoft.VSSDK.BuildTools` **17.14.2094**, build-time only. It builds the `.vsix`.
  - The 17.0 versions keep the extension loadable in Visual Studio 2022 17.0.
- **Project format (open decision 3):** non-SDK-style, the format the Community Toolkit template creates. No
  Visual Studio installation on this machine has the "Visual Studio extension development" workload, so the
  template could not be run. The project file was written by hand in that format.

### What was implemented

**Core additions** (so the extension holds no logic of its own; CLAUDE.md: "keep logic out of the extension"):

| File | Purpose |
|---|---|
| `Analysis/EnclosingMethodFinder` | Public `FindAsync(Document, position, CancellationToken)`. Finds the innermost method, constructor, accessor, operator or local function at a position. Inside a lambda it gives the method that declares the lambda. Returns `null` outside a method (for example on a field). |
| `Rendering/CallTreeOutline` | Turns a `CallTree` into `OutlineRow`s for a tree view, with the same structure and wording as `TextRenderer`. Row kinds: `Method`, `Dispatch` (interface/virtual/delegate/unresolved call, with the candidates below it) and `NoTarget`. `NavigationTarget` is the declaration when it is in source, otherwise the call site. |

**Extension** (`src/CallTrail.Vsix/`, net48, non-SDK-style, added to `CallTrail.slnx`):

| File | Purpose |
|---|---|
| `CallTrailPackage` | `ToolkitPackage` with background load. Registers the tool window and the command. |
| `VSCommandTable.vsct` / `.cs` | **Show Call Tree** in the code editor context menu (`IDM_VS_CTXT_CODEWIN`), with the `CallHierarchy` icon. |
| `Commands/ShowCallTreeCommand` | Gets the caret position on the UI thread, switches to a background thread, finds the method through `SymbolAtCaretService`, runs `CallTreeBuilder.BuildAsync` and shows the result. A new run cancels the previous one. |
| `Services/SymbolAtCaretService` | Gets the Roslyn `Document` from `VisualStudioWorkspace` (unsaved changes included) and calls `EnclosingMethodFinder`. |
| `Services/NavigationService` | Opens the file and moves the caret to the line and column. |
| `Services/OutputPaneLogger` | Writes errors in full to a "CallTrail" output pane. |
| `ToolWindows/CallTreeToolWindow` + `CallTreeControl.xaml` | A `TreeView` and a status line for "loading", "no method at caret" and error messages. Double-click or Enter on a row opens the code. |
| `ViewModels/*` | `CallTreeViewModel`, `CallNodeViewModel` (wraps an `OutlineRow`) and `ObservableObject`. |
| `source.extension.vsixmanifest` | Version 0.1.0, Visual Studio `[17.0,19.0)` on amd64. Publisher, icon, license and tags are left for Step 6. |

**Build setup:**

- Visual Studio supplies Roslyn, `System.Collections.Immutable` and its own SDK assemblies. A target
  (`ExcludeVisualStudioProvidedAssemblies`) removes every NuGet assembly except the Toolkit from the output and the
  `.vsix`, so no second copy is loaded next to Visual Studio's.
- `dotnet build` / `dotnet test` cannot build a `.vsix`. With the .NET SDK's MSBuild the project imports
  `SkipWithDotnetSdk.targets`, which replaces `Build`, `Rebuild` and `VSTest` with a message. The rest of the
  solution still builds and tests with `dotnet`.
- The extension is built with **Visual Studio 18 (2026)'s MSBuild**, not Visual Studio 2022's: `global.json` pins
  the .NET 10 SDK, which needs MSBuild 18. The built extension still targets Visual Studio 2022 17.0 and later.

**Tests** (`tests/CallTrail.Core.Tests/`), 17 new test cases:

- `EnclosingMethodFinderTests`: method body, method signature, constructor, property getter, a method that uses a
  property, a lambda (gives the outer method), a local function, two positions outside a method (field, namespace),
  and a position past the end of the file.
- `CallTreeOutlineTests`: 4 snapshots (`Outline.DirectCallsWithBranches`, `Outline.Dispatch`, `Outline.Flags`,
  `Outline.Endpoint`) in `Rendering/Snapshots/`, plus where the root and an external method navigate to, and a
  `null` tree.

### Verification

- `dotnet build` (whole solution): **succeeds**, with warnings treated as errors. `CallTrail.Vsix` is skipped with
  a message.
- `dotnet test`: **60 passed, 0 failed** (43 from Steps 0–2, 17 new). Re-run on `feature/vsix-mvp` when this file
  was updated.
- The four outline snapshots were reviewed and accepted.
- `CallTrail.Vsix` builds into `CallTrail.Vsix.vsix` with Visual Studio 18's MSBuild. Its only warning is a
  version conflict for `Nerdbank.Streams`, which comes from the Visual Studio SDK and is not shipped.
- **Contents of the `.vsix`** (the check the plan requires), opened as a zip: only `CallTrail.Vsix.dll`,
  `CallTrail.Core.dll` and the Toolkit. **No `Microsoft.CodeAnalysis*.dll`**, no Visual Studio SDK assemblies.
- The generated `.pkgdef` registers the package, the menu and the tool window, and allows background loading.

### What is left

- **Manual test in the experimental instance: passed.** You ran it in Visual Studio 2026 (version 18) against
  `tests/Fixtures/Fixtures.sln` and reported that it works well. Details of the UI may be changed later.
  The test steps were:
  1. Open `CallTrail.slnx` in Visual Studio 2026, set `CallTrail.Vsix` as the startup project and press F5.
  2. In the experimental instance, open `tests/Fixtures/Fixtures.sln`.
  3. Right-click inside `OrderController.Get` → **Show Call Tree** and compare with the Step 2 snapshot above.
  4. Double-click rows (and press Enter) and check that the editor goes to the right line.
  5. Edit `Get` without saving, run the command again and check that the tree changes.
  6. Right-click on a field and check that a message is shown, not an error.
- Nothing else is left for Step 3.

### Known limits

- The extension installs only on amd64. arm64 is added with the rest of the manifest in Step 6.
- The tree view has no icons or tooltips per `CallKind` or flag yet; they show as text markers, as in
  `TextRenderer`. Icons are planned for Step 4.
- Building the extension needs Visual Studio 18. Visual Studio 2022 cannot build the solution because of the
  .NET 10 SDK in `global.json`.

---

## Step 4: Interfaces, virtual calls, icons and tooltips (Milestone 3)

This replaces the Step 2 and 3 limits about missing implementations, the untested `: base(...)` / `: this(...)`
calls, and the missing icons and tooltips. Recursion, the depth limit and delegate calls were already done in Step 2.
No packages were added.

### What was implemented

| File | Purpose |
|---|---|
| `Analysis/CallTargetResolver` (Core) | Finds the methods a call may run, with Roslyn's `SymbolFinder`. Sorted by name and cached per build. |
| `Analysis/TypeCompatibility` (Core) | Rules out targets that cannot run. When in doubt, the target is kept. |
| `Rendering/CallTreeOutline`, `RenderText` (Core) | Rows now have a `CallKind` and an `Explanation` in full sentences. |
| `ViewModels/RowIcons`, `CallTreeControl.xaml` (extension) | An icon per call kind and flag. The tooltip shows the explanation and the location. |

How targets are chosen:

- **Interface calls:** all implementations in the solution, including explicit ones, overrides of them, and the
  interface's own default implementation.
- **Virtual calls:** the member the receiver's type has, plus the overrides in types derived from it. A call on a
  `Circle` does not list `Square`'s override.
- **Generics:** a call on `IHandler<OrderCreated>` does not list a handler for `OrderDeleted`. An open generic
  implementation is kept.
- **Abstract members** are never targets, since they have no code.
- **Framework interfaces and virtual members:** only implementations in the solution are listed. Such calls are shown
  with `IncludeExternalCalls = false` too, if the solution has an implementation.
- **Interface and virtual properties** are shown when at least one implementation has a getter or setter with code.

### Verification

- `dotnet test`: **80 passed, 0 failed** (60 from Steps 0–3, 20 new). New fixture project: `tests/Fixtures/WebApiSample`.
- 16 new snapshots were reviewed. `SimpleCalls.Dispatcher.Send.txt` changed on purpose: an interface without
  implementations now says so, instead of showing the interface member as its own target.
- `CallTrail.Vsix` builds with Visual Studio 18's MSBuild, and the `.vsix` contains no Roslyn or Visual Studio assemblies.

### What is left

- **Manual test in the experimental instance: passed**, as reported by you. The test steps, in `tests/Fixtures/Fixtures.sln`, were:
  1. `OrderService.Get` in `WebApiSample` lists three repositories, and the caching one is marked recursive inside itself.
  2. `OrderService.Sum` and `PriceRule.Apply` show the delegate and virtual icons.
  3. The tooltips explain the markers.
  4. The icons are readable in both the light and the dark theme.
- Nothing else is left for Step 4.

### Known limits

- Every call site gets its own copy of the subtree, so interfaces with many implementations can make trees very large.
  This matters more now than in Step 2. Not measured on a large solution yet.
- A generic base class whose inherited member implements the same interface with other type arguments in a derived
  class may be left out.

---

## Step 5: HTTP endpoints (Milestone 4)

No packages were added. Core matches ASP.NET types by name and does not reference ASP.NET.

### What was implemented

| File | Purpose |
|---|---|
| `Analysis/ControllerEndpointDetector` | Reads the HTTP methods and routes of a controller action from its attributes. |
| `Analysis/MinimalApiDetector` | Reads `MapGet`, `MapPost`, `MapPut`, `MapDelete`, `MapPatch`, `MapMethods` and `Map` calls: route, `MapGroup` prefixes and handler. |
| `Analysis/StartPointFinder` | For a caret position: the minimal API handler if the caret is on a `Map…` call, otherwise the enclosing method. |
| `Analysis/EndpointLocator` | Finds all endpoints in a solution, or one by text such as `GET /api/orders/{id}`. |
| `Analysis/StartPoint`, `RouteText` | The method with its endpoints; joining and comparing routes. |

- **Controllers:** classes that derive from `ControllerBase` or have `[ApiController]`. Supported: several routes and HTTP
  methods, `[AcceptVerbs]`, `[controller]`/`[action]`/`[area]`, a leading `/`, and routes inherited from a base class.
- **Minimal APIs:** the handler can be a method or a lambda. A lambda is shown as `OrderEndpoints.lambda(int)`.
- **Several endpoints:** `CallTree.Endpoint` became `CallTree.Endpoints`, since one action can have several.
- **Any HTTP method** is shown as `ANY`. A route part that is not known at compile time is shown as `<expression>`.
- **Extension:** the caret can be on a `Map…` call, also in top-level statements. The menu and window are unchanged.
- **CLI:** `--endpoint "GET /api/orders/{id}"` instead of `--method`. An unknown endpoint lists the ones that exist.

### Verification

- `dotnet test`: **104 passed, 0 failed** (80 from Steps 0–4, 24 new).
- `CallTrail.Vsix` builds, and the `.vsix` contains no Roslyn or Visual Studio assemblies.
- The CLI was run with controller, minimal API, unknown and invalid endpoints.

### What is left

- **Manual test in the experimental instance: passed**, as reported by you. The test steps, in `tests/Fixtures/Fixtures.sln`,
  project `WebApiSample`, were:
  1. `OrdersController.Get`: the root shows `GET /api/Orders/{id:int}`.
  2. `Program.cs`, on `app.MapGet("/health", …)`: the tree starts at the lambda.
  3. `OrderEndpoints.cs`, on `group.MapGet("/{id:int}", GetOrder)`: the root is `GetOrder`, with the group's route.
  4. `Program.cs`, on `app.Run()`: a message is shown, not an error.
- Nothing else is left for Step 5.

### Known limits

- Conventional routes (`MapControllerRoute`) are not shown, since they depend on the app's configuration.
- Show Call Tree on a minimal API handler method itself does not show the route; start from the `Map…` call.
- A minimal API whose handler is a variable is not found. The enclosing method is used instead.
- A prefix is not known when the group is passed to another method as `IEndpointRouteBuilder`, so it is left out.
- Actions that a controller inherits without overriding them are not listed for the derived controller.
