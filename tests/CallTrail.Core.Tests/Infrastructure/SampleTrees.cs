using CallTrail.Core.Model;
using static CallTrail.Core.Tests.Infrastructure.TreeBuilder;

namespace CallTrail.Core.Tests.Infrastructure;

/// <summary>Hand-built trees covering every model feature, shared by the renderer tests.</summary>
internal static class SampleTrees
{
    public static CallTree SingleMethod() =>
        Tree(Method("OrdersController", "Ping()"));

    public static CallTree DirectCallsWithBranches() =>
        Tree(Method("OrdersController", "Get(int)",
            Call(Method("OrderService", "GetOrder(int)",
                Call(Method("OrderValidator", "Validate(int)")),
                Call(Method("OrderRepository", "Load(int)",
                    Call(Method("OrderMapper", "ToDto(Order)")))))),
            Call(Method("AuditLog", "Write(string)"))));

    public static CallTree Dispatch() =>
        Tree(Method("OrderService", "Process(Order)",
            Dispatched(CallKind.Interface, "IOrderRepository.Save(Order)",
                Method("SqlOrderRepository", "Save(Order)",
                    Call(Method("SqlConnectionFactory", "Open()"))),
                Method("InMemoryOrderRepository", "Save(Order)")),
            Dispatched(CallKind.Interface, "INotifier.Notify(Order)"),
            Dispatched(CallKind.Virtual, "PriceCalculator.Calculate(Order)",
                Method("PriceCalculator", "Calculate(Order)"),
                Method("DiscountPriceCalculator", "Calculate(Order)")),
            Dispatched(CallKind.Delegate, "Func<Order, bool>.Invoke(Order)")));

    public static CallTree Flags() =>
        Tree(Method("TreeWalker", "Walk(Node)",
            Call(Method("TreeWalker", "Visit(Node)",
                Call(Method("TreeWalker", "Walk(Node)", NodeFlags.Recursive)))),
            Call(Method("DeepService", "Level1()",
                Call(Method("DeepService", "Level2()", NodeFlags.DepthLimitReached)))),
            Call(External("List<Node>", "Add(Node)")),
            Call(Method("Cache<string, Node>", "Get(string)"))));

    public static CallTree Endpoint() =>
        Tree(
            Method("OrdersController", "Get(int)",
                Call(Method("OrderService", "GetOrder(int)"))),
            new EndpointInfo("GET", "/api/orders/{id}"));
}
