
namespace Liberty.Game.Common;

public partial class File
{
    public int read(global::System.Span<byte> data, int position, int data_size)
    {
        seek(position);
        return read(data, data_size);
    }

    public int eof()
    {
        return offset >= length ? 1 : 0;
    }

    public int get_length()
    {
        return length;
    }

    public string? get_name()
    {
        return name;
    }

    public bool is_open()
    {
        return fp != null;
    }

    public bool set_name(string? file_name)
    {
        if (file_name!.Length >= 128)
        {
            return false;
        }
        name = file_name;
        return true;
    }

    public int set_offset(int position)
    {
        if (position >= 0 && position <= length)
        {
            offset = position;
        }
        return offset;
    }

    public int tell()
    {
        return offset;
    }

    public string name = "";
    public CFile? fp;
    public int offset;
    public int length;
}
