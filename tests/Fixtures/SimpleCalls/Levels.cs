namespace SimpleCalls;

/// <summary>A deep chain, for the depth limit.</summary>
public static class Levels
{
    public static void Level1() => Level2();

    public static void Level2() => Level3();

    public static void Level3() => Level4();

    public static void Level4() => Level5();

    public static void Level5()
    {
    }
}
