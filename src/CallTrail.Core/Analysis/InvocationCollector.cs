using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Finds the calls a method makes, in source order. Results are cached per method, so create one
/// collector per tree build: a collector must not outlive the <see cref="Solution"/> it reads.
/// </summary>
/// <remarks>
/// Collected: method calls (including delegate and dynamic invocations), object creation,
/// constructor initializers, and property or indexer accessors that have a body in source. Accessors of
/// interface and virtual properties in source are collected even without a body, since an implementation
/// may have one; the caller decides once the targets are known.
/// Calls inside lambdas belong to the method that declares the lambda. Calls inside a local function
/// belong to the local function, which becomes its own node when it is called.
/// A lambda is analyzed itself when it is the root of the tree (a minimal API handler).
/// </remarks>
internal sealed class InvocationCollector
{
    private readonly Solution _solution;
    private readonly Dictionary<string, ImmutableArray<CallSite>> _cache = new(StringComparer.Ordinal);

    public InvocationCollector(Solution solution)
    {
        _solution = solution;
    }

    /// <summary>The calls made by <paramref name="definition"/>, sorted by call-site position.</summary>
    public async Task<ImmutableArray<CallSite>> CollectAsync(IMethodSymbol definition, CancellationToken cancellationToken)
    {
        var key = SymbolClassifier.Key(definition);
        if (_cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var calls = new List<CallSite>();
        foreach (var reference in definition.DeclaringSyntaxReferences)
        {
            var syntax = await reference.GetSyntaxAsync(cancellationToken).ConfigureAwait(false);
            if (!HasBody(syntax))
            {
                continue;
            }

            var semanticModel = await GetSemanticModelAsync(definition, reference.SyntaxTree, cancellationToken)
                .ConfigureAwait(false);
            var operation = semanticModel.GetOperation(syntax, cancellationToken)
                ?? throw new InvalidOperationException(
                    $"Roslyn returned no operation for the body of {SymbolNames.FullName(definition)} "
                    + $"in '{reference.SyntaxTree.FilePath}'.");

            var walker = new CallSiteWalker(calls);
            walker.VisitBody(operation);
        }

        var sorted = calls
            .OrderBy(c => c.Location.FilePath, StringComparer.Ordinal)
            .ThenBy(c => c.Location.Line)
            .ThenBy(c => c.Location.Column)
            .ThenBy(c => c.CalledMember, StringComparer.Ordinal)
            .ToImmutableArray();
        _cache[key] = sorted;
        return sorted;
    }

    /// <summary>
    /// Whether the method has code in source. Auto-properties and accessors outside the solution do not,
    /// and are not worth a node.
    /// </summary>
    public static bool HasSourceBody(IMethodSymbol method) =>
        method.OriginalDefinition.DeclaringSyntaxReferences.Any(r => HasBody(r.GetSyntax()));

    private static bool HasBody(SyntaxNode syntax) => syntax switch
    {
        BaseMethodDeclarationSyntax method => method.Body is not null || method.ExpressionBody is not null,
        AccessorDeclarationSyntax accessor => accessor.Body is not null || accessor.ExpressionBody is not null,
        LocalFunctionStatementSyntax local => local.Body is not null || local.ExpressionBody is not null,
        ArrowExpressionClauseSyntax => true,
        AnonymousFunctionExpressionSyntax => true,
        _ => false,
    };

    private async Task<SemanticModel> GetSemanticModelAsync(
        IMethodSymbol definition,
        SyntaxTree tree,
        CancellationToken cancellationToken)
    {
        var document = _solution.GetDocument(tree);
        if (document is not null)
        {
            var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (model is not null)
            {
                return model;
            }
        }

        // Source-generated files have no Document, but they are part of their project's compilation.
        var project = _solution.GetProject(definition.ContainingAssembly, cancellationToken);
        var compilation = project is null
            ? null
            : await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
        if (compilation is null || !compilation.ContainsSyntaxTree(tree))
        {
            throw new InvalidOperationException(
                $"Cannot find the project that contains '{tree.FilePath}', "
                + $"which declares {SymbolNames.FullName(definition)}.");
        }

        return compilation.GetSemanticModel(tree);
    }

    private sealed class CallSiteWalker : OperationWalker
    {
        private static readonly Regex _whitespace = new(@"\s+");
        private readonly List<CallSite> _calls;

        public CallSiteWalker(List<CallSite> calls)
        {
            _calls = calls;
        }

        /// <summary>Walks a method body. A local function's own body is walked here, unlike nested ones.</summary>
        public void VisitBody(IOperation root)
        {
            if (root is ILocalFunctionOperation localFunction)
            {
                Visit(localFunction.Body);
                return;
            }

            Visit(root);
        }

        public override void VisitInvocation(IInvocationOperation operation)
        {
            // The compiler adds an implicit base() call to every constructor without an initializer.
            // It is not in the code, so it is not shown; an explicit ": base(...)" is.
            var isImplicitConstructorCall = operation.IsImplicit && operation.TargetMethod.MethodKind == MethodKind.Constructor;
            if (!isImplicitConstructorCall)
            {
                Add(operation.TargetMethod, operation.Instance, operation.Syntax);
            }

            base.VisitInvocation(operation);
        }

        public override void VisitObjectCreation(IObjectCreationOperation operation)
        {
            if (operation.Constructor is { } constructor)
            {
                Add(constructor, instance: null, operation.Syntax);
            }
            else if (operation.Type is not { IsValueType: true })
            {
                AddUnresolved(operation.Syntax, operation.Syntax);
            }

            base.VisitObjectCreation(operation);
        }

        public override void VisitPropertyReference(IPropertyReferenceOperation operation)
        {
            foreach (var accessor in AccessorsUsed(operation))
            {
                var mayRunOther = SymbolClassifier.DispatchKind(accessor, operation.Instance) != CallKind.Direct;
                if (HasSourceBody(accessor) || (mayRunOther && SymbolClassifier.IsInSource(accessor)))
                {
                    Add(accessor, operation.Instance, operation.Syntax);
                }
            }

            base.VisitPropertyReference(operation);
        }

        public override void VisitDynamicInvocation(IDynamicInvocationOperation operation)
        {
            AddUnresolved(operation.Operation.Syntax, operation.Syntax);
            base.VisitDynamicInvocation(operation);
        }

        public override void VisitInvalid(IInvalidOperation operation)
        {
            if (operation.Syntax is InvocationExpressionSyntax invocation)
            {
                AddUnresolved(invocation.Expression, invocation);
            }

            base.VisitInvalid(operation);
        }

        public override void VisitLocalFunction(ILocalFunctionOperation operation)
        {
            // Not walked here: the local function is analyzed as its own node where it is called.
        }

        private void Add(IMethodSymbol target, IOperation? instance, SyntaxNode syntax)
        {
            var kind = SymbolClassifier.DispatchKind(target, instance);
            var display = SymbolClassifier.ForDisplay(target);
            _calls.Add(new CallSite(kind, target, SymbolNames.FullName(display), CallSiteLocation(syntax), instance?.Type as INamedTypeSymbol));
        }

        private void AddUnresolved(SyntaxNode calledExpression, SyntaxNode syntax)
        {
            var text = _whitespace.Replace(calledExpression.ToString(), " ");
            _calls.Add(new CallSite(CallKind.Direct, Target: null, text, CallSiteLocation(syntax)));
        }

        /// <summary>
        /// The getter for a read, the setter for an assignment, both for <c>+=</c>, <c>??=</c> and <c>++</c>.
        /// </summary>
        private static IEnumerable<IMethodSymbol> AccessorsUsed(IPropertyReferenceOperation operation)
        {
            var property = operation.Property;
            var parent = operation.Parent;
            var isWrite = parent is IAssignmentOperation assignment && assignment.Target == operation
                || parent is IIncrementOrDecrementOperation increment && increment.Target == operation;
            var isOnlyWrite = isWrite && parent is ISimpleAssignmentOperation;

            if (!isOnlyWrite && property.GetMethod is { } getter)
            {
                yield return getter;
            }

            if (isWrite && property.SetMethod is { } setter)
            {
                yield return setter;
            }
        }

        /// <summary>Points at the called name, such as <c>Load</c> in <c>_service.Load(id)</c>.</summary>
        private static SourceLocation CallSiteLocation(SyntaxNode syntax)
        {
            var node = syntax switch
            {
                InvocationExpressionSyntax invocation => NameOf(invocation.Expression),
                ObjectCreationExpressionSyntax creation => creation.Type,
                MemberAccessExpressionSyntax memberAccess => memberAccess.Name,
                _ => syntax,
            };
            return SymbolClassifier.ToSourceLocation(node.GetLocation());
        }

        private static SyntaxNode NameOf(ExpressionSyntax expression) => expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name,
            MemberBindingExpressionSyntax memberBinding => memberBinding.Name,
            _ => expression,
        };
    }
}
