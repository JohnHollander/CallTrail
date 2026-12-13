# CLAUDE.md

## Project

**CallTrail** — a Visual Studio extension that shows the complete outgoing call tree of a method
(typically an HTTP endpoint): which methods it calls, which those call, and so on, including
branches. Right-click a method → **Show Call Tree**, and the tree opens in a tool window where
every node can be clicked to jump to the code.

**Problem it solves:** When reading unfamiliar code you follow a call chain with F12, lose track
of branches you meant to come back to, and have to start over. Visual Studio Professional only
offers a manual, text-based Call Hierarchy; visual call graphs (Code Map) require Enterprise.
AI assistants can trace call chains, but they read text and may miss or invent edges, cost
tokens, and are often not allowed on client code.

**Who it is for:** .NET developers and consultants onboarding to unfamiliar codebases in Visual Studio.

**What makes it different from asking an AI:** the tree comes from the compiler's semantic model
(Roslyn), so every edge is real. It is fast, free, works offline, and never sends code anywhere.

## Delivery

- **Visual Studio extension (VSIX)** for Visual Studio 2022 (17.x) and later, published on the
  **Visual Studio Marketplace** and attached to GitHub Releases.
- A small **CLI** exists for development and testing only (run Core outside Visual Studio). It is
  not published.
- An MCP server for AI agents is a possible later step, not part of the current plan.

## Tech stack

- **C#**. Visual Studio runs in-process extensions on **.NET Framework 4.8**, so:
  - `CallTrail.Core` targets **netstandard2.0**, so it can be shared by the extension (net48),
    the dev CLI and the tests (.NET 10).
  - The extension project targets **net48**.
- **Visual Studio SDK** (`Microsoft.VisualStudio.SDK`, `Microsoft.VSSDK.BuildTools`) with
  **Community.VisualStudio.Toolkit** to reduce boilerplate: async package, commands, tool window.
- **WPF** for the tool window UI (tree view).
- **Roslyn**:
  - In the extension: `VisualStudioWorkspace`, the solution Visual Studio already has loaded,
    including unsaved changes. No separate solution loading.
  - In the dev CLI and tests: `MSBuildWorkspace` + `Microsoft.Build.Locator`.
  - `Microsoft.CodeAnalysis.*` packages are pinned to the version shipped with the lowest
    supported Visual Studio and must **not** be bundled into the VSIX (Visual Studio provides them).
- **xUnit** for tests.

## Architecture

```
CallTrail.Vsix  ─┐   (VS host: command, tool window, VisualStudioWorkspace)
                 ├──> CallTrail.Core  (analysis + model + rendering, no I/O, no VS references)
CallTrail.Cli   ─┘   (dev host: MSBuildWorkspace, prints the tree)
```

- **Core is pure.** `CallTrail.Core` takes a Roslyn `Solution` and a method symbol and returns an
  immutable `CallTree`. It never reads or writes files, touches the console, or references any
  Visual Studio assembly.
- **Hosts are thin.** The extension and the CLI get a `Solution`, find the starting method, call
  Core and display the result. All Visual Studio-specific code lives in `CallTrail.Vsix`.
- **Never block the UI thread.** Analysis runs on a background thread with cancellation. UI work
  is done on the main thread via `JoinableTaskFactory`, following the VS SDK threading rules.
- **One model, many renderers.** Analysis produces a `CallTree`; the WPF tree view, Mermaid and
  plain-text output are separate views of that model. Renderers never re-analyze code.
- **Deterministic output.** Same input gives the same tree (sorted children, stable IDs), so output
  can be snapshot-tested.
- **Be explicit about uncertainty.** Calls through interfaces, virtual methods and delegates are
  marked as such. For interface calls, list all implementations found in the solution as
  possible targets — never guess a single one.
- **Always terminate.** Detect cycles (mark the node as recursive, don't expand it) and respect a
  max depth (default 10).
- **Framework calls are leaves.** Calls into BCL/NuGet assemblies are shown (optionally) but never
  expanded. Only source in the solution is traversed.
- Functions do one thing. No global or static mutable state; pass configuration as arguments.
- No exceptions swallowed. Errors are shown to the user (tool window message or VS output pane)
  with enough context to act on.

## Code conventions

- Follow the default .NET conventions and the repo's `.editorconfig`.
- `Nullable` enabled and warnings treated as errors in all projects.
- Records for the model (`CallTree`, `CallNode`, `CallEdge`); immutable collections.
- Public API of Core has XML doc comments.

## Testing

- Tests are written together with the implementation, not after.
- Core is tested against small fixture solutions in `tests/Fixtures/` (e.g. a minimal Web API with
  a controller, services behind interfaces, recursion, and a lambda). Add a fixture case for every
  new kind of call that is supported.
- Renderers are snapshot-tested (expected output stored as files).
- The extension itself is tested manually in the Visual Studio **experimental instance** (F5 on
  `CallTrail.Vsix`). Keep logic out of the extension so that this manual part stays small.

## Rules for the agent

- Do not add, remove or swap NuGet dependencies without asking.
- Do not switch the extension model (VSSDK + Community Toolkit, in-process) without asking.
- Do not add Visual Studio references to `CallTrail.Core`.
- Do not change command names, menu placement or the tool window's behavior without asking — users
  rely on them.
- **No AI or network calls in this tool.** It must work fully offline and never send source code anywhere.
  (AI-generated summaries may be discussed later as an opt-in feature; do not build them unasked.)
- Never commit directly to `main`. Work in feature branches.
- Do not modify files in `tests/Fixtures/` to make a test pass; fix the analyzer instead.

## Milestones

1. **Core MVP:** given a method, build the tree of direct, static calls. Tested with fixtures,
   runnable through the dev CLI (text/Mermaid output).
2. **Extension MVP:** right-click a method → **Show Call Tree** → tree in a tool window. Click a
   node to navigate to the code.
3. Interfaces, virtual calls, cycles, depth limit, shown clearly in the tree.
4. Start from an HTTP endpoint: controllers and minimal APIs, with the route shown on the root node.
5. **Publish:** VS Marketplace listing, GitHub Release with the VSIX, README with screenshots.
6. (Stretch) "Visited" marks on nodes while you navigate, and **Copy as Mermaid**.

## Project structure

```
/
├── CLAUDE.md
├── CallTrail.slnx
├── src/
│   ├── CallTrail.Core/        # Analysis, model, renderers (netstandard2.0, no I/O, no VS refs)
│   ├── CallTrail.Vsix/        # Visual Studio extension (net48)
│   └── CallTrail.Cli/         # Dev/test host using MSBuildWorkspace (not published)
└── tests/
    ├── CallTrail.Core.Tests/
    └── Fixtures/              # Small sample solutions used by tests
```

## Commands

```
dotnet build src/CallTrail.Core
dotnet test
dotnet run --project src/CallTrail.Cli -- tree --solution path/to/App.sln --method App.Controllers.OrdersController.Get
```

The extension (`CallTrail.Vsix`) is built and debugged from Visual Studio: set it as the startup
project and press F5 to launch the experimental instance.
