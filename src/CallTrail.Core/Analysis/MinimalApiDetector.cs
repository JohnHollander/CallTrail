using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Reads minimal API endpoints, such as <c>app.MapGet("/orders/{id}", handler)</c>. Methods are matched by name,
/// so Core needs no reference to ASP.NET.
/// </summary>
/// <remarks>
/// Prefixes from <c>MapGroup</c> are followed through local variables. Parts that are not known at compile time
/// are shown as the expression in angle brackets. An <c>IEndpointRouteBuilder</c> that is passed in is assumed to
/// have no prefix.
/// </remarks>
internal static class MinimalApiDetector
{
    private const string Extensions = "Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions";
    private const string GroupBuilder = "Microsoft.AspNetCore.Routing.RouteGroupBuilder";

    private static readonly ImmutableDictionary<string, string> _verbs = new Dictionary<string, string>
    {
        ["MapGet"] = "GET",
        ["MapPost"] = "POST",
        ["MapPut"] = "PUT",
        ["MapDelete"] = "DELETE",
        ["MapPatch"] = "PATCH",
        ["Map"] = RouteText.AnyMethod,
    }.ToImmutableDictionary();

    /// <summary>
    /// The endpoint mapped by <paramref name="invocation"/>, or <see langword="null"/> when it does not map one or
    /// its handler is not a lambda or a method (for example a variable).
    /// </summary>
    public static StartPoint? Detect(
        SemanticModel model,
        InvocationExpressionSyntax invocation,
        CancellationToken cancellationToken)
    {
        if (!MayMapEndpoint(invocation)
            || model.GetOperation(invocation, cancellationToken) is not IInvocationOperation operation
            || operation.TargetMethod.ContainingType?.ToDisplayString() != Extensions)
        {
            return null;
        }

        var handler = Argument(operation, "handler") ?? Argument(operation, "requestDelegate");
        if (handler is null
            || Argument(operation, "pattern") is not { } pattern
            || HandlerMethod(handler) is not { } method)
        {
            return null;
        }

        var builder = Argument(operation, "endpoints");
        var prefix = builder is null ? string.Empty : Prefix(builder, cancellationToken);
        var route = RouteText.Join(prefix, TextOf(pattern));
        return new StartPoint(
            method,
            HttpMethods(operation).Select(verb => new EndpointInfo(verb, route)).ToImmutableArray());
    }

    /// <summary>A fast check on the name alone, to avoid asking the compiler about every call.</summary>
    private static bool MayMapEndpoint(InvocationExpressionSyntax invocation)
    {
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            _ => string.Empty,
        };
        return name == "MapMethods" || _verbs.ContainsKey(name);
    }

    private static IOperation? Argument(IInvocationOperation operation, string parameterName) =>
        operation.Arguments.FirstOrDefault(a => a.Parameter?.Name == parameterName)?.Value;

    private static IMethodSymbol? HandlerMethod(IOperation handler) => Unwrap(handler) switch
    {
        IAnonymousFunctionOperation lambda => lambda.Symbol,
        IMethodReferenceOperation method => method.Method,
        _ => null,
    };

    private static IOperation Unwrap(IOperation operation) => operation switch
    {
        IConversionOperation conversion => Unwrap(conversion.Operand),
        IDelegateCreationOperation creation => Unwrap(creation.Target),
        _ => operation,
    };

    private static IEnumerable<string> HttpMethods(IInvocationOperation operation)
    {
        if (_verbs.TryGetValue(operation.TargetMethod.Name, out var verb))
        {
            return new[] { verb };
        }

        if (Argument(operation, "httpMethods") is not { } methods)
        {
            return new[] { RouteText.AnyMethod };
        }

        var unwrapped = Unwrap(methods);
        return unwrapped is IArrayCreationOperation { Initializer: { } initializer }
            ? initializer.ElementValues.Select(TextOf)
            : new[] { RouteText.Unknown(unwrapped.Syntax.ToString()) };
    }

    private static string TextOf(IOperation operation)
    {
        var value = Unwrap(operation);
        return value.ConstantValue is { HasValue: true, Value: string text }
            ? text
            : RouteText.Unknown(value.Syntax.ToString());
    }

    /// <summary>The route prefix of the object an endpoint is mapped on.</summary>
    private static string Prefix(IOperation builder, CancellationToken cancellationToken)
    {
        var value = Unwrap(builder);
        if (value is IInvocationOperation invocation)
        {
            if (invocation.TargetMethod.Name == "MapGroup" && Argument(invocation, "endpoints") is { } parent)
            {
                var own = Argument(invocation, "prefix") is { } prefix ? TextOf(prefix) : string.Empty;
                return RouteText.Join(Prefix(parent, cancellationToken), own);
            }

            // A fluent call such as WithTags or RequireAuthorization returns the same group.
            var receiver = invocation.Instance ?? invocation.Arguments.FirstOrDefault()?.Value;
            if (receiver is not null && IsGroup(Unwrap(receiver).Type))
            {
                return Prefix(receiver, cancellationToken);
            }
        }

        if (value is ILocalReferenceOperation local && InitialValue(local, cancellationToken) is { } initial)
        {
            return Prefix(initial, cancellationToken);
        }

        return IsGroup(value.Type) ? RouteText.Unknown(value.Syntax.ToString()) : string.Empty;
    }

    private static bool IsGroup(ITypeSymbol? type) =>
        type?.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString() == GroupBuilder;

    private static IOperation? InitialValue(ILocalReferenceOperation local, CancellationToken cancellationToken)
    {
        var declaration = local.Local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken);
        return declaration is VariableDeclaratorSyntax { Initializer: { Value: { } value } }
            ? local.SemanticModel?.GetOperation(value, cancellationToken)
            : null;
    }
}
