
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using static Liberty.Game.Content.RandomEncounterParams_cpp;

public partial class RandomEncounterParams
{
    public RandomEncounterParams()
    {
        system = null;
        client = 0;
        player = null;
        faction = -1;
        ships_created = 0;
        encounters = 0;
        min_forms = 0;
        max_forms = 0;
        target = 0;
        target_ship = 0;
        flags = 0;
        spawn_angle = MathConstants.Pi / 2.0f;
        spawn_distance = 2500.0f;
        empty_radius = 7;
        ship_counter = 0;
    }

    public void create_ships(in Transform spawn, int count, DirectiveList directives, List<(VectorSet<uint> Value, float Weight)>? classes, List<string>? names, Pub.AI.DirectivePriority priority, uint flags)
    {
        SystemInfo? system = player.get_system();
        if (system == null)
        {
            return;
        }

        int group = groups.Pick();
        if (group == -1)
        {
            return;
        }

        RandomEncounterParams.ShipGroup ship_group = groups[group].Value;
        if (count == -1)
        {
            ship_group.num_ships = (int)RandomRange(ship_group.min_ships, ship_group.max_ships);
        }
        else
        {
            ship_group.num_ships = count;
        }

        List<NpcShipInfo> ships = new();
        ships_created += ship_group.num_ships;

        for (int i = 0; i < ship_group.num_ships; i++)
        {
            NpcShipInfo info = new();
            string nickname = info.nickname;
            get_ship_name(ref nickname, names);
            info.nickname = nickname;
            info.controller = client;
            info.position = spawn.Translation;
            info.orientation = spawn.Orientation;
            info.despawn_time = (flags & 0x3FFFFFFF) == 0 ? NPC_IN_WING : NPC_UNSET;
            info.priority = priority;
            foreach (uint id in ids)
            {
                info.labels.Add(id);
            }

            VectorSet<uint> choice;
            if (classes == null)
            {
                int picked = ship_group.choices.Pick();
                if (picked == -1)
                {
                    DeleteShips(ships);
                    return;
                }
                choice = new VectorSet<uint>(ship_group.choices[picked].Value);
            }
            else
            {
                choice = new VectorSet<uint>(classes[i].Value);
            }

            ID_String ship_class = new();
            PickShipClass(ref ship_class, choice);

            VectorSet<uint> archs = new();
            archs.AddUnique(ship_class.id);

            NpcShipArch? ship_arch = PickNpcShipArch((uint)faction, archs, -1);
            if (ship_arch == null)
            {
                ship_arch = PickNpcShipArch((uint)faction, choice, -1);
            }
            if (ship_arch == null)
            {
                DeleteShips(ships);
                return;
            }

            NpcRepInfo rep = new();
            PickNpcGender((uint)faction, rep);
            if (CreateNpcName((uint)faction, new NpcNameInfo(), rep, true))
            {
                PickNpcLooks((uint)faction, rep.gender, info);
                ApplyNpcShipArch(info, ship_arch, null, null);
                info.rep.release();
                CreateNpcRep(rep, ref info.rep.@object);
            }
            info.level = ship_arch.level;

            if (i == 0)
            {
                info.directives.CopyFrom(directives);
            }
            ships.Add(info);
        }

        FormUpShips(ships, ship_group.formation, spawn);
        system.create_ships(ships, flags, null);
        DeleteShips(ships);
    }

    public virtual void spawn(bool now)
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();

        ship_counter = 0;
        ships_created = 0;
        Pub.SpaceObj.GetLocation(target_ship, ref position, ref orientation);

        weighted_list<Vector> choices = new();
        choices.AddRange(spawns);
        Matrix3 turn = new Matrix3();
        turn.SetYRotation(MathConstants.Pi);

        DirectiveList directives = new();
        NpcGotoDirective? directive = (NpcGotoDirective?)CreateDirective(NPC_DIRECTIVE_GOTO_SHIP);
        directive.set_target(target, 200.0f, -1.0f);
        directive.op.forceCruise = false;
        directive.op.keepMoving = true;
        directives.Add(directive);

        for (int i = 0; i < encounters; i++)
        {
            int it = choices.Pick();

            Transform origin = Transform.Identity;
            origin.Translation = position;
            origin.Orientation = orientation;

            Transform placement = Transform.Identity;
            GetRandomPlacement(origin, spawn_angle, spawn_distance, ref placement);

            SystemInfo? system = player.get_system();
            if (system != null && empty_radius > 0)
            {
                float radius = (float)empty_radius;
                bool empty = true;
                Pub.SpaceObj.IsPosEmpty(system.get_id(), placement.Translation, radius, ref empty);
                if (!empty)
                {
                    Pub.SpaceObj.GetEmptyPos(system.get_id(), placement, radius, radius,
                        (Pub.SpaceObj.PosSelectionType)3, ref placement.Translation);
                }
            }

            Transform spawn_at = placement;
            if (it != -1)
            {
                choices.RemoveAt(it);
            }
            spawn_at.Orientation = turn * orientation;
            create_ships(spawn_at, -1, directives, null, null, (Pub.AI.DirectivePriority)0, flags);
        }

        encounters = 0;

    }
}

public static partial class Globals
{
    public static RandomEncounterParams? CreateEncounterParams(string? type)
    {
        RandomEncounterParams? created = null;
        if (string.Equals(type, TLParams.NAME, StringComparison.OrdinalIgnoreCase))
        {
            created = new TLParams();
        }
        else if (string.Equals(type, SPParams.NAME, StringComparison.OrdinalIgnoreCase))
        {
            created = new SPParams();
        }

        return created;
    }

    public static RandomEncounterParams? CreateEncounterParams(int type)
    {
        switch (type)
        {
            case 3:
                return new TLParams();
            case 2:
                return new SPParams();
        }
        return null;
    }

    public static RandomEncounterPzr? CreateEncounterPzr(string? type)
    {
        RandomEncounterPzr? created = null;
        if (string.Equals(type, TLPzr.NAME, StringComparison.OrdinalIgnoreCase))
        {
            created = new TLPzr();
        }
        else if (string.Equals(type, SPPzr.NAME, StringComparison.OrdinalIgnoreCase))
        {
            created = new SPPzr();
        }

        return created;
    }
}

internal static partial class RandomEncounterParams_cpp
{
    internal static void DeleteShips(List<NpcShipInfo> ships)
    {
        foreach (NpcShipInfo ship in ships)
        {
            ship.Delete();
        }
    }
}
