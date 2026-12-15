using System;
using System.Collections.Generic;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public class WeaponGroups
{
    public EquippedObject? GetEquippedObject()
    {
        SpaceObject? @object = Ship.Get();
        return @object != null ? EquippedObject.Cast(@object.GetCommonObject()) : null;
    }

    public void DeleteGroups()
    {
        Groups.Clear();
    }

    public Watcher<SpaceObject> Ship = new();
    public List<WeaponGroup> Groups = [];
    public string ServerText = "";
    public int Current;

    public WeaponGroups()
    {
        Current = 0;
    }

    public void SetShip(SpaceObject? @object)
    {
        Ship.CopyFrom(@object);
    }

    public int Find(int id)
    {
        int count = Groups.Count;
        for (int groupIndex = 0; groupIndex < count; groupIndex++)
        {
            if (Groups[groupIndex].Id == id)
            {
                return groupIndex;
            }
        }
        return -1;
    }

    public void Store(int id)
    {
        WeaponGroup? group = null;
        int index = Find(id);
        if (index != -1)
        {
            group = Groups[index];
            group.Hardpoints.Clear();
        }
        else
        {
            group = new WeaponGroup();
            group.Id = id;
            Groups.Add(group);
        }

        EquippedObject? equipped = GetEquippedObject();
        if (equipped != null)
        {
            EquipTraverser traverser = new(EquipType.Launchers);
            for (Equip? equipment = equipped.EquipManager.Traverse(traverser); equipment != null; equipment = equipped.EquipManager.Traverse(traverser))
            {
                if (equipment.IsActive())
                {
                    CacheString hardpoint = ((ExternalEquip)equipment).GetParentHardpointName();
                    group.Hardpoints.Add(hardpoint.Value);
                }
            }
        }
        Send();
    }

    public int GetWeapons(int id, global::System.Span<ushort> ids, int max)
    {
        int index = Find(id);
        if (index == -1)
        {
            return 0;
        }

        int count = 0;
        WeaponGroup? group = Groups[index];
        EquippedObject? equipped = GetEquippedObject();
        if (equipped != null)
        {
            EquipTraverser traverser = new(EquipType.Launchers);
            for (Equip? equipment = equipped.EquipManager.Traverse(traverser); equipment != null && count < max; equipment = equipped.EquipManager.Traverse(traverser))
            {
                CacheString hardpoint = ((ExternalEquip)equipment).GetParentHardpointName();
                if (HasHardpoint(group, hardpoint.Value))
                {
                    ids[count++] = equipment.GetId();
                }
            }
        }
        return count;
    }

    public void Activate(int id)
    {
        EquippedObject? equipped = GetEquippedObject();
        if (equipped == null)
        {
            return;
        }

        int index = Find(id);
        WeaponGroup? group = index != -1 ? Groups[index] : null;

        EquipTraverser traverser = new(EquipType.Launchers);
        for (Equip? equipment = equipped.EquipManager.Traverse(traverser); equipment != null; equipment = equipped.EquipManager.Traverse(traverser))
        {
            if (group == null)
            {
                if (equipment.IsActive())
                {
                    ToggleEquipment(equipment);
                }
                continue;
            }

            CacheString hardpoint = ((ExternalEquip)equipment).GetParentHardpointName();
            if (equipment.IsActive() != HasHardpoint(group, hardpoint.Value))
            {
                ToggleEquipment(equipment);

                SpaceObject? grouped = Ship.Get();
                if (equipment.IsActive() && GunEquip.Cast(equipment) != null && grouped != null)
                {
                    Ship playerShip = (Liberty.Game.Common.Ship)equipped;
                    ushort gun = equipment.GetId();
                    grouped.SetGunTarget(gun, playerShip.GetTarget(), playerShip.GetSubTarget(), Player.ClientId);
                }
            }
        }
    }

    public void Send()
    {
        ServerText = "";
        foreach (WeaponGroup group in Groups)
        {
            foreach (string hardpoint in group.Hardpoints)
            {
                ServerText += $"wg = {group.Id}, {hardpoint}\n";
            }
        }
        ServerText += "\n";
        ClientMain.Server.SetWeaponGroup(Player.ClientId, ServerText);
    }

    public void SetFromServerText(string lines)
    {
        DeleteGroups();

        int position = 0;
        int size = lines.Length;

        while (position < size)
        {
            while (position < size && !(lines[position] >= '0' && lines[position] <= '9'))
            {
                if (lines[position] < ' ')
                {
                    return;
                }
                position++;
            }

            int id = 0;
            while (position < size && lines[position] >= '0' && lines[position] <= '9')
            {
                id = id * 10 + lines[position] - '0';
                position++;
            }

            while (position < size && lines[position] != ',')
            {
                if (lines[position] < ' ')
                {
                    return;
                }
                position++;
            }
            while (position < size && (lines[position] == ',' || lines[position] == ' '))
            {
                position++;
            }

            string hardpoint = "";
            while (position < size && lines[position] >= ' ')
            {
                if (lines[position] != ' ')
                {
                    hardpoint += lines[position];
                }
                position++;
            }
            while (position < size && lines[position] < ' ')
            {
                position++;
            }

            WeaponGroup? group = null;
            int index = Find(id);
            if (index != -1)
            {
                group = Groups[index];
            }
            else
            {
                group = new WeaponGroup();
                group.Id = id;
                Groups.Add(group);
            }
            group.Hardpoints.Add(hardpoint);
        }
    }

    public int GetCurrent()
    {
        return Current;
    }

    public void SetCurrent(int id)
    {
        Current = id;
    }

    public void Clear()
    {
        DeleteGroups();
        Send();
    }

    public void AddWeapon(int id, string hardpoint)
    {
        int index = Find(id);
        if (index == -1)
        {
            return;
        }

        WeaponGroup group = Groups[index];
        if (HasHardpoint(group, hardpoint))
        {
            return;
        }
        group.Hardpoints.Add(hardpoint);
        Send();
    }

    public void RemoveWeapon(string? hardpoint)
    {
        foreach (WeaponGroup group in Groups)
        {
            group.Hardpoints.RemoveAll(name => string.Equals(name, hardpoint, StringComparison.OrdinalIgnoreCase));
        }
        Send();
    }

    internal static bool HasHardpoint(WeaponGroup group, string hardpoint)
    {
        foreach (string name in group.Hardpoints)
        {
            if (string.Equals(name, hardpoint, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    internal static void ToggleEquipment(Equip equipment)
    {
        ShipKeyCommand command = new();
        command.Event = UserCommand.ActivateItem;
        command.Equipment = equipment.GetId();
        command.Mode = ActivateMode.Toggle;
        Space.HandleKeyCommand(command);
    }

    public static WeaponGroups Instance = new();
}
