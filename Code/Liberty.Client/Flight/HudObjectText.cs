using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

internal static class HudObjectText
{
    internal const uint IdsSystemSeparator = 0x561;
    internal const uint IdsBaseSuffix = 0x562;

    internal static uint s_lastDockTarget = 0;
    internal static uint s_lastDockBaseName = 0;

    internal static readonly (ObjectType mask, uint ids)[] s_typeNames =
    {
        (ObjectType.Moon, 0x563),
        (ObjectType.Planet, 0x44B),
        (ObjectType.Sun, 0x564),
        (ObjectType.BlackHole, 0x565),
        (ObjectType.Satellite | ObjectType.MissionSatellite, 0x566),
        (ObjectType.DockingRing, 0x567),
        (ObjectType.JumpGate, 0x568),
        (ObjectType.TradelaneRing, 0x4FA),
        (ObjectType.Station, 0x44C),
        (ObjectType.Waypoint, ResourceStrings.IdsWaypoint),
        (ObjectType.AirlockGate, 0x56A),
        (ObjectType.JumpHole, 0x56B),
        (ObjectType.WeaponsPlatform, 0x56C),
        (ObjectType.DestroyableDepot, 0x56D),
    };

    internal static uint TypeName(ObjectType type)
    {
        foreach (var name in s_typeNames)
        {
            if ((type & name.mask) != 0)
            {
                return name.ids;
            }
        }
        return 0;
    }

    internal static void AppendFaction(ref string text, uint shortName)
    {
        string faction = "";
        if (ResourceStrings.Load(shortName, ref faction, 128) == 0)
        {
            faction = "";
        }
        if (faction != " ")
        {
            text += faction;
            text += " - ";
        }
    }

    internal static void AppendUnits(SimpleObject? @object, ref string text)
    {
        Loot? loot = Loot.Cast(@object);
        if (loot != null && loot.Units > 1)
        {
            string units = $" ({(int)loot.Units})";
            text += units;
        }
    }

    internal static void AppendLocation(SimpleObject? @object, ref string text)
    {
        string buffer = "";
        Universe.StarSystem? system = Universe.GetSystem(Player.GetSystem());
        if (system != null)
        {
            ResourceStrings.Load(system.GetName(), ref buffer, NeuroNet.BufferSize);
            text += buffer;
            ResourceStrings.Load(IdsSystemSeparator, ref buffer, NeuroNet.BufferSize);
            text += buffer;
        }
        NeuroNetNavMap.GetGridSquare(@object!.GetPosition(), ref buffer);
        text += buffer;
    }

    internal static uint DockBaseName(uint target, uint name)
    {
        if (target == s_lastDockTarget)
        {
            return s_lastDockBaseName;
        }
        for (ClientGameObject? other = ObjectDatabase.First((int)ObjectKind.Solar); other != null; other = other.Next)
        {
            uint @base = 0;
            other.GetBase(ref @base);
            if (@base == target)
            {
                SimpleObject? solar = SimpleObject.Cast(other.Link.CommonObject);
                if (solar != null)
                {
                    name = ObjectNames.GetNameResourceId(solar);
                    s_lastDockTarget = target;
                    s_lastDockBaseName = name;
                }
                break;
            }
        }
        return name;
    }

    internal static bool GetLaneEndName(Solar? ring, bool next, ref uint name)
    {
        for (;;)
        {
            uint id = next ? ring!.GetNextTradeRing() : ring!.GetPreviousTradeRing();
            if (id == 0)
            {
                break;
            }
            ClientGameObject? @object = ObjectDatabase.FindById(id, (int)ObjectKind.Any);
            ring = @object != null ? Solar.Cast(@object.Link.CommonObject) : null;
            if (ring == null)
            {
                return false;
            }
        }
        name = ring.GetTradelaneSpaceName();
        return true;
    }

    internal static bool GetLaneName(SimpleObject? @object, ref string name, int size)
    {
        Solar? solar = Solar.Cast(@object);
        ClientGameObject? player = Space.GetPlayer();
        if (player == null || solar == null)
        {
            return false;
        }

        Vector forward = @object!.GetOrientation() * new Vector(0.0f, 0.0f, -1.0f);
        forward.Normalize();
        ref readonly Vector center = ref @object.GetPosition();
        float offset = -(forward.X * center.X + forward.Y * center.Y + forward.Z * center.Z);
        ref readonly Vector position = ref player.GetPosition();
        bool ahead = position.X * forward.X + position.Y * forward.Y + position.Z * forward.Z + offset > 0.0f;

        uint startName = 0;
        if (!GetLaneEndName(solar, false, ref startName))
        {
            return false;
        }
        uint endName = 0;
        if (!GetLaneEndName(solar, true, ref endName))
        {
            return false;
        }
        if (startName == 0 || endName == 0)
        {
            return false;
        }
        if (ahead)
        {
            uint swap = startName;
            startName = endName;
            endName = swap;
        }

        string buffer = "";
        ResourceStrings.Load(startName, ref buffer, 255);
        int length = buffer.Length + 2;
        if (length >= size)
        {
            return false;
        }
        name = buffer;
        name += "->";
        ResourceStrings.Load(endName, ref buffer, 255);
        if (buffer.Length + length >= size)
        {
            return false;
        }
        name += buffer;
        return true;
    }

