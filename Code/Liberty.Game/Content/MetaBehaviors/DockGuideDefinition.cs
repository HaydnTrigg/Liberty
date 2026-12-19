using Liberty.Files.Ini;

namespace Liberty.Game.Content.MetaBehaviors;

public class DockGuideDefinition : GotoGuideDefinition
{
    public ObjectId DockTarget;

    public override void Read(IniReader ini)
    {
        Target = ini.GetString(0);
        float offsetZ = (float)ini.GetNumber(3);
        float offsetY = (float)ini.GetNumber(2);
        float offsetX = (float)ini.GetNumber(1);
        Offset = new Vector(offsetX, offsetY, offsetZ);
        DockTarget = ObjectId.FromNickname(ini.GetString(4));
        Radius = ini.GetFloat(5);
    }
}
