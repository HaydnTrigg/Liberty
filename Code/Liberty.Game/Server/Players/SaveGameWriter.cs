using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Liberty.Game.Server.Players;

public class SaveGameWriter : ISave, global::System.IDisposable
{
    public void Dispose() => Delete();

    public TextWriter? File()
    {
        return _stream;
    }

    private StreamWriter? _stream;
    private bool _flushFailed;

    private const int SaveBufferSize = 1 << 20;

    protected virtual void Destruct()
    {
        Close();
    }

    public void Delete() => Destruct();

    public bool Open(string? path)
    {
        Close();
        try
        {
            FileStream file = new(path!, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
            _stream = new StreamWriter(file, Encoding.Latin1, SaveBufferSize) { NewLine = "\r\n" };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or
            NotSupportedException)
        {
            return false;
        }
        _flushFailed = false;
        return true;
    }

    public void Close()
    {
        if (_stream != null)
        {
            Failed();
            try
            {
                _stream.Dispose();
            }
            catch (IOException)
            {
            }
            _stream = null;
        }
    }

    public bool Failed()
    {
        if (_stream == null)
        {
            return false;
        }
        try
        {
            _stream.Flush();
        }
        catch (IOException)
        {
            _flushFailed = true;
        }
        return _flushFailed;
    }

    public void WriteData(global::System.ReadOnlySpan<byte> data, int size)
    {
        _stream!.Write(Encoding.Latin1.GetString(data[..size]).Replace("\n", "\r\n"));
    }

    public object? GetHandle()
    {
        return _stream;
    }

    public void WriteHeader(string? name)
    {
        _stream!.WriteLine();
        _stream.WriteLine($"[{name}]");
    }

    public void WriteFloat(string? key, float value)
    {
        _stream!.WriteLine($"{key} = {PlayerFiles.SaveNumber(value)}");
    }

    public void WriteUint(string? key, uint value)
    {
        _stream!.WriteLine($"{key} = {value}");
    }

    public void WriteInt(string? key, int value)
    {
        _stream!.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{key} = {value}"));
    }

    public void WriteString(string? key, string? value)
    {
        _stream!.WriteLine($"{key} = {value}");
    }

    public void WriteLine(string? text)
    {
        _stream!.WriteLine(text?.Replace("\n", "\r\n"));
    }
}
