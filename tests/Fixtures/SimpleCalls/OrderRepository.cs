using System;

namespace SimpleCalls;

public class OrderRepository
{
    public Order Find(int id) => new Order(id, Math.Max(id, 1));
}
