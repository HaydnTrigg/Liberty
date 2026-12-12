using System;

namespace Liberty.Game.Common;

public class IniFileReader
{
    public class State
    {
        public byte[] Data = new byte[global::Liberty.Files.Ini.IniReader.StateSize];
    }

    public string? GetName()
    {
        return GetFileName();
    }

    public Vector GetVector()
    {
        Vector vector = default;
        vector.X = GetValueFloat(0);
        vector.Y = GetValueFloat(1);
        vector.Z = GetValueFloat(2);
        return vector;
    }

    public double GetValueNumber(uint index)
    {
        return GetValueFloat(index);
    }

    public string? GetValueText()
    {
        return GetValueString();
    }

    public string? GetIndexedValue(uint index)
    {
        return GetValueString(index);
    }

    public bool GetBool(uint index)
    {
        return GetValueBool(index);
    }

    public global::Liberty.Files.Ini.IniReader? Reader;

    public IniFileReader()
    {
        Reader = null;
    }

    public bool Open(string? path)
    {
        LoadingProgress.Refresh();
        global::Liberty.Files.Ini.IniReader? opened = global::Liberty.Files.Ini.IniReader.Open(path!);
        if (opened != null)
        {
            Close();
            Reader = opened;
        }
        return opened != null;
    }

    public void OpenMemory(global::System.ReadOnlySpan<byte> memory, uint size)
    {
        global::Liberty.Files.Ini.IniReader? opened = global::Liberty.Files.Ini.IniReader.FromText(memory[..(int)size]);
        if (opened != null)
        {
            Close();
            Reader = opened;
        }
    }

    public void Close()
    {
        if (Reader != null)
        {
            Reader = null;
        }
    }

    public void Reset()
    {
        if (Reader != null)
        {
            Reader.Reset();
        }
    }

    public string? GetFileName()
    {
        return Reader != null ? Reader.FileName : "";
    }

    public bool ReadHeader()
    {
        return Reader != null && Reader.ReadHeader();
    }

    public bool ReadValue()
    {
        return Reader != null && Reader.ReadValue();
    }

    public bool FindHeader(string? name)
    {
        Reset();
        while (ReadHeader())
        {
            if (IsHeader(name))
            {
                return true;
            }
        }
        return false;
    }

    public bool IsHeader(string? name)
    {
        return string.Equals(GetHeader(), name, StringComparison.OrdinalIgnoreCase);
    }

    public bool IsValue(string? name)
    {
        return string.Equals(GetValueName(), name, StringComparison.OrdinalIgnoreCase);
    }

    public bool IsEnd()
    {
        return Reader == null || Reader.IsEnd;
    }

    public string? GetHeader()
    {
        return Reader != null ? Reader.Header : "";
    }

    public string? GetValueName()
    {
        return Reader != null ? Reader.Name : "";
    }

    public string? GetLine()
    {
        return Reader != null ? Reader.Line : "";
    }

    public uint GetParameterCount()
    {
        return Reader != null ? Reader.ParameterCount : 0;
    }

    public bool IsValueEmpty(uint index)
    {
        return Reader == null || Reader.IsEmpty(index);
    }

    public bool IsNumber(string? text)
    {
        return global::Liberty.Files.Ini.IniReader.IsNumber(text!);
    }

    public bool GetValueBool(uint index)
    {
        return Reader != null && Reader.GetBool(index);
    }

    public int GetValueInt(uint index)
    {
        return Reader != null ? Reader.GetInt(index) : 0;
    }

    public float GetValueFloat(uint index)
    {
        return Reader != null ? Reader.GetFloat(index) : 0.0f;
    }

    public string? GetValueString(uint index)
    {
        return Reader != null ? Reader.GetString(index) : "";
    }

    public string? GetValueString()
    {
        return Reader != null ? Reader.Value : "";
    }

    private static string s_emptyValue = "";

    public string? GetValueWstring()
    {
        return Reader != null ? Reader.Value : s_emptyValue;
    }

    public void GetState(IniFileReader.State state)
    {
        if (Reader != null)
        {
            Reader.GetState(state.Data);
        }
    }

    public void SetState(IniFileReader.State state)
    {
        if (Reader != null)
        {
            Reader.SetState(state.Data);
        }
    }
}
