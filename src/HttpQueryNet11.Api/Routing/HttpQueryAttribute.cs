using Microsoft.AspNetCore.Mvc.Routing;

namespace HttpQueryNet11.Api.Routing;

/// <summary>
/// Identifies an action that supports the HTTP QUERY method defined by RFC 10008.
/// </summary>
/// <remarks>
/// <para>
/// This is the drop-in equivalent of <c>[HttpGet]</c> / <c>[HttpPost]</c>, which .NET 11 does not ship:
/// the only type in the box is the abstract <see cref="HttpMethodAttribute"/>.
/// </para>
/// <para>
/// The built-in version is proposed in dotnet/aspnetcore#68331 (milestone: .NET 12 planning).
/// When that lands, delete this file and add <c>using Microsoft.AspNetCore.Mvc;</c>.
/// </para>
/// </remarks>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class HttpQueryAttribute : HttpMethodAttribute
{
    // Note: "HttpMethods" alone would bind to the inherited HttpMethodAttribute.HttpMethods
    // property, so the static class is referenced with its full name here.
    private static readonly string[] QueryMethod = [Microsoft.AspNetCore.Http.HttpMethods.Query];

    /// <summary>Creates a new <see cref="HttpQueryAttribute"/> without a route template.</summary>
    public HttpQueryAttribute()
        : base(QueryMethod)
    {
    }

    /// <summary>Creates a new <see cref="HttpQueryAttribute"/> with the given route template.</summary>
    /// <param name="template">The route template.</param>
    public HttpQueryAttribute(string template)
        : base(QueryMethod, template)
    {
    }
}
