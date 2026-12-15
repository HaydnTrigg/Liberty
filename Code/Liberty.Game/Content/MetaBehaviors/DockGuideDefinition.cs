namespace Liberty.Game.Content.MetaBehaviors;

public class DockGuideDefinition : GotoGuideDefinition
{
    public ObjectId DockTarget;

    public override void Read(IniFileReader ini)
    {
        Target = ini.GetValueString(0);
        float offsetZ = (float)ini.GetValueNumber(3);
        float offsetY = (float)ini.GetValueNumber(2);
        float offsetX = (float)ini.GetValueNumber(1);
        Offset = new Vector(offsetX, offsetY, offsetZ);
        DockTarget = ObjectId.FromNickname(ini.GetValueString(4));
        Radius = ini.GetValueFloat(5);
    }
}
