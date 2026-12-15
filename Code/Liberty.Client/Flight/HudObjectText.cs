using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

internal static class HudObjectText
{
    internal const StringId IdsSystemSeparator = (StringId)0x561;
    internal const StringId IdsBaseSuffix = (StringId)0x562;

    internal static BaseId s_lastDockTarget = BaseId.None;
    internal static StringId s_lastDockBaseName = StringId.None;

    internal static StringId TypeName(ObjectType type) => type switch
    {
        ObjectType.Moon => (StringId)0x563,
        ObjectType.Planet => (StringId)0x44B,
        ObjectType.Sun => (StringId)0x564,
        ObjectType.BlackHole => (StringId)0x565,
        ObjectType.Satellite or ObjectType.MissionSatellite => (StringId)0x566,
        ObjectType.DockingRing => (StringId)0x567,
        ObjectType.JumpGate => (StringId)0x568,
        ObjectType.TradelaneRing => (StringId)0x4FA,
        ObjectType.Station => (StringId)0x44C,
        ObjectType.Waypoint => ResourceStrings.IdsWaypoint,
        ObjectType.AirlockGate => (StringId)0x56A,
        ObjectType.JumpHole => (StringId)0x56B,
        ObjectType.WeaponsPlatform => (StringId)0x56C,
        ObjectType.DestroyableDepot => (StringId)0x56D,
        _ => StringId.None,
    };

    internal static void AppendFaction(ref string text, StringId shortName)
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

    internal static void AppendLocation(SimpleObject @object, ref string text)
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
        NeuroNetNavMap.GetGridSquare(@object.GetPosition(), ref buffer);
        text += buffer;
    }

    internal static StringId DockBaseName(BaseId target, StringId name)
    {
        if (target == s_lastDockTarget)
        {
            return s_lastDockBaseName;
        }
        for (ClientGameObject? other = ObjectDatabase.First(ObjectKind.Solar); other != null; other = other.Next)
        {
            BaseId @base = BaseId.None;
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

    internal static bool GetLaneEndName(Solar ring, bool next, ref StringId name)
    {
        for (;;)
        {
            ObjectId id = (next ? ring.GetNextTradeRing() : ring.GetPreviousTradeRing());
            if (id == ObjectId.None)
            {
                break;
            }
            ClientGameObject? @object = ObjectDatabase.FindById(id, ObjectKind.Any);
            if (@object == null || Solar.Cast(@object.Link.CommonObject) is not { } following)
            {
                return false;
            }
            ring = following;
        }
        name = ring.GetTradelaneSpaceName();
        return true;
    }

    internal static bool GetLaneName(SimpleObject @object, ref string name, int size)
    {
        Solar? solar = Solar.Cast(@object);
        ClientGameObject? player = Space.GetPlayer();
        if (player == null || solar == null)
        {
            return false;
        }

        Vector forward = @object.GetOrientation() * new Vector(0.0f, 0.0f, -1.0f);
        forward.Normalize();
        ref readonly Vector center = ref @object.GetPosition();
        float offset = -(forward.X * center.X + forward.Y * center.Y + forward.Z * center.Z);
        ref readonly Vector position = ref player.GetPosition();
        bool ahead = position.X * forward.X + position.Y * forward.Y + position.Z * forward.Z + offset > 0.0f;

        StringId startName = StringId.None;
        if (!GetLaneEndName(solar, false, ref startName))
        {
            return false;
        }
        StringId endName = StringId.None;
        if (!GetLaneEndName(solar, true, ref endName))
        {
            return false;
        }
        if (startName == StringId.None || endName == StringId.None)
        {
            return false;
        }
        if (ahead)
        {
            StringId swap = startName;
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

    public static bool Get(SimpleObject @object, WString text, ObjectTextLines lines, bool withFaction)
    {
        string result = "";
        string buffer = "";
        bool nameLine = lines == ObjectTextLines.Name || lines == ObjectTextLines.Both;
        bool details = lines == ObjectTextLines.Details || lines == ObjectTextLines.Both;
        ObjectType type = @object.Type;
        StringId name = ObjectNames.GetNameResourceId(@object);
        result = "";

        bool listed = false;
        ClientSimple? simple = ObjectDatabase.FindById(@object.GetId(), ObjectKind.Any) as ClientSimple;
        if (simple != null && type.IsSolar)
        {
            listed = simple.Listed;
        }

        if ((type == ObjectType.MissionSatellite || listed) && name != StringId.None)
        {
            if (nameLine)
            {
                ResourceStrings.Load(name, ref result, NeuroNet.BufferSize);
            }
            if (lines == ObjectTextLines.Both)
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
        ReputationGroupId affiliation = default;
        if (equipped == null || !Reputation.Vibe.GetAffiliation(equipped.GetVibe(), ref affiliation, false) ||
            affiliation == ReputationGroupId.None)
        {
            if (name == StringId.None)
            {
                return false;
            }
            if (equipped != null && type.IsShip)
            {
                if (details)
                {
                    FormattedText first = new();
                    FormattedText second = new();
                    string? player = null;
                    if (Reputation.Vibe.GetName(equipped.GetVibe(), first, second, ref player) && @object.OwnerPlayer != ClientId.None && player != null)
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
            if (lines == ObjectTextLines.Both)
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

        StringId shortName = Reputation.GetShortName(affiliation);
        if (type.IsShip)
        {
            FormattedText first = new();
            FormattedText second = new();
            string? player = null;
            if (Reputation.Vibe.GetName(equipped.GetVibe(), first, second, ref player))
            {
                bool empty = first.StringId == StringId.None;
                if (nameLine && !empty)
                {
                    first.Format(ref result, NeuroNet.BufferSize);
                }
                if (lines == ObjectTextLines.Both && !empty)
                {
                    result += "\n";
                }
                if (details)
                {
                    if (@object.OwnerPlayer != ClientId.None && player != null)
                    {
                        result += player;
                    }
                    else
                    {
                        if (empty && shortName != StringId.None && shortName != StringId.Invalid && withFaction)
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

        if (equipped.IsBase() && shortName != StringId.None)
        {
            if (nameLine)
            {
                ResourceStrings.Load(shortName, ref result, NeuroNet.BufferSize);
                ResourceStrings.Load(HudObjectText.IdsBaseSuffix, ref buffer, NeuroNet.BufferSize);
                result += buffer;
            }
            if (lines == ObjectTextLines.Both)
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

        StringId typeName = HudObjectText.TypeName(type);
        StringId ids = typeName != StringId.None ? typeName : name;
        if (nameLine)
        {
            StringId baseName = shortName;
            if (type == ObjectType.DockingRing && equipped.GetDockTarget() != BaseId.None)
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
        if (lines == ObjectTextLines.Both)
        {
            result += "\n";
        }
        if (details)
        {
            if (type == ObjectType.TradelaneRing && HudObjectText.GetLaneName(@object, ref buffer, NeuroNet.BufferSize))
            {
                result += buffer;
                text.CopyFrom(result);
                return true;
            }
            if (type is ObjectType.TradelaneRing or ObjectType.JumpGate or ObjectType.JumpHole)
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

    public static bool IsShownFaction(StringId shortName)
    {
        const StringId UnknownFactionName = (StringId)0x30386;
        const StringId UnknownFactionShortName = (StringId)0x303B8;
        return shortName != StringId.None && shortName != StringId.Invalid && shortName != UnknownFactionName &&
            shortName != UnknownFactionShortName;
    }
}
