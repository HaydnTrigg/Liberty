using System.IO;

namespace Liberty.Game.Common;

public interface ISave
{
    TextWriter File { get; }

    void WriteHeader(string? name);

    void WriteFloat(string? key, float value);

    void WriteUint(string? key, uint value);

    void WriteInt(string? key, int value);

    void WriteString(string? key, string? value);

    void WriteLine(string? text);
}
