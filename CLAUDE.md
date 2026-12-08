# CLAUDE.md

## Project

**CallTrail** — a tool that takes a method in a .NET solution (typically an HTTP endpoint) and
produces its complete outgoing call tree: which methods it calls, which those call, and so on,
including branches.

**Problem it solves:** When reading unfamiliar code you follow a call chain with F12, lose track
of branches you meant to come back to, and have to start over. Visual Studio Professional only
offers a manual, text-based Call Hierarchy; visual call graphs (Code Map) require Enterprise.
AI assistants can trace call chains, but they read text and may miss or invent edges, cost
tokens, and are often not allowed on client code.

**Who it is for:** .NET developers and consultants onboarding to unfamiliar codebases.

**What makes it different from asking an AI:** the tree comes from the compiler's semantic model
(Roslyn), so every edge is real. It is fast, free, works offline, and never sends code anywhere.

## Delivery

- **CLI**, distributed as a `dotnet tool` on NuGet: `dotnet tool install -g CallTrail`.
- **MCP server** (later milestone), so AI agents can request exact call trees instead of
  searching text.

## Tech stack

- **C# / .NET 10** — the tool analyzes .NET code, and Roslyn is a .NET library.
- **Roslyn** (`Microsoft.CodeAnalysis.CSharp.Workspaces`, `Microsoft.CodeAnalysis.Workspaces.MSBuild`)
  — semantic analysis: resolves which symbol each invocation actually targets.
- **Microsoft.Build.Locator** — finds the installed MSBuild so solutions can be loaded.
- **System.CommandLine** — CLI parsing.
- **ModelContextProtocol** (official C# SDK) — MCP server, later milestone.
- **xUnit** — tests.

## Architecture

```
CallTrail.Cli ─┐
               ├──> CallTrail.Core  (analysis + model + rendering, no I/O)
CallTrail.Mcp ─┘          ▲
                          │
               CallTrail.Loading  (MSBuild/Roslyn workspace loading: the only I/O layer)
```

- **Core is pure.** `CallTrail.Core` takes a Roslyn `Compilation`/`Solution` and returns an
  immutable `CallTree`. It never reads files, writes files, or touches the console.
- **All I/O lives in `CallTrail.Loading` and the hosts** (CLI, MCP). Hosts are thin: parse input,
  call Loading, call Core, render, write output.
- **One model, many renderers.** Analysis produces a `CallTree`; Mermaid, JSON and plain-text tree
  output are separate renderers over that model. Renderers never re-analyze code.
- **Deterministic output.** Same input gives byte-identical output (sorted children, stable IDs),
  so output can be diffed and snapshot-tested.
- **Be explicit about uncertainty.** Calls through interfaces, virtual methods and delegates are
  marked as such. For interface calls, list all implementations found in the solution as
  possible targets — never guess a single one.
- **Always terminate.** Detect cycles (mark the node as recursive, don't expand it) and respect a
  max depth (default 10).
- **Framework calls are leaves.** Calls into BCL/NuGet assemblies are shown (optionally) but never
  expanded. Only source in the solution is traversed.
- Functions do one thing. No global or static mutable state; pass configuration as arguments.
- No exceptions swallowed. Errors loading a project are reported to the user with the project name.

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
- Renderers are snapshot-tested (expected Mermaid/JSON stored as files).

## Rules for the agent

- Do not add, remove or swap NuGet dependencies without asking.
- Do not change CLI command names, flags or output formats without asking — users script against them.
- **No AI or network calls in this tool.** It must work fully offline and never send source code anywhere.
  (AI-generated summaries may be discussed later as an opt-in feature; do not build them unasked.)
- Do not put I/O in `CallTrail.Core`.
- Do not start on the MCP server or a Visual Studio extension before the CLI milestone is done.
- Never commit directly to `main`. Work in feature branches.
- Do not modify files in `tests/Fixtures/` to make a test pass; fix the analyzer instead.

## Milestones

1. **MVP:** `calltrail tree --solution X.sln --method Namespace.Type.Method` → Mermaid to stdout.
   Direct, static calls only.
2. Interfaces, virtual calls, cycles, depth limit; JSON and text output.
3. Start from an HTTP endpoint (`--route "GET /api/orders/{id}"`) for controllers and minimal APIs.
4. Publish as `dotnet tool` on NuGet; README with examples.
5. MCP server exposing `get_call_tree`.
6. (Stretch) Interactive HTML output with collapsible nodes and "visited" marks.

## Project structure

```
/
├── CLAUDE.md
├── CallTrail.slnx
├── src/
│   ├── CallTrail.Core/        # Analysis, model, renderers (no I/O)
│   ├── CallTrail.Loading/     # MSBuildWorkspace loading
│   ├── CallTrail.Cli/         # dotnet tool entry point
│   └── CallTrail.Mcp/         # MCP server (milestone 5)
└── tests/
    ├── CallTrail.Core.Tests/
    └── Fixtures/              # Small sample solutions used by tests
```

## Commands

```
dotnet build
dotnet test
dotnet run --project src/CallTrail.Cli -- tree --solution path/to/App.sln --method App.Controllers.OrdersController.Get
```
