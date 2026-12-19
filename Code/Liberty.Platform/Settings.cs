using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Liberty.Platform;

public static class Settings
{
    public const string FileName = "Liberty.ini";

    private const string SettingsVariable = "LIBERTY_SETTINGS";
    private static readonly char[] s_listSeparators = [';', ','];

    private static readonly List<(string Section, string Key, string Value)> s_values = ReadValues();

    public static string? GetValue(string section, string key)
    {
        foreach ((string Section, string Key, string Value) entry in s_values)
        {
            if (entry.Section.Equals(section, StringComparison.OrdinalIgnoreCase) &&
                entry.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return entry.Value;
            }
        }
        return null;
    }

    public static double Number(string section, string key, double defaultValue) =>
        double.TryParse(GetValue(section, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : defaultValue;

    public static bool Flag(string section, string key, bool defaultValue) => GetValue(section, key) switch
    {
        null => defaultValue,
        string value => value != "0" && !value.Equals("false", StringComparison.OrdinalIgnoreCase),
    };

    private static List<(string Section, string Key, string Value)> ReadValues()
    {
        List<(string Section, string Key, string Value)> values = [];
        string? overrides = Environment.GetEnvironmentVariable(SettingsVariable);
        if (overrides != null)
        {
            foreach (string setting in overrides.Split(s_listSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int equals = setting.IndexOf('=');
                int dot = equals < 0 ? -1 : setting.IndexOf('.', 0, equals);
                if (dot <= 0)
                {
                    Log.Warning($"{SettingsVariable}: '{setting}' is not Section.Key=value");
                    continue;
                }
                values.Add((setting[..dot].Trim(), setting[(dot + 1)..equals].Trim(), setting[(equals + 1)..].Trim()));
            }
        }
        values.AddRange(Read(Path.Combine(AppContext.BaseDirectory, FileName)));
        return values;
    }

    private static List<(string Section, string Key, string Value)> Read(string path)
    {
        List<(string Section, string Key, string Value)> values = [];
        string[] lines;
        try
        {
            lines = File.ReadAllLines(path);
        }
        catch (IOException)
        {
            return values;
        }
        catch (UnauthorizedAccessException)
        {
            return values;
        }

        string section = "";
        foreach (string rawLine in lines)
        {
            int comment = rawLine.IndexOf(';');
            string line = (comment >= 0 ? rawLine[..comment] : rawLine).Trim();
            if (line.Length == 0)
            {
                continue;
            }
            if (line[0] == '[')
            {
                int end = line.IndexOf(']');
                section = (end > 0 ? line[1..end] : line[1..]).Trim();
                continue;
            }
            int equals = line.IndexOf('=');
            if (equals < 0)
            {
                values.Add((section, line, ""));
            }
            else
            {
                values.Add((section, line[..equals].Trim(), line[(equals + 1)..].Trim()));
            }
        }
        return values;
    }
}
