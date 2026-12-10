using System;
using System.IO;

namespace Liberty.Game.Runtime;

public sealed class CFile
{
    public const int EOF = -1;

    public const int SEEK_SET = 0;

    public const int SEEK_CUR = 1;

    public const int SEEK_END = 2;

    private const byte ControlZ = 0x1A;

    private readonly FileStream stream;
    private readonly bool text;
    private readonly bool append;
    private bool error;

    private CFile(FileStream stream, bool text, bool append)
    {
        this.stream = stream;
        this.text = text;
        this.append = append;
    }

    public static CFile? fopen(string? path, string mode)
    {
        if (string.IsNullOrEmpty(path) || mode.Length == 0)
        {
            return null;
        }
        bool update = mode.Contains('+');
        (FileMode fileMode, FileAccess access) = mode[0] switch
        {
            'r' => (FileMode.Open, update ? FileAccess.ReadWrite : FileAccess.Read),
            'w' => (FileMode.Create, update ? FileAccess.ReadWrite : FileAccess.Write),
            'a' => (FileMode.OpenOrCreate, update ? FileAccess.ReadWrite : FileAccess.Write),
            _ => (FileMode.Open, (FileAccess)0),
        };
        if (access == 0)
        {
            return null;
        }
        try
        {
            FileStream stream = new(path, fileMode, access, FileShare.ReadWrite);
            return new CFile(stream, !mode.Contains('b'), mode[0] == 'a');
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or
            NotSupportedException)
        {
            return null;
        }
    }

    public static CFile? _wfopen(string? path, string mode) => fopen(path, mode);

    public static int fclose(CFile file)
    {
        int result = fflush(file);
        file.stream.Dispose();
        return result;
    }

    public static int fflush(CFile file)
    {
        try
        {
            file.stream.Flush();
            return file.error ? EOF : 0;
        }
        catch (IOException)
        {
            file.error = true;
            return EOF;
        }
    }

    public static int ferror(CFile file) => file.error ? 1 : 0;

    public static int fprintf(CFile file, string format, params object?[] args)
    {
        byte[] bytes = CRuntime.Ansi(CFormat.Sprintf(format, args));
        return file.Write(bytes) ? bytes.Length : EOF;
    }

    public static int vfprintf(CFile file, string format, params object?[] args) => fprintf(file, format, args);

    public static int fputs(string text, CFile file) => file.Write(CRuntime.Ansi(text)) ? 0 : EOF;

    public static int fputc(int c, CFile file) => file.Write([unchecked((byte)c)]) ? c & 0xFF : EOF;

    public static int fgetc(CFile file) => file.ReadByte();

    public static int fread(Span<byte> buffer, int size, int count, CFile file)
    {
        if (size <= 0 || count <= 0)
        {
            return 0;
        }
        int total = Math.Min(size * count, buffer.Length);
        int read = 0;
        while (read < total)
        {
            int b = file.ReadByte();
            if (b == EOF)
            {
                break;
            }
            buffer[read++] = (byte)b;
        }
        return read / size;
    }

    public static int fwrite(ReadOnlySpan<byte> buffer, int size, int count, CFile file)
    {
        if (size <= 0 || count <= 0)
        {
            return 0;
        }
        return file.Write(buffer[..Math.Min(size * count, buffer.Length)]) ? count : 0;
    }

    public static int fseek(CFile file, int offset, int origin)
    {
        try
        {
            SeekOrigin seekOrigin = origin switch
            {
                SEEK_SET => SeekOrigin.Begin,
                SEEK_CUR => SeekOrigin.Current,
                SEEK_END => SeekOrigin.End,
                _ => throw new ArgumentException(null, nameof(origin)),
            };
            file.stream.Seek(offset, seekOrigin);
            return 0;
        }
        catch (Exception exception) when (exception is IOException or ArgumentException)
        {
            return -1;
        }
    }

    public static int ftell(CFile file) => unchecked((int)file.stream.Position);

    private bool Write(ReadOnlySpan<byte> bytes)
    {
        try
        {
            if (append)
            {
                stream.Seek(0, SeekOrigin.End);
            }
            if (!text)
            {
                stream.Write(bytes);
                return true;
            }
            int start = 0;
            for (int index = 0; index < bytes.Length; index++)
            {
                if (bytes[index] == (byte)'\n')
                {
                    stream.Write(bytes[start..index]);
                    stream.Write("\r\n"u8);
                    start = index + 1;
                }
            }
            stream.Write(bytes[start..]);
            return true;
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException)
        {
            error = true;
            return false;
        }
    }

    private int ReadByte()
    {
        try
        {
            int b = stream.ReadByte();
            if (!text || b < 0)
            {
                return b < 0 ? EOF : b;
            }
            if (b == ControlZ)
            {
                stream.Seek(-1, SeekOrigin.Current);
                return EOF;
            }
            if (b == '\r')
            {
                int next = stream.ReadByte();
                if (next == '\n')
                {
                    return '\n';
                }
                if (next >= 0)
                {
                    stream.Seek(-1, SeekOrigin.Current);
                }
            }
            return b;
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException)
        {
            error = true;
            return EOF;
        }
    }
}
