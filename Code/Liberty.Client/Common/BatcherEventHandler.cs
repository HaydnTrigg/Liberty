using Liberty.Client.Bases;

namespace Liberty.Client.Common;

public class BatcherEventHandler : global::Liberty.Rendering.Materials.IMaterialBatcherCallback
{
    public virtual void BeginPrimitive(object? clientObject, object? clientRoom)
    {
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, 0u);
        if (clientObject != null)
        {
            ((RoomObject)clientRoom!).LightObject((SupportObject)clientObject);
        }
        return;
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

    public static void SetObject(RoomObject? room, SupportObject? @object)
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.ClientObject = @object;
            RenderHost.Batcher.ClientRoom = room;
        }
    }

    public static void ClearObject()
    {
        if (RenderHost.Started)
        {
            RenderHost.Batcher.ClientObject = null;
            RenderHost.Batcher.ClientRoom = null;
        }
    }

    internal static BatcherEventHandler s_instance = new();
}
