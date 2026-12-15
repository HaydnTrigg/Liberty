using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class Accessory
{
    public void Set(AccessoryDescription source)
    {
        Mesh = source.GetMesh() ?? "";
        CharacterHardpoint = source.GetCharacterHardpoint() ?? "";
        AccessoryHardpoint = source.GetAccessoryHardpoint() ?? "";
    }

    public int Attach(int root)
    {
        int instance = ModelLoader.LoadInstance(Mesh, null, null, null);
        int part = -1;
        bool connected = Hierarchy.FindHardpoint(root, CharacterHardpoint, ref part) &&
            EngineHost.Hardpoint.Connect(part, global::Liberty.Engine.Scene.PartName.FromName(CharacterHardpoint), instance,
                global::Liberty.Engine.Scene.PartName.FromName(AccessoryHardpoint)) == global::Liberty.Engine.Scene.HardpointConnectResult.Ok;
        if (!connected)
        {
            GameLog.Warning(
                $"Accessory - connection failed! ({Mesh})  acc_hp='{AccessoryHardpoint}'  obj_hp='{CharacterHardpoint}'");
        }
        return instance;
    }

    public string Mesh = "";

    public string AccessoryHardpoint = "";

    public string CharacterHardpoint = "";
}
