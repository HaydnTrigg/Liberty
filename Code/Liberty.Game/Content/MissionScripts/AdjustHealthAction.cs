using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class AdjustHealthAction : TriggerAction
{
    public IdString Label = new();

    public float Amount;

    public AdjustHealthAction(MissionBase mission) : base(mission)
    {
        Amount = 0.0f;
    }

    public override void Read(IniFileReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetValueString(0));
        Amount = ini.GetValueFloat(1);
    }

    public override void Execute()
    {
        SortedDictionary<ObjectId, float> healths = new();

        for (LinkedListNode<ObjectId>? node = Mission.LabelObjects.First(Label.Id); node != null; node = node.Next)
        {
            float health = 0.0f;
            SpaceObjects.GetRelativeHealth(node.Value, ref health);
            health += Amount;
            if (health < 0.0f)
            {
                health = 0.0f;
            }
            else if (health > 1.0f)
            {
                health = 1.0f;
            }
            healths.TryAdd(node.Value, health);
        }

        foreach ((ObjectId objectId, float health) in healths)
        {
            SpaceObjects.SetRelativeHealth(objectId, health);
        }
    }
}
