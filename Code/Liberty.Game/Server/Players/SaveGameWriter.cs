using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Liberty.Game.Server.Players;

public class SaveGameWriter : ISave, global::System.IDisposable
{
    private readonly StreamWriter _stream;
    private bool _closed;
    private bool _flushFailed;

    private const int SaveBufferSize = 1 << 20;

    private SaveGameWriter(StreamWriter stream) => _stream = stream;

    public TextWriter File => _stream;

    public static SaveGameWriter? Open(string path)
    {
        try
        {
            FileStream file = new(path, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite);
            return new SaveGameWriter(new StreamWriter(file, Encoding.Latin1, SaveBufferSize) { NewLine = "\r\n" });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or
            NotSupportedException)
        {
            return null;
        }
    }

    public void Dispose() => Close();

    public void Close()
    {
        if (!_closed)
        {
            Failed();
            try
            {
                _stream.Dispose();
            }
            catch (IOException)
            {
            }
            _closed = true;
        }
    }

    public bool Failed()
    {
        if (_closed)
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
        _stream.Write(Encoding.Latin1.GetString(data[..size]).Replace("\n", "\r\n"));
    }

    public void WriteHeader(string? name)
    {
        _stream.WriteLine();
        _stream.WriteLine($"[{name}]");
    }

    public void WriteFloat(string? key, float value)
    {
        _stream.WriteLine($"{key} = {PlayerFiles.SaveNumber(value)}");
    }

    public void WriteUint(string? key, uint value)
    {
        _stream.WriteLine($"{key} = {value}");
    }

    public void WriteInt(string? key, int value)
    {
        _stream.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{key} = {value}"));
    }

    public void WriteString(string? key, string? value)
    {
        _stream.WriteLine($"{key} = {value}");
    }

    public void WriteLine(string? text)
    {
        _stream.WriteLine(text?.Replace("\n", "\r\n"));
    }
}
