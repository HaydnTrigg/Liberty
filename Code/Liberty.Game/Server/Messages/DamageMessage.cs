namespace Liberty.Game.Server.Messages;

public sealed class DamageMessage : ControllerMessage
{
    public DamageMessage()
    {
        Object = ObjectId.None;
        System = SystemId.None;
        Inflictor = ObjectId.None;
        EquipmentType = EquipType.None;
        GroupType = CollisionGroupType.None;
        Cause = DamageCause.Unknown;
        Damage = 0.0f;
        RelativeDamage = 0.0f;
        RelativeHealth = 0.0f;
    }

    public ObjectId Object;
    public SystemId System;
    public ObjectId Inflictor;

    public EquipType EquipmentType;

    public CollisionGroupType GroupType;

    public DamageCause Cause;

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
