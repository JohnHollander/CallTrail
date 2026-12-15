using System;
using System.Collections.Generic;
using System.Linq;

namespace WebApiSample;

public record Order(int Id, decimal Total);

/// <summary>An interface with two independent implementations and a decorator that calls the interface again.</summary>
public interface IOrderRepository
{
    /// <summary>An auto-property in one implementation, a getter with a body in another.</summary>
    string Name { get; }

    Order? Find(int id);
}

public class SqlOrderRepository : IOrderRepository
{
    public string Name => BuildName();

    public Order? Find(int id) => Query(id);

    private static string BuildName() => "sql";

    private static Order? Query(int id) => new(id, 100);
}

public class InMemoryOrderRepository : IOrderRepository
{
    private readonly Dictionary<int, Order> _orders = new();

    public string Name { get; } = "memory";

    // Explicit implementation: only reachable through the interface.
    Order? IOrderRepository.Find(int id) => _orders.GetValueOrDefault(id);
}

public class CachingOrderRepository : IOrderRepository
{
    private readonly IOrderRepository _inner;

    public CachingOrderRepository(IOrderRepository inner)
    {
        _inner = inner;
    }

    public string Name => "cache";

    public Order? Find(int id) => _inner.Find(id);
}

public class OrderService
{
    private readonly IOrderRepository _repository;

    public OrderService(IOrderRepository repository)
    {
        _repository = repository;
    }

    public Order? Get(int id) => _repository.Find(id);

    public string Source() => _repository.Name;

    /// <summary>A lambda in the body, and a Func passed on to a method that invokes it.</summary>
    public decimal Sum(IEnumerable<int> ids, Func<Order, decimal> selector) =>
        ids.Select(id => Get(id)).Sum(order => order is null ? 0 : Apply(order, selector));

    private static decimal Apply(Order order, Func<Order, decimal> selector) => selector(order);
}
