namespace SimpleCalls;

public class OrderService
{
    private readonly OrderRepository _repository;

    public OrderService(OrderRepository repository)
    {
        _repository = repository;
    }

    public Order Load(int id)
    {
        if (id <= 0)
        {
            Audit.Write("Invalid id");
            return Order.Empty;
        }

        var order = _repository.Find(id);
        return Validate(order);
    }

    private static Order Validate(Order order)
    {
        if (order.IsLarge)
        {
            Audit.Write("Large order");
        }

        return order;
    }
}
