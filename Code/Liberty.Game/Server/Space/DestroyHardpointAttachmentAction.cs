using System;

namespace Liberty.Game.Server.Space;

public class DestroyHardpointAttachmentAction : ServerFuseAction
{
    public DestroyHardpointAttachmentAction()
    {
        Fate = DamageEntry.SubObjectFate.Alive;
    }

    protected internal CacheString Hardpoint = new();
    protected internal DamageEntry.SubObjectFate Fate;

    public override FuseAction Clone()
    {
        DestroyHardpointAttachmentAction action = new DestroyHardpointAttachmentAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.IsValue("hardpoint"))
            {
                Hardpoint = new CacheString(ini.GetValueString());
            }
            else if (ini.IsValue("fate"))
            {
                ReadFate(ini.GetValueString(), ref Fate, true);
            }
        }
        return true;
    }

    public override void Trigger(ObjectId @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            if (string.Equals(Hardpoint, s_randomName, StringComparison.OrdinalIgnoreCase))
            {
                EquippedObject equippedObject = RequiredOwner.CommonEquippedObject();
                int count = 0;
                foreach (Equip equipment in equippedObject.EquipManager.Equipment(EquipType.Attached))
                {
                    if (!equipment.IsDestroyed())
                    {
                        count++;
                    }
                }

                if (count != 0)
                {
                    int pick = GameRandom.Next(count);
                    count = 0;
                    foreach (Equip equipment in equippedObject.EquipManager.Equipment(EquipType.Attached))
                    {
                        if (++count == pick)
                        {
                            Hardpoint = ((ExternalEquip)equipment).GetParentHardpointName();
                            break;
                        }
                    }
                }
                else
                {
                    Hardpoint.Clear();
                }
            }

            if (!string.IsNullOrEmpty(Hardpoint.Value))
            {
                DamageList damage = FuseDamage(@object, GetInflictorPlayer(@object));
                RequiredOwner.DestroyHardpointAttachment(Hardpoint, Fate, damage);
                RequiredOwner.ApplyDamageList(damage);
            }
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(DestroyHardpointAttachmentAction other)
    {
        base.CopyArchetypeProperties(other);
        Hardpoint = other.Hardpoint;
        Fate = other.Fate;
    }
}
