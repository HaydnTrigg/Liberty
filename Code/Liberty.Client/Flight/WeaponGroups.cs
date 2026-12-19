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

    public void DeleteGroups() => Groups.Clear();

    public readonly Watcher<SpaceObject> Ship = new();
    public readonly List<WeaponGroup> Groups = [];
    public string ServerText = "";
    public int Current;

    public WeaponGroups() => Current = 0;

    public void SetShip(SpaceObject? @object) => Ship.CopyFrom(@object);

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

        if (GetEquippedObject() is { } equipped)
        {
            foreach (Equip equipment in equipped.EquipManager.Equipment(EquipType.Launchers))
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

    public int GetWeapons(int id, Span<ushort> ids, int max)
    {
        int index = Find(id);
        if (index == -1)
        {
            return 0;
        }

        int count = 0;
        WeaponGroup? group = Groups[index];
        if (GetEquippedObject() is { } equipped)
        {
            foreach (Equip equipment in equipped.EquipManager.Equipment(EquipType.Launchers))
            {
                if (count >= max)
                {
                    break;
                }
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
        if (GetEquippedObject() is not { } equipped)
        {
            return;
        }

        int index = Find(id);
        WeaponGroup? group = index != -1 ? Groups[index] : null;

        foreach (Equip equipment in equipped.EquipManager.Equipment(EquipType.Launchers))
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
                    grouped.SetGunTarget(gun, playerShip.GetTarget(), playerShip.SubTarget, Player.ClientId);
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

    public static readonly WeaponGroups Instance = new();
}
