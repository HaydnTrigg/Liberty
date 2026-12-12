using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class HealthDecreasedCondition : TriggerCondition
{
    public HealthDecreasedCondition(MissionBase? mission) : base(mission)
    {
        Object = "";
        Attacker = "";
        ObjectId = 0;
        AttackerId = 0;
    }

    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Attacker { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float RelativeHealth;

    public uint ObjectId;

    public uint AttackerId;

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        RelativeHealth = ini.GetValueFloat(1);
        if (!ini.IsValueEmpty(2))
        {
            Attacker = ini.GetValueString(2);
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

    public override bool Test(int @event, object? data)
    {
        if (data != null)
        {
            DamageMessage damage = (DamageMessage)data;
            bool missing = false;

            if (NicknameId.IsNull(ObjectId) && Object.Length != 0)
            {
                ObjectId = Mission.FindObjectId(Object);
                if (NicknameId.IsNull(ObjectId))
                {
                    missing = true;
                }
            }

            if (NicknameId.IsNull(AttackerId) && Attacker.Length != 0)
            {
                AttackerId = Mission.FindObjectId(Attacker);
                if (NicknameId.IsNull(AttackerId))
                {
                    missing = true;
                }
            }

            return !missing && ObjectId == damage.Object && damage.EquipmentType == EquipType.None && damage.GroupType == 0 &&
                damage.RelativeHealth <= RelativeHealth && (Attacker.Length == 0 || AttackerId == damage.Inflictor);
        }

        if (Object.Length != 0 && Attacker.Length == 0 && ContentPlayer.Find(Mission.OwnerClient) != null && Mission.OwnerPlayer.Ship != null)
        {
            ObjectId = Mission.FindObjectId(Object);
            if (!NicknameId.IsNull(ObjectId))
            {
                float relative = 0.0f;

                SpaceObjects.GetRelativeHealth(ObjectId, ref relative);
                return relative <= RelativeHealth;
            }
        }
        return false;
    }
}
