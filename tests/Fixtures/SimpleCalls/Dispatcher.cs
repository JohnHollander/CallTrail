using System;

namespace SimpleCalls;

public interface INotifier
{
    void Notify(string message);
}

/// <summary>Calls whose target is not a single known method: interface, delegate and dynamic.</summary>
public class Dispatcher
{
    private readonly INotifier _notifier;
    private readonly Func<int, int> _transform;

    public Dispatcher(INotifier notifier, Func<int, int> transform)
    {
        _notifier = notifier;
        _transform = transform;
    }

    public int Send(int value)
    {
        _notifier.Notify("Sending");
        return _transform(value);
    }

    public void SendDynamic(dynamic target) => target.Run();
}
