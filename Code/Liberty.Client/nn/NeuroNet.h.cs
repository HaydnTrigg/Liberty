
namespace Liberty.Client;

public partial class WatchedObject : Watcher<Simple>
{
    public WatchedObject(Simple? @object = null) : base(@object)
    {
    }

    public bool Equal(WatchedObject other)
    {
        return get() == other.get();
    }

    public new WatchedObject Clone()
    {
        WatchedObject copy = new WatchedObject();
        copy.set(get());
        return copy;
    }

    public void CopyFrom(WatchedObject other)
    {
        base.CopyFrom(other);
    }
}

public static partial class Globals
{
    public static StdList<WatchedObject> watchedObjects = new(() => new WatchedObject());

    public static bool interfaceMoving = false;
    public static bool keepStoryObjectives = false;
    public static int neuroNetBufferSize = 4096;
    public static ushort[] neuroNetBuffer = new ushort[4096];
    public static ushort[] neuroNetText = new ushort[4096];

    public static string? NeuroNet_Buffer()
    {
        return NeuroNet_Read(neuroNetBuffer, 0);
    }

    public static string? NeuroNet_Text()
    {
        return NeuroNet_Read(neuroNetText, 0);
    }

    public static string NeuroNet_Read(ushort[] buffer, int offset)
    {
        return Text.FromWide(global::System.MemoryExtensions.AsSpan(buffer, offset));
    }

    public static void NeuroNet_Write(ushort[] buffer, int offset, int size, string? text)
    {
        string fitted = Text.Fit(text ?? "", size - 1);
        for (int i = 0; i < fitted.Length; i++)
        {
            buffer[offset + i] = fitted[i];
        }
        buffer[offset + fitted.Length] = 0;
    }
}
