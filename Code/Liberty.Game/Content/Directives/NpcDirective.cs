using System;
using System.Collections.Immutable;
using System.IO;
using Liberty.Game.Content.Systems;
using static System.FormattableString;

namespace Liberty.Game.Content.Directives;

public abstract class NpcDirective
{
    public abstract bool Execute(NpcDirectives npc);

    public virtual void Read(IniFileReader ini)
    {
    }

    public abstract NpcDirectiveType GetDirectiveType();

    public void SetSourceLine(IniFileReader ini)
    {
        SourceLine = ini.GetLine();
    }

    public string SourceLine { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Line); } = "";

    public static void CreateWithPriority(NpcDirectiveType type, out NpcDelayDirective directive, ShipAi.DirectivePriority priority)
    {
        directive = (NpcDelayDirective)NpcDirective.Require(type);
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(NpcDirectiveType type, out NpcDockDirective directive, ShipAi.DirectivePriority priority)
    {
        directive = (NpcDockDirective)NpcDirective.Require(type);
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(NpcDirectiveType type, out NpcGotoDirective directive, ShipAi.DirectivePriority priority)
    {
        directive = (NpcGotoDirective)NpcDirective.Require(type);
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(NpcDirectiveType type, out NpcGuideDirective directive, ShipAi.DirectivePriority priority)
    {
        directive = (NpcGuideDirective)NpcDirective.Require(type);
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(NpcDirectiveType type, out NpcLaunchDirective directive, ShipAi.DirectivePriority priority)
    {
        directive = (NpcLaunchDirective)NpcDirective.Require(type);
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(NpcDirectiveType type, out NpcTractorBeamDirective directive, ShipAi.DirectivePriority priority)
    {
        directive = (NpcTractorBeamDirective)NpcDirective.Require(type);
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(NpcDirectiveType type, out NpcTrailDirective directive, ShipAi.DirectivePriority priority)
    {
        directive = (NpcTrailDirective)NpcDirective.Require(type);
        directive.Operation.FireWeapons = priority;
    }

    public virtual void Dump(TextWriter stream)
    {
        if (SourceLine.Length != 0)
        {
            stream.WriteLine(Invariant($"{SourceLine}"));
        }
    }

    internal static void SubmitToGroup(NpcDirectives npc, ShipAi.Operation operation)
    {
        SystemInfo? system = npc.GetSystem();
        if (system == null)
        {
            return;
        }

        foreach (NpcShip ship in system.Ships)
        {
            if (ship.GetId() != npc.GetId() && npc.GetLeaderId() != -1 &&
                ship.GetLeaderId() == npc.GetLeaderId())
            {
                ShipAi.SubmitState(ship.GetId(), operation);
            }
        }
    }

    internal static void ReadZone(IniFileReader ini, ZoneMode mode, ShipAi.SetZoneBehaviorParameters parameters, ref string targetName)
    {
        uint valueIndex = 0;

        parameters.Mode = mode;

        if (!ini.IsValueEmpty(5))
        {
            parameters.ZoneType = UserZoneType.Box;
            parameters.Corner.X = ini.GetValueFloat(valueIndex++);
            parameters.Corner.Y = ini.GetValueFloat(valueIndex++);
            parameters.Corner.Z = ini.GetValueFloat(valueIndex++);
            parameters.OppositeCorner.X = ini.GetValueFloat(valueIndex++);
            parameters.OppositeCorner.Y = ini.GetValueFloat(valueIndex++);
            parameters.OppositeCorner.Z = ini.GetValueFloat(valueIndex++);
        }
        else if (!ini.IsValueEmpty(3))
        {
            parameters.ZoneType = UserZoneType.Sphere;
            parameters.Position.X = (float)ini.GetValueInt(valueIndex++);
            parameters.Position.Y = (float)ini.GetValueInt(valueIndex++);
            parameters.Position.Z = (float)ini.GetValueInt(valueIndex++);
            parameters.Radius = (float)ini.GetValueInt(valueIndex++);
        }
        else
        {
            parameters.ZoneType = UserZoneType.ObjectSphere;
            targetName = NameLimits.Cut(ini.GetValueString(valueIndex++), NameLimits.Nickname);
            parameters.Radius = (float)ini.GetValueInt(valueIndex++);
        }

        if (!ini.IsValueEmpty(valueIndex) && !ini.GetValueBool(valueIndex))
        {
            parameters.Mode = ZoneMode.Clear;
        }
    }

    internal static bool ExecuteZone(NpcDirectives npc, ShipAi.SetZoneBehaviorParameters parameters, string targetName)
    {
        if (targetName.Length != 0)
        {
            parameters.Object = FindDirectiveObject(npc, targetName);
            if (!parameters.Object.IsValid)
            {
                npc.NextDirective();
                return true;
            }
        }

        SetDefaultPriority(parameters, npc);
        ShipAi.SubmitState(npc.GetId(), parameters);
        SubmitToGroup(npc, parameters);

        npc.NextDirective();
        return true;
    }
    public static void ReadGotoKind(string kind, ShipAi.GotoDirective operation)
    {
        if (string.Equals(kind, "goto_no_cruise", StringComparison.OrdinalIgnoreCase))
        {
            operation.NoCruise = true;
        }
        else if (string.Equals(kind, "goto_cruise", StringComparison.OrdinalIgnoreCase))
        {
            operation.ForceCruise = true;
        }
    }
    internal const float DefaultFollowDistance = 2500.0f;

    internal static readonly ImmutableArray<LaunchType> s_launchTypes =
    [
        new() { Name = "NONE", Type = TerminalType.None },
        new() { Name = "BERTH", Type = TerminalType.Berth },
        new() { Name = "PAD", Type = TerminalType.Unnamed },
        new() { Name = "MOOR_SMALL", Type = TerminalType.MoorSmall },
        new() { Name = "MOOR_MEDIUM", Type = TerminalType.MoorMedium },
        new() { Name = "MOOR_LARGE", Type = TerminalType.MoorLarge },
        new() { Name = "RING", Type = TerminalType.Ring },
        new() { Name = "JUMP_GATE", Type = TerminalType.Jump },
    ];

    internal static void ReadGotoPace(IniFileReader ini, uint firstValueIndex, ref string paceName, ShipAi.GotoDirective operation, ref StringId report)
    {
        if (ini.IsValueEmpty(firstValueIndex))
        {
            return;
        }

        paceName = NameLimits.Cut(ini.GetValueString(firstValueIndex), NameLimits.Nickname);
        operation.PaceNearDistance = (float)ini.GetValueInt(firstValueIndex + 1);
        operation.PaceFarDistance = (float)ini.GetValueInt(firstValueIndex + 2);
        if (!ini.IsValueEmpty(firstValueIndex + 3))
        {
            operation.PaceSpeedRatio = ini.GetValueFloat(firstValueIndex + 3);
        }
        if (!ini.IsValueEmpty(firstValueIndex + 4))
        {
            report = (StringId)ini.GetValueInt(firstValueIndex + 4);
        }
    }

    internal static void ReadGuideOptions(IniFileReader ini, uint firstValueIndex, ShipAi.GuideDirective operation, ref StringId report)
    {
        if (!ini.IsValueEmpty(firstValueIndex))
        {
            operation.Lead = ini.GetValueBool(firstValueIndex);
        }
        if (!ini.IsValueEmpty(firstValueIndex + 2))
        {
            operation.Period = ini.GetValueFloat(firstValueIndex + 2);
        }
        if (!ini.IsValueEmpty(firstValueIndex + 3))
        {
            operation.MaxClosing = ini.GetValueFloat(firstValueIndex + 3);
        }
        if (!ini.IsValueEmpty(firstValueIndex + 4))
        {
            operation.MinClosing = ini.GetValueFloat(firstValueIndex + 4);
        }
        if (!ini.IsValueEmpty(firstValueIndex + 5))
        {
            operation.MaxAngle = ini.GetValueFloat(firstValueIndex + 5);
        }
        if (!ini.IsValueEmpty(firstValueIndex + 6))
        {
            report = (StringId)ini.GetValueInt(firstValueIndex + 6);
        }
    }

    internal static bool ExecuteGotoPosition(NpcDirectives npc, string paceName, ShipAi.GotoDirective operation)
    {
        if (IsNamedObjectMissing(npc, paceName, ref operation.PaceObject))
        {
            npc.NextDirective();
            return true;
        }

        SetDefaultPriority(operation, npc);
        DelayShipEvents(npc);
        return npc.SubmitDirective(operation);
    }
    public static NpcDirective Require(NpcDirectiveType type) =>
        Create(type) ?? throw new InvalidOperationException("No directive has this type.");

    public static NpcDirective? Create(NpcDirectiveType type)
    {
        NpcDirective? result = null;

        switch (type)
        {
            case NpcDirectiveType.Avoidance:
                result = new NpcAvoidanceDirective();
                break;
            case NpcDirectiveType.Delay:
                result = new NpcDelayDirective();
                break;
            case NpcDirectiveType.Idle:
                result = new NpcIdleDirective();
                break;
            case NpcDirectiveType.GotoShip:
                result = new NpcGotoShipDirective();
                break;
            case NpcDirectiveType.GotoSpline:
                result = new NpcGotoSplineDirective();
                break;
            case NpcDirectiveType.GotoPosition:
                result = new NpcGotoPositionDirective();
                break;
            case NpcDirectiveType.Trail:
                result = new NpcTrailDirective();
                break;
            case NpcDirectiveType.Follow:
                result = new NpcFollowObjectDirective();
                break;
            case NpcDirectiveType.Guide:
                result = new NpcGuideDirective();
                break;
            case NpcDirectiveType.GuideShip:
                result = new NpcGuideShipDirective();
                break;
            case NpcDirectiveType.Face:
                result = new NpcFaceDirective();
                break;
            case NpcDirectiveType.SetLifeTime:
                result = new NpcSetLifeTimeDirective();
                break;
            case NpcDirectiveType.SetPriority:
                result = new NpcSetPriorityDirective();
                break;
            case NpcDirectiveType.StayInRange:
                result = new NpcStayInRangeDirective();
                break;
            case NpcDirectiveType.StayOutOfRange:
                result = new NpcStayOutOfRangeDirective();
                break;
            case NpcDirectiveType.MakeNewFormation:
                result = new NpcMakeNewFormationDirective();
                break;
            case NpcDirectiveType.FollowPlayer:
                result = new NpcFollowPlayerDirective();
                break;
            case NpcDirectiveType.BreakFormation:
                result = new NpcBreakFormationDirective();
                break;
            case NpcDirectiveType.CancelObjective:
                result = new NpcCancelObjectiveDirective();
                break;
            case NpcDirectiveType.Dock:
                result = new NpcDockDirective();
                break;
            case NpcDirectiveType.InstantTradelane:
                result = new NpcInstantTradelaneDirective();
                break;
            case NpcDirectiveType.Launch:
                result = new NpcLaunchDirective();
                break;
            case NpcDirectiveType.WaitForPlayerManeuver:
                result = new NpcWaitForPlayerManeuverDirective();
                break;
            case NpcDirectiveType.TractorBeam:
                result = new NpcTractorBeamDirective();
                break;
        }

        return result;
    }

    public static void ReadObjectiveList(IniFileReader ini, DirectiveList directives, ref IdString nickname)
    {
        nickname.Id = NicknameId.Create("");

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname.Id = NicknameId.Create(ini.GetValueString());
                continue;
            }

            foreach (DirectiveKey key in s_directiveKeys)
            {
                if (ini.IsValue(key.Key))
                {
                    NpcDirective directive = Require(key.Type);
                    directive.SetSourceLine(ini);
                    directive.Read(ini);
                    directives.Add(directive);
                    break;
                }
            }
        }
    }

    internal static readonly ImmutableArray<DirectiveKey> s_directiveKeys =
    [
        new() { Key = "Avoidance", Type = NpcDirectiveType.Avoidance },
        new() { Key = "BreakFormation", Type = NpcDirectiveType.BreakFormation },
        new() { Key = "CancelObjective", Type = NpcDirectiveType.CancelObjective },
        new() { Key = "Delay", Type = NpcDirectiveType.Delay },
        new() { Key = "Idle", Type = NpcDirectiveType.Idle },
        new() { Key = "Dock", Type = NpcDirectiveType.Dock },
        new() { Key = "InstantTradelane", Type = NpcDirectiveType.InstantTradelane },
        new() { Key = "Follow", Type = NpcDirectiveType.Follow },
        new() { Key = "Guide", Type = NpcDirectiveType.Guide },
        new() { Key = "GuideShip", Type = NpcDirectiveType.GuideShip },
        new() { Key = "GotoShip", Type = NpcDirectiveType.GotoShip },
        new() { Key = "GotoSpline", Type = NpcDirectiveType.GotoSpline },
        new() { Key = "GotoVec", Type = NpcDirectiveType.GotoPosition },
        new() { Key = "Face", Type = NpcDirectiveType.Face },
        new() { Key = "Launch", Type = NpcDirectiveType.Launch },
        new() { Key = "MakeNewFormation", Type = NpcDirectiveType.MakeNewFormation },
        new() { Key = "FollowPlayer", Type = NpcDirectiveType.FollowPlayer },
        new() { Key = "SetPriority", Type = NpcDirectiveType.SetPriority },
        new() { Key = "SetLifeTime", Type = NpcDirectiveType.SetLifeTime },
        new() { Key = "StayInRange", Type = NpcDirectiveType.StayInRange },
        new() { Key = "StayOutOfRange", Type = NpcDirectiveType.StayOutOfRange },
        new() { Key = "Trail", Type = NpcDirectiveType.Trail },
        new() { Key = "WaitForPlayerManeuver", Type = NpcDirectiveType.WaitForPlayerManeuver },
    ];
    public const float DirectiveEventDelaySeconds = 10.0f;

    public static ObjectId FindDirectiveObject(NpcDirectives npc, string name)
    {
        SystemInfo? system = npc.GetSystem();
        if (system == null)
        {
            return ObjectId.None;
        }
        return system.FindObjectId(name, npc.GetController());
    }

    public static bool IsNamedObjectMissing(NpcDirectives npc, string name, ref ObjectId objectId)
    {
        if (name.Length == 0)
        {
            return false;
        }
        objectId = FindDirectiveObject(npc, name);
        return !objectId.IsValid;
    }

    public static void DelayShipEvents(NpcDirectives npc)
    {
        if (npc.IsNpcShip())
        {
            NpcShip ship = (NpcShip)npc;
            if (!ship.IsSpacePop() && !ship.IsQuiet())
            {
                ContentModule.Current._npcShipEvents.Delay(ship, DirectiveEventDelaySeconds);
            }
        }
    }

    public static void SetDefaultPriority(ShipAi.Operation operation, NpcDirectives npc)
    {
        if (operation.FireWeapons == ShipAi.DirectivePriority.HoldFire)
        {
            operation.FireWeapons = npc.GetPriority();
        }
    }
}
