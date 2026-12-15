using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Reads the HTTP endpoints of a controller action from its attributes. Types are matched by name,
/// so Core needs no reference to ASP.NET.
/// </summary>
internal static class ControllerEndpointDetector
{
    private const string Mvc = "Microsoft.AspNetCore.Mvc.";

    private static readonly ImmutableDictionary<string, string> _verbs = new Dictionary<string, string>
    {
        [Mvc + "HttpGetAttribute"] = "GET",
        [Mvc + "HttpPostAttribute"] = "POST",
        [Mvc + "HttpPutAttribute"] = "PUT",
        [Mvc + "HttpDeleteAttribute"] = "DELETE",
        [Mvc + "HttpPatchAttribute"] = "PATCH",
        [Mvc + "HttpHeadAttribute"] = "HEAD",
        [Mvc + "HttpOptionsAttribute"] = "OPTIONS",
    }.ToImmutableDictionary();

    /// <summary>
    /// The endpoints <paramref name="method"/> handles, in the order they are declared. Empty when it is not a
    /// controller action, or when it has no attribute route: its route then depends on the app's configuration.
    /// </summary>
    public static ImmutableArray<EndpointInfo> Detect(IMethodSymbol method)
    {
        if (!IsAction(method))
        {
            return ImmutableArray<EndpointInfo>.Empty;
        }

        var controllerRoutes = ControllerRoutes(method.ContainingType);
        return ActionRoutes(method)
            .SelectMany(action => FullRoutes(controllerRoutes, action.Template)
                .Select(route => new EndpointInfo(action.HttpMethod, ReplaceTokens(route, method))))
            .Distinct()
            .ToImmutableArray();
    }

    private static bool IsAction(IMethodSymbol method) =>
        method.MethodKind == MethodKind.Ordinary
        && method.DeclaredAccessibility == Accessibility.Public
        && !method.IsStatic
        && !method.IsGenericMethod
        && !HasAttribute(method, Mvc + "NonActionAttribute")
        && IsController(method.ContainingType);

    private static bool IsController(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.IsAbstract)
        {
            return false;
        }

