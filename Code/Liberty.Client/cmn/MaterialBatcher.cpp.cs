
namespace Liberty.Client;
using static Liberty.Client.MaterialBatcher_cpp;

public partial class BatcherEventHandler : global::Liberty.Rendering.Materials.IMaterialBatcherCallback
{

    public virtual void BeginPrimitive(object? clientObject, object? clientRoom)
    {
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, 0u);
        if (clientObject != null)
        {
            ((RoomObject)clientRoom!).light_object((SupportObject)clientObject);
        }
        return;
    }
}

public static partial class Globals
{
    public static void BatcherEvents_Enable()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.SetBinPriority(1, 1);
            RenderHost.Batcher.Callback = batcherEvents;
        }
    }

    public static void BatcherEvents_Disable()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.Flush(true);
            RenderHost.Batcher.Callback = null;
            RenderHost.Batcher.SetBinPriority(1, -1);
        }
    }

    public static void BatcherEvents_SetObject(RoomObject? room, SupportObject? @object)
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.ClientObject = @object;
            RenderHost.Batcher.ClientRoom = room;
        }
    }

    public static void BatcherEvents_ClearObject()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.ClientObject = null;
            RenderHost.Batcher.ClientRoom = null;
        }
    }
}

internal static partial class MaterialBatcher_cpp
{
    internal static BatcherEventHandler batcherEvents = new();
}
