using System.Collections.Generic;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Comms;

public static class GcsLineParts
{
    internal const float RecordExtraTime = 1.25f;

    internal const float DefaultLineLength = 5.0f;

    internal const StringId FormationDesignationBase = (StringId)197807;

    internal static int PickVariant(int count)
    {
        float max = (float)count;
        return DoubleToInt(global::System.Math.Floor(max - global::System.Math.Cos(GameRandom.NextSingle() * (MathConstants.Pi / 2.0)) * (max - 1.0f) + 0.5));
    }

    internal static void AddLegality(ref string line, NpcShip npc)
    {
        FactionProperties? properties = FactionProperties.Find(npc.RequiredReputation.GetAffiliation());
        if (properties == null)
        {
            line = "";
        }
        else if (properties.Legality == FactionLegality.Lawful)
        {
            line += "_leg";
        }
        else
        {
            line += "_ill";
        }
    }

    public static bool UseSenderVoice(GcsLine line, VoiceFlags flags)
    {
        SpaceObjects.GetVoiceId(line.Sender, ref line.Voice);
        VoiceInfo? info = VoiceProperties.FindVoice(line.Voice);
        if (info == null || !info.Has(flags))
        {
            line.System = null;
            return false;
        }
        return true;
    }

    public static void BeginLine(GcsLine line, int count)
    {
        line.TextId = GcsLine.TextBase + (uint)count;
        line.Lines.EnsureCapacity(count);
    }

    public static void AddSingleLine(GcsLine line, VoiceFlags flags, string name)
    {
        if (!UseSenderVoice(line, flags))
        {
            return;
        }

        GcsLine.DrawSingleVariant();
        BeginLine(line, 1);
        line.AddLine(GetLineVariant(name, "-", line.Voice));
    }

    public static string GetLineVariant(string line, string suffix, uint voice)
    {
        GetLineVariant(line, suffix, voice, out string variant);
        return variant;
    }

    public static bool GetLineVariant(string line, string suffix, uint voice, out string variant)
    {
        VoiceInfo? info = VoiceProperties.FindVoice(voice);
        if (info != null)
        {
            int count = info.GetLineCount(GameApi.GetNicknameId(line));
            if (count > 0)
            {
                variant = $"{line}_{PickVariant(count):D2}{suffix}";
                return true;
            }
        }

        variant = "";
        return false;
    }

    public static void GetBasePrefix(BaseId @base, ref string prefix)
    {
        BaseInfo? info = BaseInfo.Find(@base);
        if (info == null)
        {
            return;
        }
        prefix = ((ICommReferrable)info).GetMessageIdPrefix();
    }

    public static bool GetFactionPrefix(ReputationGroupId faction, ref string prefix)
    {
        FactionProperties? info = FactionProperties.Find(faction);
        if (info == null)
        {
            return false;
        }
        prefix = ((ICommReferrable)info).GetMessageIdPrefix();
        return true;
    }

    public static string GetFactionLine(ControlledObject npc)
    {
        string line = "";
        if (!GetFactionPrefix(npc.RequiredReputation.GetAffiliation(), ref line))
        {
            line = "gcs_refer_faction_player";
        }
        line += "_short";
        return line;
    }

    public static string GetDestinationLine(ObjectId objectId)
    {
        string line = "";
        BaseId @base = BaseId.None;
        SpaceObjects.GetDockingTarget(objectId, ref @base);
        if (@base != BaseId.None)
        {
            GetBasePrefix(@base, ref line);
        }
        else
        {
            ObjectType type = ObjectType.None;
            SpaceObjects.GetType(objectId, ref type);
            if (!type.IsGate)
            {
                return line;
            }

            SystemId system = SystemId.None;
            ObjectId gate = ObjectId.None;
            SpaceObjects.GetJumpTarget(objectId, ref system, ref gate);
            GameApi.TranslateSystemToMessageIdPrefix(system, ref line);
        }

        line += "-";
        return line;
    }

    public static string GetShipLine(NpcDirectives npc)
    {
        string line = "";
        GameApi.TranslateShipToMessageIdPrefix(npc.ShipArchetype, ref line);
        return line;
    }

    public static string GetSystemLine(SystemId system)
    {
        string line = "";
        GameApi.TranslateSystemToMessageIdPrefix(system, ref line);
        line += "-";
        return line;
    }

    public static string GetGoodLine(GoodId good)
    {
        string line = "";
        GameApi.TranslateGoodToMessageIdPrefix(good, ref line);
        return line;
    }

    public static string NumberLine(string line, bool plural, string suffix)
    {
        return line + (plural ? "_p" : "_s") + suffix;
    }

    public static string NumberText(int number, string suffix)
    {
        return $"gcs_misc_number_{number}{suffix}";
    }

