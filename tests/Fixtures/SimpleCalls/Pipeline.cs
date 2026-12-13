using System.Linq;

namespace SimpleCalls;

/// <summary>Calls inside a lambda belong to the method; a local function is a node of its own.</summary>
public class Pipeline
{
    public int Run(int[] values)
    {
        var total = values.Select(v => Double(v)).Sum();
        return total + Helper();

        int Helper() => Double(1);
    }

    private static int Double(int value) => value * 2;
}
