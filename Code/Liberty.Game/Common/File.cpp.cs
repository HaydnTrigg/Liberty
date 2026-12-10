using static Liberty.Game.Common.File_cpp;

namespace Liberty.Game.Common;

public partial class File
{
    public File()
    {
        name = "";
        fp = null;
        length = 0;
        offset = 0;
    }

    protected virtual void Destruct()
    {
        close();
    }

    public void Delete() => Destruct();

    public bool open(string? file_name)
    {
        if (file_name != null && file_name.Length != 0 && set_name(file_name))
        {
            fp = CFile.fopen(name, "rb");
            if (fp != null)
            {
                get_info();
            }
        }
        return is_open();
    }

    public void close()
    {
        if (fp != null)
        {
            CFile.fclose(fp);
            fp = null;
        }
    }

    public void get_info()
    {
        CFile.fseek(fp!, 0, CFile.SEEK_END);
        length = CFile.ftell(fp!);
        offset = 0;
        CFile.fseek(fp!, 0, CFile.SEEK_SET);
    }

    public int seek(int position)
    {
        if (position == -1)
        {
            return offset;
        }
        if (position != offset)
        {
            set_offset(position);
        }
        if (fp != null && CFile.fseek(fp, offset, CFile.SEEK_SET) == 0)
        {
            return offset;
        }
        return 0;
    }

    public int read(global::System.Span<byte> data, int data_size)
    {
        if (fp == null)
        {
            return 0;
        }
        return CFile.fread(data, 1, data_size, fp);
    }

    public int read_line(ref string line, int size)
    {
        int count = 0;
        if (fp != null && !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref line) && size > 0)
        {
            byte[] bytes = new byte[size];
            int c = 0;
            int max = size - 1;
            while (count < max)
            {
                c = CFile.fgetc(fp);
                if (c == CFile.EOF || c == '\r' || c == '\n')
                {
                    break;
                }
                bytes[count++] = (byte)c;
            }
            if (c == CFile.EOF && count == 0)
            {
                return 0;
            }
            bytes[count++] = 0;
            line = CRuntime.FromAnsi(bytes);
            if (c == '\r' && CFile.fgetc(fp) != '\n')
            {
                CFile.fseek(fp, -1, CFile.SEEK_CUR);
            }
            offset = CFile.ftell(fp);
        }
        return count;
    }
}

internal static partial class File_cpp
{
}
