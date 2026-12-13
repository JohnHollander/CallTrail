namespace SimpleCalls;

/// <summary>Overloads, for looking up a method by name and parameter types.</summary>
public static class Overloads
{
    public static int Parse(string text) => Parse(text, 10);

    public static int Parse(string text, int radix) => text.Length * radix;
}
