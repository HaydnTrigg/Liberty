using Liberty.Client.Common;
using Liberty.Engine.Scene;

namespace Liberty.Client.Interface;

public class Accessory
{
    public void Set(AccessoryDescription source)
    {
        Mesh = source.GetMesh() ?? "";
        CharacterHardpoint = source.CharacterHardpoint ?? "";
        AccessoryHardpoint = source.AccessoryHardpoint ?? "";
    }

    public EngineInstance? Attach(EngineInstance? root)
    {
        EngineInstance? instance = ModelLoader.LoadInstance(Mesh, null, null, null);
        EngineInstance? part = null;
        bool connected = Hierarchy.FindHardpoint(root, CharacterHardpoint, ref part) &&
            EngineHost.Engine.Hardpoints.Connect(part, PartName.FromName(CharacterHardpoint), instance,
                PartName.FromName(AccessoryHardpoint)) == HardpointConnectResult.Ok;
        if (!connected)
        {
            Log.Warning(
                $"Accessory - connection failed! ({Mesh})  acc_hp='{AccessoryHardpoint}'  obj_hp='{CharacterHardpoint}'");
        }
        return instance;
    }

    public string Mesh = "";

    public string AccessoryHardpoint = "";

    public string CharacterHardpoint = "";
}