    public static bool Get(SimpleObject? @object, WString text, int mode, bool withFaction)
    {
        string result = "";
        string buffer = "";
        bool nameLine = mode == 0 || mode == 2;
        bool details = mode == 1 || mode == 2;
        ObjectType type = @object!.Type;
        uint name = ObjectNames.GetNameResourceId(@object);
        result = "";

        bool listed = false;
        ClientSimple? simple = ObjectDatabase.FindById(@object.GetId(), (int)ObjectKind.Any) as ClientSimple;
        if (simple != null && (type & ObjectType.Solars) != 0)
        {
            listed = simple.Listed;
        }

        if (((type & ObjectType.MissionSatellite) != 0 || listed) && name != 0)
        {
            if (nameLine)
            {
                ResourceStrings.Load(name, ref result, NeuroNet.BufferSize);
            }
            if (mode == 2)
            {
                result += "\n";
            }
            if (details)
            {
                HudObjectText.AppendLocation(@object, ref result);
            }
            text.CopyFrom(result);
            return true;
        }

        EquippedObject? equipped = EquippedObject.Cast(@object);
        uint affiliation = 0;
        if (equipped == null || Reputation.Vibe.GetAffiliation(equipped.GetVibe(), ref affiliation, false) != 0 ||
            affiliation == unchecked((uint)-1))
        {
            if (name == 0)
            {
                return false;
            }
            if (equipped != null && (type & ObjectType.Ships) != 0)
            {
                if (details)
                {
                    FormattedText first = new();
                    FormattedText second = new();
                    string? player = null;
                    if (Reputation.Vibe.GetName(equipped.GetVibe(), first, second, ref player) == 0 && @object.OwnerPlayer != 0 && player != null)
                    {
                        text.CopyFrom(player);
                        return true;
                    }
                }
                return false;
            }
            if (nameLine)
            {
                ResourceStrings.Load(name, ref result, NeuroNet.BufferSize);
            }
            if (type == ObjectType.Loot)
            {
                if (!nameLine)
                {
                    return false;
                }
                HudObjectText.AppendUnits(@object, ref result);
                text.CopyFrom(result);
                return true;
            }
            if (mode == 2)
            {
                result += "\n";
            }
            if (details)
            {
                HudObjectText.AppendLocation(@object, ref result);
            }
            text.CopyFrom(result);
            return true;
        }

        uint shortName = Reputation.GetShortName(affiliation);
        if ((type & ObjectType.Ships) != 0)
        {
            FormattedText first = new();
            FormattedText second = new();
            string? player = null;
            if (Reputation.Vibe.GetName(equipped.GetVibe(), first, second, ref player) == 0)
            {
                bool empty = first.StringId == 0;
                if (nameLine && !empty)
                {
                    first.Format(ref result, NeuroNet.BufferSize);
                }
                if (mode == 2 && !empty)
                {
                    result += "\n";
                }
                if (details)
                {
                    if (@object.OwnerPlayer != 0 && player != null)
                    {
                        result += player;
                    }
                    else
                    {
                        if (empty && shortName != 0 && shortName != unchecked((uint)-1) && withFaction)
                        {
                            HudObjectText.AppendFaction(ref result, shortName);
                        }
                        second.Format(ref buffer, NeuroNet.BufferSize);
                        result += buffer;
                    }
                }
                text.CopyFrom(result);
                return true;
            }
        }

        if (equipped.IsBase() && shortName != 0)
        {
            if (nameLine)
            {
                ResourceStrings.Load(shortName, ref result, NeuroNet.BufferSize);
                ResourceStrings.Load(HudObjectText.IdsBaseSuffix, ref buffer, NeuroNet.BufferSize);
                result += buffer;
            }
            if (mode == 2)
            {
                result += "\n";
            }
            if (details)
            {
                ResourceStrings.Load(name, ref buffer, NeuroNet.BufferSize);
                result += buffer;
            }
            text.CopyFrom(result);
            return true;
        }

        uint typeName = HudObjectText.TypeName(type);
        uint ids = typeName != 0 ? typeName : name;
        if (nameLine)
        {
            uint baseName = shortName;
            if ((type & ObjectType.DockingRing) != 0 && equipped.GetDockTarget() != 0)
            {
                baseName = HudObjectText.DockBaseName(equipped.GetDockTarget(), baseName);
            }
            ResourceStrings.Load(baseName, ref result, NeuroNet.BufferSize);
            ResourceStrings.Load(ids, ref buffer, NeuroNet.BufferSize);
            result += " ";
            result += buffer;
        }
        if (type == ObjectType.Loot)
        {
            if (!nameLine)
            {
                return false;
            }
            HudObjectText.AppendUnits(@object, ref result);
            text.CopyFrom(result);
            return true;
        }
        if (mode == 2)
        {
            result += "\n";
        }
        if (details)
        {
            if ((type & ObjectType.TradelaneRing) != 0 && HudObjectText.GetLaneName(@object, ref buffer, NeuroNet.BufferSize))
            {
                result += buffer;
                text.CopyFrom(result);
                return true;
            }
            if ((type & (ObjectType.TradelaneRing | ObjectType.JumpGate | ObjectType.JumpHole)) != 0)
            {
                ResourceStrings.Load(name, ref buffer, NeuroNet.BufferSize);
                result += buffer;
                text.CopyFrom(result);
                return true;
            }
            HudObjectText.AppendLocation(@object, ref result);
        }
        text.CopyFrom(result);
        return true;
    }

    public static bool IsShownFaction(uint shortName)
    {
        const uint UnknownFactionName = 0x30386;
        const uint UnknownFactionShortName = 0x303B8;
        return shortName != 0 && shortName != unchecked((uint)-1) && shortName != UnknownFactionName &&
            shortName != UnknownFactionShortName;
    }
}
