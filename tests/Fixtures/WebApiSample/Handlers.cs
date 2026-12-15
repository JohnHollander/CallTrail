using System;
using System.Collections.Generic;

namespace WebApiSample;

public interface IHandler<TMessage>
{
    void Handle(TMessage message);
}

public record OrderCreated(int Id);

public record OrderDeleted(int Id);

public class OrderCreatedHandler : IHandler<OrderCreated>
{
    public void Handle(OrderCreated message)
    {
    }
}

public class OrderDeletedHandler : IHandler<OrderDeleted>
{
    public void Handle(OrderDeleted message)
    {
    }
}

/// <summary>An open generic implementation can handle any message.</summary>
public class LoggingHandler<TMessage> : IHandler<TMessage>
{
    public void Handle(TMessage message)
    {
    }
}

public class Publisher
{
    public void Created(IHandler<OrderCreated> handler) => handler.Handle(new OrderCreated(1));

    public void Any<TMessage>(IHandler<TMessage> handler, TMessage message) => handler.Handle(message);
}

/// <summary>An interface with a default implementation.</summary>
public interface IGreeter
{
    string Greet() => "hello";
}

public class QuietGreeter : IGreeter
{
}

public class LoudGreeter : IGreeter
{
    public string Greet() => "HELLO";
}

/// <summary>The interface is implemented by an abstract member, so the overrides are what runs.</summary>
public interface IExporter
{
    void Export();
}

public abstract class ExporterBase : IExporter
{
    public abstract void Export();
}

public class CsvExporter : ExporterBase
{
    public override void Export()
    {
    }
}

public class XmlExporter : ExporterBase
{
    public override void Export()
    {
    }
}

public sealed class Session : IDisposable
{
    public void Dispose() => Close();

    private static void Close()
    {
    }
}

public class Dispatch
{
    public string Greet(IGreeter greeter) => greeter.Greet();

    public void Export(IExporter exporter) => exporter.Export();

    /// <summary>A framework interface that is implemented in the solution.</summary>
    public void End(IDisposable disposable) => disposable.Dispose();

    /// <summary>A framework interface that nothing in the solution implements.</summary>
    public int Compare(IComparer<int> comparer) => comparer.Compare(1, 2);
}

/// <summary>Recursion that goes through an interface.</summary>
public interface INode
{
    int Count();
}

public class Leaf : INode
{
    public int Count() => 1;
}

public class Branch : INode
{
    private readonly INode _left;

    public Branch(INode left)
    {
        _left = left;
    }

    public int Count() => _left.Count() + Own();

    private int Own() => 1;
}
