using Liberty.Files.Ini;

namespace Liberty.Game.Server.Space;

public class MakeInvincibleAction : ServerFuseAction
{
    public MakeInvincibleAction()
    {
        TurnOn = true;
    }

    protected internal bool TurnOn;

    public override FuseAction Clone()
    {
        MakeInvincibleAction action = new MakeInvincibleAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    public override bool Read(IniReader ini)
    {
        while (ini.ReadValue())
        {
            if (!ReadFuseActionValue(ini) && ini.IsValue("turn_on"))
            {
                TurnOn = ini.GetBool(0);
            }
        }
        return true;
    }

    public override void Trigger(ObjectId @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            Invulnerability invulnerability = default;
            invulnerability.Id = InvincibilityReason.Fuse;
            invulnerability.Invulnerable = TurnOn;
            invulnerability.PlayerProof = TurnOn;
            invulnerability.MaxHitPointsLoss = TurnOn ? 0.0f : 1.0f;
            RequiredOwner.SetInvulnerability(invulnerability);
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(MakeInvincibleAction other)
    {
        base.CopyArchetypeProperties(other);
        TurnOn = other.TurnOn;
    }
}
