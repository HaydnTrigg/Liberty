using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Liberty.Files.Text;

namespace Liberty.Files.Profile;

public sealed class ProfileFile
{
    private const int LineLength = 1023;

    private readonly Dictionary<string, ProfileSection> _sections = new(AsciiLowerCaseComparer.Instance);

    private ProfileFile(string text)
    {
        string[] lines = text.Split('\n');
        string? name = null;
        List<string> section = [];
        for (int index = 0; index < lines.Length; index++)
        {
            string line = (index > 0 && lines[index].StartsWith('\r') ? lines[index][1..] : lines[index]).TrimStart(' ');
            if (IsHeader(line))
            {
                Add(name, section);
                name = line[1..line.IndexOf(']')];
                section = [];
                continue;
            }
            if (index < lines.Length - 1 && !IsHeader(lines[index + 1]))
            {
                line = line.EndsWith('\r') ? line[..^1] : line;
            }
            else if (line.Length == 0)
            {
                continue;
            }
            line = line.Length > LineLength ? line[..LineLength] : line;
            section.Add(line.Length == 0 ? " " : line.TrimEnd('\r'));
        }
        Add(name, section);
    }

    public static readonly ProfileFile None = new("");

    public static ProfileFile Dacom { get; private set; } = None;

    public static bool OpenDacom(string path)
    {
        try
        {
            Dacom = new ProfileFile(Encoding.Latin1.GetString(File.ReadAllBytes(path)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        return true;
    }

    public ProfileSection Section(string name) => _sections.GetValueOrDefault(name, ProfileSection.None);

    private static bool IsHeader(string line) => line.StartsWith('[') && line.IndexOf(']') > 0;

    private void Add(string? name, List<string> lines)
    {
        if (name != null)
        {
            lines.Add("");
            _sections.TryAdd(name, new ProfileSection(lines));
        }
    }
}
