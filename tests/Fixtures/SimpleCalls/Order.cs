namespace SimpleCalls;

/// <summary>A constructor call, auto-properties (not shown) and a property with a body (shown).</summary>
public sealed class Order
{
    public Order(int id, int quantity)
    {
        Id = id;
        Quantity = quantity;
    }

    public static Order Empty { get; } = new Order(0, 0);

    public int Id { get; }

    public int Quantity { get; }

    public bool IsLarge
    {
        get { return Quantity > Threshold(); }
    }

    public string Describe() => IsLarge ? "large" : "small";

    private static int Threshold() => 10;
}
