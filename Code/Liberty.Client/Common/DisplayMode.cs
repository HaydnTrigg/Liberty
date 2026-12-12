namespace Liberty.Client.Common;

public class DisplayMode
{
    public DisplayMode()
    {
        ColorBpp = -1;
        DepthBpp = -1;
        StencilBpp = 0;
        PresentInterval = 1;
        BufferCount = 2;
        Flip = true;
        Fullscreen = false;
        Adapter = -1;
        Height = 0;
        Width = 0;
    }

    public int Adapter;
    public uint Width;
    public uint Height;

    public int ColorBpp;

    public int DepthBpp;

    public int StencilBpp;

    public int PresentInterval;

    public int BufferCount;

    public bool Flip;

    public bool Fullscreen;

    public DisplayMode Clone()
    {
        DisplayMode copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DisplayMode other)
    {
        Adapter = other.Adapter;
        Width = other.Width;
        Height = other.Height;
        ColorBpp = other.ColorBpp;
        DepthBpp = other.DepthBpp;
        StencilBpp = other.StencilBpp;
        PresentInterval = other.PresentInterval;
        BufferCount = other.BufferCount;
        Flip = other.Flip;
        Fullscreen = other.Fullscreen;
    }

    public void Parse(CommandLine commandLine)
    {
        for (uint wordIndex = 0; wordIndex < commandLine.Count; wordIndex++)
        {
            string word = commandLine.Words[wordIndex]!;
            if (!word.StartsWith('+') && !word.StartsWith('-'))
            {
                continue;
            }

            bool positive = word[0] != '-';
            char option = word.Length > 1 ? char.ToUpperInvariant(word[1]) : '\0';
            word = word.Substring(global::System.Math.Min(2, word.Length));

            switch (option)
            {
                case 'F':
                    Fullscreen = !positive;
                    break;

                case 'W':
                    Fullscreen = false;
                    break;

                case 'B':
                    Flip = !positive;
                    break;

                case 'M':
                    switch (LeadingNumber.Integer(word))
                    {
                        case 320:
                            Width = 320;
                            Height = 240;
                            break;

                        case 512:
                            Width = 512;
                            Height = 384;
                            break;

                        case 800:
                            Width = 800;
                            Height = 600;
                            break;

                        case 1024:
                            Width = 1024;
                            Height = 768;
                            break;

                        default:
                            Width = 640;
                            Height = 480;
                            break;
                    }
                    break;
            }
        }
    }
}
