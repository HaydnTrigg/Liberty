
using System;
namespace Liberty.Client;
using static Liberty.Client.WeaponGroups_cpp;

public partial class WeaponGroups
{
    public WeaponGroups()
    {
        current = 0;
    }

    public void set_ship(IObjRW? @object)
    {
        ship.CopyFrom(@object);
    }

    public int find(int id)
    {
        int count = groups.Count;
        for (int i = 0; i < count; i++)
        {
            if (groups[i]!.id == id)
            {
                return i;
            }
        }
        return -1;
    }

    public void store(int id)
    {
        WeaponGroup? group = null;
        int index = find(id);
        if (index != -1)
        {
            group = groups[index];
            group!.hardpoints.Clear();
        }
        else
        {
            group = new WeaponGroup();
            group.id = id;
            groups.Add(group);
        }

        CEqObj? eqobj = get_eqobj();
        if (eqobj != null)
        {
            CEquipTraverser traverser = new(EquipType.LAUNCHERS);
            for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
            {
                if (equip.IsActive())
                {
                    CacheString hardpoint = ((CExternalEquip)equip).GetParentHPName();
                    group.hardpoints.Add(hardpoint.value);
                }
            }
        }
        send();
    }

    public int get_weapons(int id, global::System.Span<ushort> ids, int max)
    {
        int index = find(id);
        if (index == -1)
        {
            return 0;
        }

        int count = 0;
        WeaponGroup? group = groups[index];
        CEqObj? eqobj = get_eqobj();
        if (eqobj != null)
        {
            CEquipTraverser traverser = new(EquipType.LAUNCHERS);
            for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null && count < max; equip = eqobj.equipManager.Traverse(traverser))
            {
                CacheString hardpoint = ((CExternalEquip)equip).GetParentHPName();
                if (HasHardpoint(group, hardpoint.value))
                {
                    ids[count++] = equip.GetID();
                }
            }
        }
        return count;
    }

    public void activate(int id)
    {
        CEqObj? eqobj = get_eqobj();
        if (eqobj == null)
        {
            return;
        }

        int index = find(id);
        WeaponGroup? group = index != -1 ? groups[index] : null;

        CEquipTraverser traverser = new(EquipType.LAUNCHERS);
        for (CEquip? equip = eqobj.equipManager.Traverse(traverser); equip != null; equip = eqobj.equipManager.Traverse(traverser))
        {
            if (group == null)
            {
                if (equip.IsActive())
                {
                    ToggleEquipment(equip);
                }
                continue;
            }

            CacheString hardpoint = ((CExternalEquip)equip).GetParentHPName();
            if (equip.IsActive() != HasHardpoint(group, hardpoint.value))
            {
                ToggleEquipment(equip);

                if (equip.IsActive() && CEGun.cast(equip) != null && ship.get() != null)
                {
                    CShip? cship = CShip.cast(eqobj);
                    ushort gun = equip.GetID();
                    ship.get()!.set_gun_target(gun, cship!.get_target(), cship.get_sub_target(), (int)clientID);
                }
            }
        }
    }

    public void send()
    {
        text = "";
        foreach (WeaponGroup? group in groups)
        {
            foreach (string hardpoint in group!.hardpoints)
            {
                text += $"wg = {group.id}, {hardpoint}\n";
            }
        }
        text += "\n";
        Globals.g_pServer.SetWeaponGroup(clientID, text);
    }

    public void set(string lines)
    {
        delete_groups();

        int i = 0;
        int size = lines.Length;

        while (i < size)
        {
            while (i < size && !(lines[i] >= '0' && lines[i] <= '9'))
            {
                if (lines[i] < ' ')
                {
                    return;
                }
                i++;
            }

            int id = 0;
            while (i < size && lines[i] >= '0' && lines[i] <= '9')
            {
                id = id * 10 + lines[i] - '0';
                i++;
            }

            while (i < size && lines[i] != ',')
            {
                if (lines[i] < ' ')
                {
                    return;
                }
                i++;
            }
            while (i < size && (lines[i] == ',' || lines[i] == ' '))
            {
                i++;
            }

            string hardpoint = "";
            while (i < size && lines[i] >= ' ')
            {
                if (lines[i] != ' ')
                {
                    hardpoint += lines[i];
                }
                i++;
            }
            while (i < size && lines[i] < ' ')
            {
                i++;
            }

            WeaponGroup? group = null;
            int index = find(id);
            if (index != -1)
            {
                group = groups[index];
            }
            else
            {
                group = new WeaponGroup();
                group.id = id;
                groups.Add(group);
            }
            group!.hardpoints.Add(hardpoint);
        }
    }

    public int get_current()
    {
        return current;
    }

    public void set_current(int id)
    {
        current = id;
    }

    public void clear()
    {
        delete_groups();
        send();
    }

    public void add_weapon(int id, string? hardpoint)
    {
        int index = find(id);
        if (index == -1)
        {
            return;
        }

        WeaponGroup? group = groups[index];
        if (HasHardpoint(group, hardpoint))
        {
            return;
        }
        group!.hardpoints.Add(hardpoint!);
        send();
    }

    public void remove_weapon(string? hardpoint)
    {
        foreach (WeaponGroup? group in groups)
        {
            group!.hardpoints.RemoveAll(name => string.Equals(name, hardpoint, StringComparison.OrdinalIgnoreCase));
        }
        send();
    }
}

internal static partial class WeaponGroups_cpp
{
    internal static bool HasHardpoint(WeaponGroup? group, string? hardpoint)
    {
        foreach (string name in group!.hardpoints)
        {
            if (string.Equals(name, hardpoint, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    internal static void ToggleEquipment(CEquip? equip)
    {
        ShipKeyCommand command = new();
        command.@event = USER_ACTIVATE_ITEM;
        command.target = equip!.GetID();
        command.subTarget = ACTIVATE_TOGGLE;
        Space_KeyCommand(command);
    }
}
