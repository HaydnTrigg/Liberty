using Liberty.Client.Bases;

namespace Liberty.Client.Common;

public class BatcherEventHandler : global::Liberty.Rendering.Materials.IMaterialBatcherCallback
{
    public virtual void BeginPrimitive(global::Liberty.Rendering.Materials.IBatchClient? client)
    {
        RenderHost.Pipeline.SetFogEnable(false);
        client?.Light();
    }

    public static void Enable()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.SetBinPriority(1, 1);
            RenderHost.Batcher.Callback = s_instance;
        }
    }

    public static void Disable()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.Flush(true);
            RenderHost.Batcher.Callback = null;
            RenderHost.Batcher.SetBinPriority(1, -1);
        }
    }

    public static void SetObject(RoomObject room, SupportObject? @object)
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.Client = @object == null ? null : new RoomDraw(room, @object);
        }
    }

    public static void ClearObject()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.Client = null;
        }
    }

    internal static BatcherEventHandler s_instance = new();
}
