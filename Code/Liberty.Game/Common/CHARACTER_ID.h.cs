
namespace Liberty.Game.Common;

public partial struct CHARACTER_ID
{
    public const int MAX_FILE_NAME_LENGTH = 511;

    public CHARACTER_ID()
    {
        fileName = "";
    }

    public CHARACTER_ID(string? name)
    {
        string text = global::System.Text.Encoding.Latin1.GetString(global::System.Text.Encoding.Latin1.GetBytes(name ?? ""));
        int end = text.IndexOf('\0');
        if (end >= 0)
        {
            text = text.Substring(0, end);
        }
        fileName = text.Length > MAX_FILE_NAME_LENGTH ? text.Substring(0, MAX_FILE_NAME_LENGTH) : text;
    }

    public static CHARACTER_ID FromBytes(global::System.ReadOnlySpan<byte> bytes)
    {
        return new CHARACTER_ID(global::System.Text.Encoding.Latin1.GetString(bytes));
    }

    public readonly string file_name => fileName ?? "";

    public readonly byte[] GetBytes()
    {
        return global::System.Text.Encoding.Latin1.GetBytes(file_name);
    }

    public readonly bool is_valid()
    {
        return file_name.Length != 0;
    }

    public void invalidate()
    {
        fileName = "";
    }

    private string? fileName;
}
