
namespace Liberty.Client;
using static Liberty.Client.MaterialBatcher_cpp;

public partial class BatcherEventHandler : global::Liberty.Rendering.Materials.IMaterialBatcherCallback
{

    public virtual void BeginBin(uint bin)
    {
        return;
    }

    public virtual void EndBin(uint bin)
    {
        return;
    }

    public virtual void BeginPrimitive(global::Liberty.Rendering.Materials.IMaterial material, object? @object, object? room)
    {
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, 0u);
        if (@object != null)
        {
            ((RoomObject)room!).light_object((SupportObject)@object);
        }
        return;
    }

    public virtual void EndPrimitive(global::Liberty.Rendering.Materials.IMaterial material, object? value0, object? value1)
    {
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
            ClientDALib.MaterialBatcher.ClientValue0 = @object;
            ClientDALib.MaterialBatcher.ClientValue1 = room;
        }
    }

    public static void BatcherEvents_ClearObject()
    {
        if (ClientDALib.MaterialBatcher != null)
        {
            ClientDALib.MaterialBatcher.ClientValue0 = null;
            ClientDALib.MaterialBatcher.ClientValue1 = null;
        }
    }
}

internal static partial class MaterialBatcher_cpp
{
    internal static BatcherEventHandler batcherEvents = new();
}
