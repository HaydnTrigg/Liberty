
namespace Liberty.Game.Content;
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

    public bool create_ships(in Transform spawn, int count, DirectiveList directives, StdList<StdPair<VectorSet<uint>, float>>? classes, StdList<string>? names, Pub.AI.DirectivePriority priority, uint flags)
    {
        SystemInfo? system = player.get_system();
        if (system == null)
        {
            return false;
        }

        StdList<StdPair<RandomEncounterParams.ShipGroup, float>>.Iterator group = groups.Pick();
        if (group == groups.end())
        {
            return false;
        }

        RandomEncounterParams.ShipGroup ship_group = group.Value.first;
        if (count == -1)
        {
            ship_group.num_ships = (int)RandomRange(ship_group.min_ships, ship_group.max_ships);
        }
        else
        {
            ship_group.num_ships = count;
        }

        StdList<NpcShipInfo> ships = new();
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
                info.labels.push_back(id);
            }

            VectorSet<uint> choice = new();
            if (classes == null)
            {
                StdList<StdPair<VectorSet<uint>, float>>.Iterator picked = ship_group.choices.Pick();
                if (picked == ship_group.choices.end())
                {
                    DeleteShips(ships);
                    return false;
                }
                choice.CopyFrom(picked.Value.first);
            }
            else
            {
                StdList<StdPair<VectorSet<uint>, float>>.Iterator it = classes.begin();
                Std.advance(ref it, i);
                choice.CopyFrom(it.Value.first);
            }

            ID_String ship_class = new();
            PickShipClass(ref ship_class, choice);

            VectorSet<uint> archs = new();
            archs.insert(ship_class.id);

            NpcShipArch? ship_arch = PickNpcShipArch((uint)faction, archs, -1);
            if (ship_arch == null)
            {
                ship_arch = PickNpcShipArch((uint)faction, choice, -1);
            }
            if (ship_arch == null)
            {
                DeleteShips(ships);
                return false;
            }

            NpcRepInfo rep = new();
            PickNpcGender((uint)faction, rep);
            if (CreateNpcName((uint)faction, new NpcNameInfo(), rep, true))
            {
                PickNpcLooks((uint)faction, rep.gender, info);
                ApplyNpcShipArch(info, ship_arch, in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>(),
                    in global::System.Runtime.CompilerServices.Unsafe.NullRef<ID_String>());
                CreateNpcRep(rep, ref info.rep.Out());
            }
            info.level = ship_arch.level;

            if (i == 0)
            {
                info.directives.CopyFrom(directives);
            }
            ships.push_back(info);
        }

        FormUpShips(ships, ship_group.formation, spawn);
        system.create_ships(ships, flags, null);
        DeleteShips(ships);
        return true;
    }

    public virtual void spawn(bool arg0)
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();

        ship_counter = 0;
        ships_created = 0;
        Pub.SpaceObj.GetLocation(target_ship, ref position, ref orientation);

        weighted_list<Vector> choices = new();
        choices.CopyFrom(spawns);
        Matrix3 turn = new Matrix3();
        turn.SetYRotation(MathConstants.Pi);

        DirectiveList directives = new();
        ComPtr<NpcGotoDirective> directive = new();
        ref NpcGotoDirective? slot = ref directive.Out();
        object? created = slot;
        CreateDirective(NPC_DIRECTIVE_GOTO_SHIP, ref created);
        slot = (NpcGotoDirective?)created;
        directive.ptr.set_target(target, 200.0f, -1.0f);
        directive.ptr.op.forceCruise = false;
        directive.ptr.op.keepMoving = true;
        directives.add(directive.ptr);

        for (int i = 0; i < encounters; i++)
        {
            StdList<StdPair<Vector, float>>.Iterator it = choices.Pick();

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
            if (it != choices.end())
            {
                choices.erase(it);
            }
            spawn_at.Orientation = turn * orientation;
            create_ships(spawn_at, -1, directives, null, null, (Pub.AI.DirectivePriority)0, flags);
        }

        encounters = 0;

        directive.Dispose();
        directives.Delete();
    }
}

public static partial class Globals
{
    public static bool CreateEncounterParams(string? type, ref RandomEncounterParams? @params)
    {
        RandomEncounterParams? created = null;
        if (CRuntime.StrICmp(type, TLParams.NAME) == 0)
        {
            created = new TLParams();
        }
        else if (CRuntime.StrICmp(type, SPParams.NAME) == 0)
        {
            created = new SPParams();
        }

        @params = created;
        return created != null;
    }

    public static bool CreateEncounterParams(int type, ref RandomEncounterParams? @params)
    {
        @params = null;
        switch (type)
        {
            case 3:
                @params = new TLParams();
                break;
            case 2:
                @params = new SPParams();
                break;
        }
        return @params != null;
    }

    public static bool CreateEncounterPzr(string? type, ref RandomEncounterPzr? pzr)
    {
        RandomEncounterPzr? created = null;
        if (CRuntime.StrICmp(type, TLPzr.NAME) == 0)
        {
            created = new TLPzr();
        }
        else if (CRuntime.StrICmp(type, SPPzr.NAME) == 0)
        {
            created = new SPPzr();
        }

        pzr = created;
        return created != null;
    }
}

internal static partial class RandomEncounterParams_cpp
{
    internal static void DeleteShips(StdList<NpcShipInfo> ships)
    {
        foreach (NpcShipInfo ship in ships)
        {
            ship.Delete();
        }
    }
}
