using System.Linq;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Analysis;

/// <summary>
/// How symbols are named in a call tree: short, C#-style and stable between runs.
/// </summary>
internal static class SymbolNames
{
    private static readonly SymbolDisplayFormat _typeFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    private static readonly SymbolDisplayFormat _qualifiedTypeFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    private static readonly SymbolDisplayFormat _methodFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        memberOptions: SymbolDisplayMemberOptions.IncludeParameters,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeParamsRefOut,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    /// <summary>The containing type, such as <c>Cache&lt;string, Node&gt;</c>.</summary>
    public static string TypeName(IMethodSymbol method) =>
        method.ContainingType?.ToDisplayString(_typeFormat) ?? string.Empty;

    /// <summary>
    /// The method with parameter types, such as <c>Get(string)</c>, or <c>lambda(string)</c> for a lambda.
    /// </summary>
    public static string MethodName(IMethodSymbol method) => method.MethodKind == MethodKind.AnonymousFunction
        ? "lambda(" + ParameterList(method) + ")"
        : method.ToDisplayString(_methodFormat);

    /// <summary>Type and method together, such as <c>Cache&lt;string, Node&gt;.Get(string)</c>.</summary>
    public static string FullName(IMethodSymbol method) => TypeName(method) + "." + MethodName(method);

    /// <summary>The type with its namespace, such as <c>App.Services.OrderService</c>.</summary>
    public static string QualifiedTypeName(INamedTypeSymbol type) => type.ToDisplayString(_qualifiedTypeFormat);

    /// <summary>The parameter types, such as <c>int, string</c>.</summary>
    public static string ParameterList(IMethodSymbol method) =>
        string.Join(", ", method.Parameters.Select(p => p.Type.ToDisplayString(_typeFormat)));
}
