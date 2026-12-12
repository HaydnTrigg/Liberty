using System.Collections.Generic;

namespace Liberty.Graphics;

public sealed class DrawTrace
{
    public List<string> Lines { get; } = [];

    public void Record(string line) => Lines.Add(line);
}
