namespace SimpleCalls;

/// <summary>Entry point: a chain of direct calls with branches, a static call and framework calls.</summary>
public class OrderController
{
    private readonly OrderService _service = new OrderService(new OrderRepository());

    public string Get(int id)
    {
        var order = _service.Load(id);
        Audit.Write("Loaded order");
        return Format(order);
    }

    private static string Format(Order order) => order.Describe();
}
