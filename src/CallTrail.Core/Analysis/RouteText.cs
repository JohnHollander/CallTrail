using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace CallTrail.Core.Analysis;

/// <summary>Combines and compares ASP.NET route templates.</summary>
internal static class RouteText
{
    /// <summary>The HTTP method shown for an endpoint that accepts every method.</summary>
    public const string AnyMethod = "ANY";

    private static readonly Regex _parameter = new(@"\{\**(\w+)[^{}]*\}");

    /// <summary>Joins route parts with single slashes, starting with a slash.</summary>
    public static string Join(params string[] parts) =>
        "/" + string.Join("/", parts.Select(p => p.Trim('/')).Where(p => p.Length > 0));

    /// <summary>
    /// Whether two templates are the same, ignoring case, outer slashes and parameter constraints:
    /// <c>/orders/{id}</c> matches <c>/Orders/{id:int}</c>.
    /// </summary>
    public static bool AreSame(string left, string right) =>
        string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

    /// <summary>How a route part is shown when its value is not known at compile time.</summary>
    public static string Unknown(string expression) => "<" + expression + ">";

    private static string Normalize(string route) => _parameter.Replace(route.Trim().Trim('/'), "{$1}");
}
