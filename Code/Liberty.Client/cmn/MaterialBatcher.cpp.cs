
namespace Liberty.Client;
using static Liberty.Client.MaterialBatcher_cpp;

public partial class BatcherEventHandler : global::Liberty.Rendering.Materials.IMaterialBatcherCallback
{

    public virtual void BeginPrimitive(object? clientObject, object? clientRoom)
    {
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, 0u);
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
        if (ClientDALib.MaterialBatcher != null)
        {
            ClientDALib.MaterialBatcher.SetBinPriority(1, 1);
            ClientDALib.MaterialBatcher.Callback = batcherEvents;
        }
    }

    public static void BatcherEvents_Disable()
    {
        if (ClientDALib.MaterialBatcher != null)
        {
            ClientDALib.MaterialBatcher.Flush(true);
            ClientDALib.MaterialBatcher.Callback = null;
            ClientDALib.MaterialBatcher.SetBinPriority(1, -1);
        }
    }

    public static void BatcherEvents_SetObject(RoomObject? room, SupportObject? @object)
    {
        if (ClientDALib.MaterialBatcher != null)
        {
            ClientDALib.MaterialBatcher.ClientObject = @object;
            ClientDALib.MaterialBatcher.ClientRoom = room;
        }
    }

    public static void BatcherEvents_ClearObject()
    {
        if (ClientDALib.MaterialBatcher != null)
        {
            ClientDALib.MaterialBatcher.ClientObject = null;
            ClientDALib.MaterialBatcher.ClientRoom = null;
        }
    }
}

internal static partial class MaterialBatcher_cpp
{
    internal static BatcherEventHandler batcherEvents = new();
}
