namespace WebApiSample;

/// <summary>An abstract member, a virtual member, and overrides on several levels.</summary>
public abstract class PriceRule
{
    protected PriceRule(string name)
    {
        Name = Normalize(name);
    }

    public string Name { get; }

    public decimal Apply(Order order) => Round(Calculate(order));

    protected abstract decimal Calculate(Order order);

    protected virtual decimal Round(decimal value) => decimal.Round(value);

    private static string Normalize(string name) => name.Trim();
}

public class StandardPriceRule : PriceRule
{
    public StandardPriceRule()
        : this("standard")
    {
    }

    protected StandardPriceRule(string name)
        : base(name)
    {
    }

    protected override decimal Calculate(Order order) => order.Total;
}

public class DiscountPriceRule : StandardPriceRule
{
    public DiscountPriceRule()
        : base("discount")
    {
    }

    protected override decimal Calculate(Order order) => base.Calculate(order) * Factor();

    protected override decimal Round(decimal value) => value;

    private static decimal Factor() => 0.9m;
}

public static class PriceRules
{
    public static PriceRule Create(bool discount) =>
        discount ? new DiscountPriceRule() : new StandardPriceRule();
}

public class Labels
{
    public string OfShape(Shape shape) => shape.Label();

    public string OfSquare(Square square) => square.Label();

    public string OfCircle(Circle circle) => circle.Label();

    public string TextOfCircle(Circle circle) => circle.ToString() ?? string.Empty;
}

public class Shape
{
    public virtual string Label() => "shape";
}

public class Square : Shape
{
    public override string Label() => "square";

    public override string ToString() => "a square";
}

/// <summary>Does not override Label, but a derived class does.</summary>
public class Circle : Shape
{
}

public class Ring : Circle
{
    public override string Label() => "ring";

    public override string ToString() => "a ring";
}
