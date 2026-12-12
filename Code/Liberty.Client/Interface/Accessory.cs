using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class Accessory
{
    public void Set(AccessoryDescription? source)
    {
        Mesh = source!.GetMesh() ?? "";
        CharacterHardpoint = source.GetCharacterHardpoint() ?? "";
        AccessoryHardpoint = source.GetAccessoryHardpoint() ?? "";
    }

    public int Attach(int root)
    {
        int instance = ModelLoader.LoadInstance(Mesh, null, null, null);
        int part = -1;
        int result = -1;
        if (Hierarchy.FindHardpoint(root, CharacterHardpoint, ref part))
        {
            result = EngineHost.Hardpoint.Connect(part, global::Liberty.Engine.Scene.PartName.FromName(CharacterHardpoint), instance,
                global::Liberty.Engine.Scene.PartName.FromName(AccessoryHardpoint));
        }
        if (result != 0)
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
