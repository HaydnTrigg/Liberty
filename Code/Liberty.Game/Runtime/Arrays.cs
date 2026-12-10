using System;

namespace Liberty.Game.Runtime;

public static class Arrays
{
    public static T[] New<T>(int count) where T : new()
    {
        T[] items = new T[count];
        for (int index = 0; index < count; index++)
        {
            items[index] = new T();
        }
        return items;
    }

    public static T[] New<T>(int count, Func<T> make)
    {
        T[] items = new T[count];
        for (int index = 0; index < count; index++)
        {
            items[index] = make();
        }
        return items;
    }

    public static string[] Text(int count) => Filled(count, "");

    public static T[] Filled<T>(int count, T value)
    {
        T[] items = new T[count];
        Array.Fill(items, value);
        return items;
    }

    public static T[][] Jagged<T>(int rows, int columns)
    {
        T[][] items = new T[rows][];
        for (int index = 0; index < rows; index++)
        {
            items[index] = new T[columns];
        }
        return items;
    }
}
