using Liberty.Client.Bases;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Common;

public class BatcherEventHandler : IMaterialBatcherCallback
{
    public virtual void BeginPrimitive(IBatchClient? client)
    {
        RenderHost.Pipeline.States.FogEnable = false;
        client?.Light();
    }

    public static void Enable()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.Sorting = true;
            RenderHost.Batcher.Callback = s_instance;
        }
    }

    public static void Disable()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.Flush(true);
            RenderHost.Batcher.Callback = null;
            RenderHost.Batcher.Sorting = false;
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

    internal static readonly BatcherEventHandler s_instance = new();
}
