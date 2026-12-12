namespace Liberty.Client.Common;

public struct TextSize
{
    public TextSize()
    {
    }

    public TextSize(uint width, uint height)
    {
        this.Width = width;
        this.Height = height;
    }

    public uint Width = 0;
    public uint Height = 0;
}
