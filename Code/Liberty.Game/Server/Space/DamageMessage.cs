namespace Liberty.Game.Server.Space;

public class DamageMessage
{
    public DamageMessage()
    {
        Object = 0;
        System = 0;
        Inflictor = 0;
        EquipmentType = EquipType.None;
        GroupType = 0;
        Cause = 0;
        Damage = 0.0f;
        RelativeDamage = 0.0f;
        RelativeHealth = 0.0f;
    }

    public uint Object;
    public uint System;
    public uint Inflictor;

    public EquipType EquipmentType;

    public uint GroupType;

    public uint Cause;

    public float Damage;

    public float RelativeDamage;

    public float RelativeHealth;

    public DamageMessage Clone()
    {
        DamageMessage copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DamageMessage other)
    {
        Object = other.Object;
        System = other.System;
        Inflictor = other.Inflictor;
        EquipmentType = other.EquipmentType;
        GroupType = other.GroupType;
        Cause = other.Cause;
        Damage = other.Damage;
        RelativeDamage = other.RelativeDamage;
        RelativeHealth = other.RelativeHealth;
    }
}
