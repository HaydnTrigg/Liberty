
namespace Liberty.Game.Common;

public abstract partial class ISave
{
    public abstract object? get_handle();

    public abstract void write_header(string? name);

    public abstract void write_float(string? key, float value);

    public abstract void write_uint(string? key, uint value);

    public abstract void write_int(string? key, int value);

    public abstract void write_string(string? key, string? value);

    public abstract void write_line(string? text);
}
