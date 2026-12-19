using System;

namespace Liberty.Client.Test;

public static class CensusRoute
{
    public static readonly TestRoute Route = new() { Name = "census", Start = Start, Update = null };

    internal static void Start()
    {
        string? path = Environment.GetEnvironmentVariable("LIBERTY_TEST_CENSUS");
        if (string.IsNullOrEmpty(path))
        {
            string? folder = Environment.GetEnvironmentVariable("LIBERTY_USER_DATA");
            if (string.IsNullOrEmpty(folder))
            {
                TestDriver.Finish(false, "neither LIBERTY_TEST_CENSUS nor LIBERTY_USER_DATA is set");
                return;
            }
            path = $"{folder}\\census.txt";
        }

        ulong start = (ulong)Environment.TickCount64;
        if (!ClientCensus.Write(path))
        {
            TestDriver.Finish(false, "the census could not be written");
            return;
        }
        TestDriver.Report($"census written in {((ulong)Environment.TickCount64 - start)} ms");
        TestDriver.Finish(true, null);
    }
}
