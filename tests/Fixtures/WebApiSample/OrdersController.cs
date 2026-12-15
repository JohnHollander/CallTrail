using Microsoft.AspNetCore.Mvc;

namespace WebApiSample;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly OrderService _service;

    public OrdersController(OrderService service)
    {
        _service = service;
    }

    [HttpGet("{id:int}")]
    public ActionResult<Order?> Get(int id) => Ok(_service.Get(id));

    [HttpGet]
    public string List() => _service.Source();

    /// <summary>Two verbs and two routes.</summary>
    [HttpPut]
    [HttpPatch]
    [Route("{id}")]
    [Route("{id}/[action]")]
    public string UpdateAsync(int id) => id.ToString();

    /// <summary>A leading slash ignores the controller's route.</summary>
    [HttpPost("/orders/import")]
    public string Import() => string.Empty;

    [AcceptVerbs("GET", "HEAD", Route = "ping")]
    public string Ping() => string.Empty;

    /// <summary>No HTTP method attribute: every method is accepted.</summary>
    [Route("any")]
    public string Any() => string.Empty;

    [NonAction]
    public string Helper() => string.Empty;
}

/// <summary>Inherits its base class's route and actions are found through overridden methods.</summary>
[Route("base/[controller]")]
public abstract class ReportsControllerBase : ControllerBase
{
    [HttpGet("latest")]
    public abstract string Latest();
}

public class SalesController : ReportsControllerBase
{
    public override string Latest() => string.Empty;
}

/// <summary>No attribute routes: the route depends on the app's configuration.</summary>
public class ConventionalController : ControllerBase
{
    [HttpPost]
    public string Save() => string.Empty;
}
