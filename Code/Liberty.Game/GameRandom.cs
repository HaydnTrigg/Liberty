using System;

namespace Liberty.Game;

public static class GameRandom
{
    [ThreadStatic]
    private static Random? generator;

    private static Random Generator => generator ??= new Random(1);

    public static void Seed(int seed) => generator = new Random(seed);

    public static int Next(int count) => Generator.Next(count);

    public static int Next(int minimum, int limit) => Generator.Next(minimum, limit);

    public static float NextSingle() => Generator.NextSingle();

    public static float NextSingle(float minimum, float limit) => minimum + (limit - minimum) * Generator.NextSingle();
}
