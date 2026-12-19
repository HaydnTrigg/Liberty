using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public class IniFileReader : IniReader
{
    public class State
    {
        public IniPosition Data = IniPosition.Start;
    }

    public string GetName() => FileName;

    public Vector GetVector() => new(GetFloat(0), GetFloat(1), GetFloat(2));

    public double GetValueNumber(uint index) => GetFloat(index);

    public string GetValueText() => Value;

    public string GetIndexedValue(uint index) => GetString(index);

    public new bool Open(string path)
    {
        LoadingProgress.Refresh();
        return base.Open(path);
    }

    public void OpenMemory(ReadOnlySpan<byte> memory, uint size) => Open(memory[..(int)size]);

    public new bool IsEnd() => base.IsEnd;

    public string GetValueName() => Name;

    public string GetLine() => Line;

    public bool IsValueEmpty(uint index) => IsEmpty(index);

    public bool IsNumber(string text) => Numbers.IsNumber(text);

    public bool GetValueBool(uint index) => GetBool(index);

    public int GetValueInt(uint index) => GetInt(index);

    public float GetValueFloat(uint index) => GetFloat(index);

    public string GetValueString(uint index) => GetString(index);

    public string GetValueString() => Value;

    public string GetValueWstring() => Value;

    public void GetState(State state) => state.Data = Position;

    public void SetState(State state) => Position = state.Data;
}