    public static string DockTypeLine(TerminalType dockType, string suffix)
    {
        string line = "";
        switch (dockType)
        {
            case TerminalType.Berth:
                line = "gcs_dockrequest_todock" + suffix;
                break;

            case TerminalType.MoorSmall:
            case TerminalType.MoorMedium:
            case TerminalType.MoorLarge:
                line = "gcs_dockrequest_tomoor" + suffix;
                break;

            case TerminalType.Ring:
                line = "gcs_dockrequest_toland" + suffix;
                break;
        }
        return line;
    }

    public static string DockClearLine(TerminalType dockType, uint voice)
    {
        string line = "";
        switch (dockType)
        {
            case TerminalType.Berth:
                line = "gcs_docklaunch_clear_berth";
                break;

            case TerminalType.MoorSmall:
            case TerminalType.MoorMedium:
            case TerminalType.MoorLarge:
                line = "gcs_docklaunch_clear_moor";
                break;

            case TerminalType.Ring:
                line = "gcs_docklaunch_clear_ring";
                break;
        }
        return GetLineVariant(line, "-", voice);
    }

    public static string FleeReasonLine(ShipAi.IContentCallback.FleeReason reason, uint voice)
    {
        switch (reason)
        {
            case ShipAi.IContentCallback.FleeReason.SceneTooTough:
                return GetLineVariant("gcs_combat_fleereason_tough", "-", voice);

            case ShipAi.IContentCallback.FleeReason.Damaged:
                return GetLineVariant("gcs_combat_fleereason_damaged", "-", voice);

            case ShipAi.IContentCallback.FleeReason.NoWeapons:
                return GetLineVariant("gcs_combat_fleereason_noweapons", "-", voice);

            default:
                return GetLineVariant("gcs_combat_fleereason_other", "-", voice);
        }
    }

    public static string HealthLine(ObjectId ship, uint voice)
    {
        float health = 0.0f;
        SpaceObjects.GetRelativeHealth(ship, ref health);
        if (health < 0.3)
        {
            return GetLineVariant("gcs_fidget_saystatus_damagelarge", "-", voice);
        }
        if (health < 0.75)
        {
            return GetLineVariant("gcs_fidget_saystatus_damagemedium", "-", voice);
        }
        if (health < 1.0)
        {
            return GetLineVariant("gcs_fidget_saystatus_damagesmall", "-", voice);
        }
        return GetLineVariant("gcs_fidget_saystatus_damagenone", "-", voice);
    }

    public static string GetCallSignLine(CallSignPart part, NpcDirectives ship, string? suffix)
    {
        NpcShip? npc = ship.IsNpcShip() ? (NpcShip)ship : null;
        string line = "";
        switch (part)
        {
            case CallSignPart.Kind:
                if (npc != null)
                {
                    switch (npc.GetBehaviorType())
                    {
                        case MetaBehaviorType.Trade:
                            line = GcsSpeakers.InGroup(npc) ? "gcs_dhail_mbid_traders" : "gcs_dhail_mbid_trader";
                            AddLegality(ref line, npc);
                            break;

                        case MetaBehaviorType.PatrolPath:
                        case MetaBehaviorType.Wander:
                        case MetaBehaviorType.PatrolGuide:
                            line = GcsSpeakers.InGroup(npc) ? "gcs_dhail_mbid_patrollers" : "gcs_dhail_mbid_patrol";
                            AddLegality(ref line, npc);
                            break;
                    }
                }
                break;

            case CallSignPart.Designation:
                if (npc != null)
                {
                    StringId designation = StringId.None;
                    if (npc.GetShipReputation().TryGetFormationDesignation(ref designation))
                    {
                        line = $"gcs_refer_formationdesig_{(int)(designation - FormationDesignationBase):D2}";
                    }
                }
                else
                {
                    line = "gcs_refer_formationdesig_01";
                }
                break;

            case CallSignPart.Wing:
                if (npc != null)
                {
                    int number = 0;
                    if (npc.GetShipReputation().TryGetFormationNumber(ref number))
                    {
                        if (suffix != null)
                        {
                            line = $"gcs_misc_number_{number}{suffix}";
                        }
                        else
                        {
                            line = $"gcs_misc_number_{number}";
                        }
                    }
                }
                else
                {
                    ContentPlayer? player = ContentPlayer.FindByShip(ship.GetId());
                    if (player != null)
                    {
                        line = $"gcs_misc_number_{player.GetClient().Slot % 20 + 1}";
                    }
                }
                break;

            case CallSignPart.Number:
                if (npc != null)
                {
                    int number = 0;
                    npc.GetShipReputation().GetWingNumber(ref number);
                    line = $"gcs_misc_number_{number}-";
                }
                else
                {
                    line = "gcs_misc_number_1-";
                }
                break;
        }
        return line;
    }

    public static List<string> GetNumberLines(int number, string suffix)
    {
        if (number == 0)
        {
            return [NumberText(number, suffix)];
        }

        List<string> lines = new();
        for (bool last = true; number > 0; number /= 10)
        {
            string line = $"gcs_misc_number_{number % 10}";
            if (last)
            {
                line += suffix;
                last = false;
            }
            lines.Insert(0, line);
        }
        return lines;
    }
}
