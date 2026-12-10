
namespace Liberty.Game.Common;

public partial class INI_Reader : global::System.IDisposable
{
    public partial class State
    {
        public byte[] managed = new byte[global::Liberty.Files.Ini.IniReader.StateSize];
    }

    public string? get_name()
    {
        return get_file_name();
    }

    public Vector get_vector()
    {
        Vector v = default;
        v.X = get_value_float(0);
        v.Y = get_value_float(1);
        v.Z = get_value_float(2);
        return v;
    }

    public double value_num(uint index)
    {
        return get_value_float(index);
    }

    public string? get_value_ptr()
    {
        return get_value_string();
    }

    public string? get_indexed_value(uint index)
    {
        return get_value_string(index);
    }

    public bool get_bool(uint index)
    {
        return get_value_bool(index);
    }

    public void Dispose() => Delete();

    public global::Liberty.Files.Ini.IniReader? managed;
}