        var hierarchy = TypeCompatibility.SelfAndBaseTypes(type).ToList();
        return !hierarchy.Any(t => HasAttribute(t, Mvc + "NonControllerAttribute"))
            && hierarchy.Any(t => t.ToDisplayString() == Mvc + "ControllerBase"
                || HasAttribute(t, Mvc + "ApiControllerAttribute"));
    }

    /// <summary>The routes on the class, or on the closest base class that has any.</summary>
    private static List<string> ControllerRoutes(INamedTypeSymbol type) =>
        TypeCompatibility.SelfAndBaseTypes(type)
            .Select(t => Attributes(t, Mvc + "RouteAttribute").Select(Template).OfType<string>().ToList())
            .FirstOrDefault(routes => routes.Count > 0) ?? new List<string>();

    /// <summary>
    /// The method's own HTTP methods and templates, before the controller's route is added.
    /// HTTP method attributes without a template apply to every <c>[Route]</c> on the method.
    /// </summary>
    private static List<ActionRoute> ActionRoutes(IMethodSymbol method)
    {
        var attributes = RoutingAttributes(method);
        var routes = attributes
            .Where(a => Name(a) == Mvc + "RouteAttribute")
            .Select(Template)
            .OfType<string>()
            .ToList();
        var verbs = attributes
            .Where(a => Name(a) != Mvc + "RouteAttribute")
            .SelectMany(a => HttpMethods(a).Select(verb => new ActionRoute(verb, Template(a))))
            .ToList();

        if (routes.Count == 0)
        {
            return verbs.Count > 0 ? verbs : new List<ActionRoute> { new(RouteText.AnyMethod, null) };
        }

        var verbsForRoutes = verbs.Where(v => v.Template is null).Select(v => v.HttpMethod).ToList();
        if (verbsForRoutes.Count == 0)
        {
            verbsForRoutes.Add(RouteText.AnyMethod);
        }

        return verbs.Where(v => v.Template is not null)
            .Concat(routes.SelectMany(route => verbsForRoutes.Select(verb => new ActionRoute(verb, route))))
            .ToList();
    }

    /// <summary>The routing attributes on the method, or on the closest method it overrides that has any.</summary>
    private static List<AttributeData> RoutingAttributes(IMethodSymbol method)
    {
        for (var current = method; current is not null; current = current.OverriddenMethod)
        {
            var found = current.GetAttributes().Where(IsRouting).ToList();
            if (found.Count > 0)
            {
                return found;
            }
        }

        return new List<AttributeData>();
    }

    private static bool IsRouting(AttributeData attribute) =>
        Name(attribute) is { } name
        && (name == Mvc + "RouteAttribute" || name == Mvc + "AcceptVerbsAttribute" || _verbs.ContainsKey(name));

    private static IEnumerable<string> HttpMethods(AttributeData attribute)
    {
        if (Name(attribute) is { } name && _verbs.TryGetValue(name, out var verb))
        {
            return new[] { verb };
        }

        // AcceptVerbs("GET") or AcceptVerbs("GET", "HEAD").
        return attribute.ConstructorArguments
            .SelectMany(a => a.Kind == TypedConstantKind.Array ? a.Values : ImmutableArray.Create(a))
            .Select(a => a.Value)
            .OfType<string>()
            .Select(v => v.ToUpperInvariant());
    }

    private static string? Template(AttributeData attribute)
    {
        if (Name(attribute) == Mvc + "AcceptVerbsAttribute")
        {
            return attribute.NamedArguments.FirstOrDefault(a => a.Key == "Route").Value.Value as string;
        }

        return attribute.ConstructorArguments
            .Where(a => a.Kind == TypedConstantKind.Primitive)
            .Select(a => a.Value)
            .OfType<string>()
            .FirstOrDefault();
    }

    private static IEnumerable<string> FullRoutes(List<string> controllerRoutes, string? template)
    {
        // A leading slash means the controller's route is not used.
        if (template is not null
            && (template.StartsWith("/", StringComparison.Ordinal) || template.StartsWith("~/", StringComparison.Ordinal)))
        {
            return new[] { RouteText.Join(template.TrimStart('~')) };
        }

        if (controllerRoutes.Count > 0)
        {
            return controllerRoutes.Select(route => RouteText.Join(route.TrimStart('~'), template ?? string.Empty));
        }

        return template is null ? Enumerable.Empty<string>() : new[] { RouteText.Join(template) };
    }

    private static string ReplaceTokens(string route, IMethodSymbol method)
    {
        var controller = WithoutSuffix(method.ContainingType.Name, "Controller");
        var action = Attributes(method, Mvc + "ActionNameAttribute").Select(Template).FirstOrDefault()
            ?? WithoutSuffix(method.Name, "Async");
        var area = TypeCompatibility.SelfAndBaseTypes(method.ContainingType)
            .SelectMany(t => Attributes(t, Mvc + "AreaAttribute"))
            .Select(Template)
            .FirstOrDefault();

        var replaced = ReplaceToken(ReplaceToken(route, "[controller]", controller), "[action]", action);
        return area is null ? replaced : ReplaceToken(replaced, "[area]", area);
    }

    /// <summary>Replaces every occurrence of a token, ignoring case as ASP.NET does.</summary>
    private static string ReplaceToken(string text, string token, string value)
    {
        var index = text.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        return index < 0
            ? text
            : text.Substring(0, index) + value + ReplaceToken(text.Substring(index + token.Length), token, value);
    }

    private static string WithoutSuffix(string name, string suffix) =>
        name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal)
            ? name.Substring(0, name.Length - suffix.Length)
            : name;

    private static bool HasAttribute(ISymbol symbol, string name) => Attributes(symbol, name).Any();

    private static IEnumerable<AttributeData> Attributes(ISymbol symbol, string name) =>
        symbol.GetAttributes().Where(a => Name(a) == name);

    private static string? Name(AttributeData attribute) => attribute.AttributeClass?.ToDisplayString();

    /// <summary>One HTTP method with the template from the method's attributes, if any.</summary>
    private sealed record ActionRoute(string HttpMethod, string? Template);
}
