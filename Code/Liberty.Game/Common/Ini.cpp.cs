using static Liberty.Game.Common.Ini_cpp;

namespace Liberty.Game.Common;

public partial class INI_Reader
{
    public INI_Reader()
    {
        managed = null;
    }

    protected virtual void Destruct()
    {
        if (managed != null)
        {
        }
    }

    public void Delete() => Destruct();

    public bool open(string? path, bool fatal)
    {
        RefreshLoadingProgress();
        global::Liberty.Files.Ini.IniReader? opened = global::Liberty.Files.Ini.IniReader.Open(path!);
        if (opened != null)
        {
            close();
            managed = opened;
        }
        else if (fatal)
        {
            DALib.FatalErrorFn!(200, path!);
        }
        return opened != null;
    }

    public bool open_memory(global::System.ReadOnlySpan<byte> memory, uint size)
    {
        global::Liberty.Files.Ini.IniReader? opened = global::Liberty.Files.Ini.IniReader.FromText(memory[..(int)size]);
        if (opened != null)
        {
            close();
            managed = opened;
        }
        return opened != null;
    }

    public void close()
    {
        if (managed != null)
        {
            managed = null;
        }
    }

    public void reset()
    {
        if (managed != null)
        {
            managed.Reset();
        }
    }

    public string? get_file_name()
    {
        return managed != null ? managed.FileName : "";
    }

    public int get_line_num()
    {
        return managed != null ? managed.LineNumber : 0;
    }

    public bool read_header()
    {
        return managed != null && managed.ReadHeader();
    }

    public bool read_value()
    {
        return managed != null && managed.ReadValue();
    }

    public bool find_header(string? name)
    {
        reset();
        while (read_header())
        {
            if (is_header(name))
            {
                return true;
            }
        }
        return false;
    }

    public bool is_header(string? name)
    {
        return CRuntime.StrICmp(get_header_ptr(), name) == 0;
    }

    public bool is_value(string? name)
    {
        return CRuntime.StrICmp(get_name_ptr(), name) == 0;
    }

    public bool is_end()
    {
        return managed == null || managed.IsEnd;
    }

    public string? get_header_ptr()
    {
        return managed != null ? managed.Header : "";
    }

    public string? get_name_ptr()
    {
        return managed != null ? managed.Name : "";
    }

    public string? get_line_ptr()
    {
        return managed != null ? managed.Line : "";
    }

    public uint get_num_parameters()
    {
        return managed != null ? managed.ParameterCount : 0;
    }

    public bool is_value_empty(uint index)
    {
        return managed == null || managed.IsEmpty(index);
    }

    public bool is_number(string? text)
    {
        return global::Liberty.Files.Ini.IniReader.IsNumber(text!);
    }

    public bool get_value_bool(uint index)
    {
        return managed != null && managed.GetBool(index);
    }

    public int get_value_int(uint index)
    {
        return managed != null ? managed.GetInt(index) : 0;
    }

    public float get_value_float(uint index)
    {
        return managed != null ? managed.GetFloat(index) : 0.0f;
    }

    public string? get_value_string(uint index)
    {
        return managed != null ? managed.GetString(index) : "";
    }

    public string? get_value_string()
    {
        return managed != null ? managed.Value : "";
    }

    private static string get_value_wstring_empty = "";

    public string? get_value_wstring()
    {
        return managed != null ? managed.Value : get_value_wstring_empty;
    }

    public void get_state(INI_Reader.State state)
    {
        if (managed != null)
        {
            managed.GetState(state.managed);
        }
    }

    public void set_state(INI_Reader.State state)
    {
        if (managed != null)
        {
            managed.SetState(state.managed);
        }
    }

    public void log_link(string? arg0)
    {
    }
}

internal static partial class Ini_cpp
{
}
