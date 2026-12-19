using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class HealthDecreasedCondition : TriggerCondition
{
    public HealthDecreasedCondition(MissionBase mission) : base(mission)
    {
        Object = "";
        Attacker = "";
        ObjectId = ObjectId.None;
        AttackerId = ObjectId.None;
    }

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Attacker { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float RelativeHealth;

    public ObjectId ObjectId;

    public ObjectId AttackerId;

    public override void Read(IniReader ini)
    {
        Object = ini.GetString(0);
        RelativeHealth = ini.GetFloat(1);
        if (!ini.IsEmpty(2))
        {
            Attacker = ini.GetString(2);
        }
    }

    public override void Activate()
    {
        if (Object.Length != 0)
        {
            ObjectId = Mission.FindObjectId(Object);
        }
        if (Attacker.Length != 0)
        {
            AttackerId = Mission.FindObjectId(Attacker);
        }
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is DamageMessage damage)
        {
            bool missing = false;

            if (!ObjectId.IsValid && Object.Length != 0)
            {
                ObjectId = Mission.FindObjectId(Object);
                if (!ObjectId.IsValid)
                {
                    missing = true;
                }
            }

            if (!AttackerId.IsValid && Attacker.Length != 0)
            {
                AttackerId = Mission.FindObjectId(Attacker);
                if (!AttackerId.IsValid)
                {
                    missing = true;
                }
            }

            return !missing && ObjectId == damage.Object && damage.EquipmentType == EquipType.None && damage.GroupType == CollisionGroupType.None &&
                damage.RelativeHealth <= RelativeHealth && (Attacker.Length == 0 || AttackerId == damage.Inflictor);
        }

        if (Object.Length != 0 && Attacker.Length == 0 && ContentPlayer.Find(Mission.OwnerClient) != null && Mission.RequiredOwnerPlayer.Ship != null)
        {
            ObjectId = Mission.FindObjectId(Object);
            if (ObjectId.IsValid)
            {
                float relative = 0.0f;

                SpaceObjects.GetRelativeHealth(ObjectId, ref relative);
                return relative <= RelativeHealth;
            }
        }
        return false;
    }
}
