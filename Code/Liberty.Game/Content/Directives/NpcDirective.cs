using System;
using System.Collections.Immutable;
using System.IO;
using Liberty.Game.Content.Systems;
using static System.FormattableString;

namespace Liberty.Game.Content.Directives;

public abstract class NpcDirective
{
    public abstract bool Execute(NpcDirectives? npc);

    public virtual void Read(IniFileReader ini)
    {
    }

    public abstract int GetDirectiveType();

    public void SetSourceLine(IniFileReader ini)
    {
        SourceLine = ini.GetLine();
    }

    public string SourceLine { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Line); } = "";

    public static void CreateWithPriority(int type, out NpcDelayDirective directive, int priority)
    {
        directive = (NpcDelayDirective)NpcDirective.Create(type)!;
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(int type, out NpcDockDirective directive, int priority)
    {
        directive = (NpcDockDirective)NpcDirective.Create(type)!;
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(int type, out NpcGotoDirective directive, int priority)
    {
        directive = (NpcGotoDirective)NpcDirective.Create(type)!;
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(int type, out NpcGuideDirective directive, int priority)
    {
        directive = (NpcGuideDirective)NpcDirective.Create(type)!;
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(int type, out NpcLaunchDirective directive, int priority)
    {
        directive = (NpcLaunchDirective)NpcDirective.Create(type)!;
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(int type, out NpcTractorBeamDirective directive, int priority)
    {
        directive = (NpcTractorBeamDirective)NpcDirective.Create(type)!;
        directive.Operation.FireWeapons = priority;
    }

    public static void CreateWithPriority(int type, out NpcTrailDirective directive, int priority)
    {
        directive = (NpcTrailDirective)NpcDirective.Create(type)!;
        directive.Operation.FireWeapons = priority;
    }

    public virtual void Dump(TextWriter? stream)
    {
        if (SourceLine.Length != 0)
        {
            stream!.WriteLine(Invariant($"{SourceLine}"));
        }
    }

    internal static void SubmitToGroup(NpcDirectives? npc, ShipAi.Operation? operation)
    {
        SystemInfo? system = npc!.GetSystem();
        if (system == null)
        {
            return;
        }

        foreach (NpcShip? ship in system.Ships)
        {
            if (ship!.GetId() != npc.GetId() && npc.GetLeaderId() != -1 &&
                ship.GetLeaderId() == npc.GetLeaderId())
            {
                ShipAi.SubmitState(ship.GetId(), operation);
            }
        }
    }

    internal static void ReadZone(IniFileReader ini, int mode, ShipAi.SetZoneBehaviorParameters parameters, ref string targetName)
    {
        uint valueIndex = 0;

        parameters.Mode = mode;

        if (!ini.IsValueEmpty(5))
        {
            parameters.ZoneType = 1;
            parameters.Corner.X = ini.GetValueFloat(valueIndex++);
            parameters.Corner.Y = ini.GetValueFloat(valueIndex++);
            parameters.Corner.Z = ini.GetValueFloat(valueIndex++);
            parameters.OppositeCorner.X = ini.GetValueFloat(valueIndex++);
            parameters.OppositeCorner.Y = ini.GetValueFloat(valueIndex++);
            parameters.OppositeCorner.Z = ini.GetValueFloat(valueIndex++);
        }
        else if (!ini.IsValueEmpty(3))
        {
            parameters.ZoneType = 0;
            parameters.Position.X = (float)ini.GetValueInt(valueIndex++);
            parameters.Position.Y = (float)ini.GetValueInt(valueIndex++);
            parameters.Position.Z = (float)ini.GetValueInt(valueIndex++);
            parameters.Radius = (float)ini.GetValueInt(valueIndex++);
        }
        else
        {
            parameters.ZoneType = 2;
            targetName = NameLimits.Cut(ini.GetValueString(valueIndex++), NameLimits.Nickname);
            parameters.Radius = (float)ini.GetValueInt(valueIndex++);
        }

        if (!ini.IsValueEmpty(valueIndex) && !ini.GetValueBool(valueIndex))
        {
            parameters.Mode = 2;
        }
    }

    internal static bool ExecuteZone(NpcDirectives? npc, ShipAi.SetZoneBehaviorParameters parameters, string targetName)
    {
        if (targetName.Length != 0)
        {
            parameters.Object = FindDirectiveObject(npc, targetName);
            if (NicknameId.IsNull(parameters.Object))
            {
                npc!.NextDirective();
                return true;
            }
        }

        SetDefaultPriority(parameters, npc);
        ShipAi.SubmitState(npc!.GetId(), parameters);
        SubmitToGroup(npc, parameters);

        npc.NextDirective();
        return true;
    }
    public static void ReadGotoKind(string? kind, ShipAi.GotoDirective operation)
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
        new() { Name = "NONE", Type = 0 },
        new() { Name = "BERTH", Type = 1 },
        new() { Name = "PAD", Type = 2 },
        new() { Name = "MOOR_SMALL", Type = 3 },
        new() { Name = "MOOR_MEDIUM", Type = 4 },
        new() { Name = "MOOR_LARGE", Type = 5 },
        new() { Name = "RING", Type = 6 },
        new() { Name = "JUMP_GATE", Type = 7 },
    ];

    internal static void ReadGotoPace(IniFileReader ini, uint firstValueIndex, ref string paceName, ShipAi.GotoDirective operation, ref int report)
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
            report = ini.GetValueInt(firstValueIndex + 4);
        }
    }

    internal static void ReadGuideOptions(IniFileReader ini, uint firstValueIndex, ShipAi.GuideDirective operation, ref int report)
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
            report = ini.GetValueInt(firstValueIndex + 6);
        }
    }

    internal static bool ExecuteGotoPosition(NpcDirectives? npc, string paceName, ShipAi.GotoDirective operation)
    {
        if (IsNamedObjectMissing(npc, paceName, ref operation.PaceObject))
        {
            npc!.NextDirective();
            return true;
        }

        SetDefaultPriority(operation, npc);
        DelayShipEvents(npc);
        return npc!.SubmitDirective(operation);
    }
    public static NpcDirective? Create(int type)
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
                    NpcDirective? directive = Create(key.Type);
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

    public static uint FindDirectiveObject(NpcDirectives? npc, string name)
    {
        SystemInfo? system = npc!.GetSystem();
        if (system == null)
        {
            return 0;
        }
        return system.FindObjectId(name, npc.GetController());
    }

    public static bool IsNamedObjectMissing(NpcDirectives? npc, string name, ref uint objectId)
    {
        if (name.Length == 0)
        {
            return false;
        }
        objectId = FindDirectiveObject(npc, name);
        return NicknameId.IsNull(objectId);
    }

    public static void DelayShipEvents(NpcDirectives? npc)
    {
        if (npc!.IsNpcShip())
        {
            NpcShip ship = (NpcShip)npc;
            if (!ship.IsSpacePop() && !ship.IsQuiet())
            {
                ContentModule.Current._npcShipEvents.Delay(ship, DirectiveEventDelaySeconds);
            }
        }
    }

    public static void SetDefaultPriority(ShipAi.Operation operation, NpcDirectives? npc)
    {
        if (operation.FireWeapons == 0)
        {
            operation.FireWeapons = (int)npc!.GetPriority();
        }
    }
}
