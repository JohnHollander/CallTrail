using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace WebApiSample;

/// <summary>Minimal API endpoints in an extension method, with groups.</summary>
public static class OrderEndpoints
{
    private const string TotalRoute = "/{id}/total";

    public static void MapOrders(this IEndpointRouteBuilder app, string prefix)
    {
        var group = app.MapGroup("/minimal").MapGroup("orders").WithTags("orders");

        group.MapGet("/{id:int}", GetOrder).WithName("GetOrder");
        group.MapGet(TotalRoute, (int id, OrderService service) =>
        {
            var order = service.Get(id);
            return order is null ? 0 : Round(order.Total);
        });
        group.MapMethods("/bulk", new[] { "PUT", "PATCH" }, () => Round(1));
        app.Map("/anything", () => Round(2));
        app.MapGet(prefix + "/dynamic", () => Round(3));

        Delegate handler = GetOrder;
        app.MapPost("/variable", handler);
    }

    private static Order? GetOrder(int id, OrderService service) => service.Get(id);

    private static decimal Round(decimal value) => decimal.Round(value);
}
