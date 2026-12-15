using Microsoft.AspNetCore.Builder;
using WebApiSample;

var app = WebApplication.CreateBuilder(args).Build();
app.MapGet("/health", () => new Labels().OfShape(new Square()));
app.MapOrders("/v1");
app.Run();
