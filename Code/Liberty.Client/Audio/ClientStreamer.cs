using Liberty.Audio;
using Liberty.Files;

namespace Liberty.Client.Audio;

public static class ClientStreamer
{
    internal static bool Started { get; set; }

    public static AudioStream? Open(string filename, bool play, bool loop)
    {
        if (!ClientStreamer.Started || filename == null)
        {
            return null;
        }
        byte[]? contents = DataFolder.ReadAllBytes(filename);
        if (contents == null || contents.Length == 0)
        {
            return null;
        }
        return Streamer.Open(contents, play, loop, filename);
    }
}
