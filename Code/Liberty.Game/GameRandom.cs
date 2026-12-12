using System;
using System.Collections.Generic;

namespace Liberty.Game;

public static class GameRandom
{
    [ThreadStatic]
    private static Random? t_generator;

    private static Random Generator => t_generator ??= new Random(1);

    public static void Seed(int seed) => t_generator = new Random(seed);

    public static int Next(int count) => Generator.Next(count);

    public static int Next(int minimum, int limit) => Generator.Next(minimum, limit);

    public static float NextSingle() => Generator.NextSingle();

    public static float NextSingle(float minimum, float limit) => minimum + (limit - minimum) * Generator.NextSingle();

    public static double Fraction()
    {
        return NextSingle();
    }

    public static bool Chance(float chance)
    {
        return NextSingle() < chance;
    }

    public static float Between(float minimum, float maximum)
    {
        return NextSingle(minimum, maximum);
    }

    public static int IndexUpTo(int maximum)
    {
        return maximum == 0 ? 0 : Next(maximum + 1);
    }

    public static int Index(int count)
    {
        return Next(count);
    }

    public static uint Range(int minimum, int maximum)
    {
        int count = maximum - minimum + 1;
        return (uint)(minimum + (count >= 0 ? Next(count) : -Next(-count)));
    }

    public static int ElementIndex<T>(List<T> list)
    {
        return list.Count == 0 ? -1 : IndexUpTo(list.Count - 1);
    }
}
