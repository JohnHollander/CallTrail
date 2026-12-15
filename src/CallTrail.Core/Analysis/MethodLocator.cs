using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Finds a method in a solution's source by its fully qualified name.
/// </summary>
public static class MethodLocator
{
    /// <summary>
    /// Finds the method named <paramref name="name"/> among the C# source of <paramref name="solution"/>.
    /// </summary>
    /// <param name="solution">The solution to search.</param>
    /// <param name="name">
    /// Namespace, type and method, such as <c>App.Controllers.OrdersController.Get</c>. Nested types are
    /// separated by dots and generic types include their type parameters (<c>App.Cache&lt;T&gt;.Get</c>).
    /// Add parameter types to pick an overload: <c>App.Controllers.OrdersController.Get(int)</c>.
    /// </param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The one matching method.</returns>
    /// <exception cref="MethodLookupException">No method, or more than one, matches the name.</exception>
    public static async Task<IMethodSymbol> FindAsync(
        Solution solution,
        string name,
        CancellationToken cancellationToken = default)
    {
        if (solution is null)
        {
            throw new ArgumentNullException(nameof(solution));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A method name is required.", nameof(name));
        }

        var query = MethodQuery.Parse(name);
        var matches = new SortedDictionary<string, IMethodSymbol>(StringComparer.Ordinal);
        foreach (var project in solution.Projects.Where(p => p.Language == LanguageNames.CSharp))
        {
            var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            if (compilation is null)
            {
                continue;
            }

            foreach (var method in SourceMethods(compilation.Assembly.GlobalNamespace).Where(query.Matches))
            {
                var key = SymbolClassifier.Key(SymbolClassifier.Definition(method));
                if (!matches.ContainsKey(key))
                {
                    matches.Add(key, method);
                }
            }
        }

        return matches.Count switch
        {
            1 => matches.Values.Single(),
            0 => throw new MethodLookupException(
                $"No method '{name}' was found in the C# source of the solution. "
                + "Use the full name: namespace, type and method, such as App.Controllers.OrdersController.Get."),
            _ => throw new MethodLookupException(
                $"'{name}' matches {matches.Count} methods. Add the parameter types to pick one:\n"
                + string.Join("\n", matches.Values.Select(m => "  " + QualifiedName(m) + "(" + SymbolNames.ParameterList(m) + ")"))),
        };
    }

    /// <summary>All ordinary methods declared in source in the namespace and the namespaces in it.</summary>
    internal static IEnumerable<IMethodSymbol> SourceMethods(INamespaceSymbol ns)
    {
        foreach (var type in ns.GetTypeMembers().SelectMany(AllTypes))
        {
            foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
            {
                if (method.MethodKind == MethodKind.Ordinary && SymbolClassifier.IsInSource(method))
                {
                    yield return method;
                }
            }
        }

        foreach (var nested in ns.GetNamespaceMembers().SelectMany(SourceMethods))
        {
            yield return nested;
        }
    }

    private static IEnumerable<INamedTypeSymbol> AllTypes(INamedTypeSymbol type) =>
        new[] { type }.Concat(type.GetTypeMembers().SelectMany(AllTypes));

    private static string QualifiedName(IMethodSymbol method) =>
        SymbolNames.QualifiedTypeName(method.ContainingType) + "." + method.Name;

    /// <summary>A parsed method name: the qualified name and, optionally, the parameter types.</summary>
    private sealed class MethodQuery
    {
        private readonly string _qualifiedName;
        private readonly string? _parameters;

        private MethodQuery(string qualifiedName, string? parameters)
        {
            _qualifiedName = qualifiedName;
            _parameters = parameters;
        }

        public static MethodQuery Parse(string name)
        {
            var trimmed = name.Trim();
            var open = trimmed.IndexOf('(');
            if (open < 0)
            {
                return new MethodQuery(trimmed, parameters: null);
            }

            if (!trimmed.EndsWith(")", StringComparison.Ordinal))
            {
                throw new MethodLookupException($"'{name}' has an opening '(' but does not end with ')'.");
            }

            var parameters = trimmed.Substring(open + 1, trimmed.Length - open - 2);
            return new MethodQuery(trimmed.Substring(0, open).Trim(), RemoveWhitespace(parameters));
        }

        public bool Matches(IMethodSymbol method) =>
            string.Equals(QualifiedName(method), _qualifiedName, StringComparison.Ordinal)
            && (_parameters is null
                || string.Equals(RemoveWhitespace(SymbolNames.ParameterList(method)), _parameters, StringComparison.Ordinal));

        private static string RemoveWhitespace(string text) =>
            new(text.Where(c => !char.IsWhiteSpace(c)).ToArray());
    }
}
