using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class NpcShip : NpcDirectives, ShipAi.IContentCallback
{
    public override bool IsNpcShip()
    {
        return true;
    }

    public ContentPlayer? GetHailedBy()
    {
        return HailedBy;
    }

    public double GetHailTime()
    {
        return HailTime;
    }

    public float GetDespawnTime()
    {
        return DespawnTime;
    }

    public void SetDespawnTime(float time)
    {
        DespawnTime = time;
    }

    public void SetDespawnTimer(float value)
    {
        DespawnTimer = value;
    }

    public bool HasLabel(uint label)
    {
        return Labels.Contains(label);
    }

    public CountedReference<MetaBehavior> Behavior = new();

    public List<uint> Labels = new();

    public FleeDestinationType FleeMode;

    public float FleeDistance;

    public Vector FleePosition;

    public ObjectId FleeObject;

    public ContentPlayer? HailedBy;

    public double HailTime;

    public bool Quiet;

    public NpcCreationType CreationType;

    public int ReportCountdown;

    public float DespawnTime;

    public float DespawnTimer;

    public IdString Pilot = new();

    public ShipAi.Personality Personality = new();

    public NpcShip(NpcShipInfo info) : base(info)
    {
        HailedBy = null;
        HailTime = -1.0;
        Quiet = false;
        CreationType = info.CreationType;
        ReportCountdown = ReportCountdownStart;
        DespawnTime = info.DespawnTime;
        DespawnTimer = info.DespawnTimer;

        ((IReferenceCounted)info.Reputation.Required).AddReference();

        SpaceObjects.ShipInfo ship = new();
        ship.Loadout = info.Loadout;
        ship.ArchetypeId = ShipArchetype;
        ship.HitPoints = info.HitPoints;
        ship.System = RequiredSystem.GetId();
        ship.Position = info.Position;
        ship.Orientation = info.Orientation;
        ship.AngularVelocity = ship.Velocity = new Vector(0.0f, 0.0f, 0.0f);
        ship.Controller = Controller;
        ship.Base = info.Base != null ? info.Base.Base : BaseId.None;

        foreach (GoodCount good in info.Cargo)
        {
            SpaceObjects.CargoDescription cargo = new();
            cargo.Count = good.Count;
            cargo.Good = good.Id;
            ship.Cargo.Append(cargo);
        }

        ship.Costume = info.Costume;
        ship.Vibe = info.Reputation.Required.GetReputation();
        ship.VoiceId = info.Voice;
        ship.Rank = (uint)info.Level;
        Labels.Clear();
        Labels.AddRange(info.Labels);
        CreationType = info.CreationType;
        SpaceObjects.Create(ref Id, ship);

        Personality.CopyFrom(info.Personality);
        Personality.Job.WantedCargoCount = GetFactionScanCargo(Personality.Job.WantedCargo, ShipAi.Personality.JobSettings.WantedCargoCapacity);

        ShipAi.SetPersonalityParameters parameters = new();
        parameters.PersonalityValid = true;
        parameters.Personality.CopyFrom(Personality);

        int stateGraph = info.StateGraph;
        if (stateGraph == -1)
        {
            stateGraph = StateGraphs.GetStateGraph("NOTHING", StateGraphs.GraphType.Leader);
        }
        parameters.StateGraph = stateGraph;
        parameters.ContentCallback = this;
        parameters.DirectiveCallback = this;
        ShipAi.SubmitState(Id, parameters);

        SetPriority(ShipAi.DirectivePriority.HoldFire);
        SetDirectives(info.Directives, ShipAi.DirectivePriority.HoldFire);

        if (info.Behavior != null)
        {
            if (info.Behavior.Type == MetaBehaviorType.None)
            {
                Behavior.Release();
            }
            else
            {
                info.Behavior.Owner = this;

                bool start = true;
                if (info.SpawnObject != ObjectId.None)
                {
                    ObjectType type = ObjectType.None;
                    SpaceObjects.GetType(info.SpawnObject, ref type);
                    if (!type.IsGate)
                    {
                        start = false;
                    }
                }
                SetBehavior(info.Behavior, start);
            }
        }

        ClearFlee();
    }

    protected override void Destruct()
    {
        ((IReferenceCounted)RequiredReputation).Release();
        Behavior.Dispose();
        base.Destruct();
    }

    public int GetRank()
    {
        float rank = 0.0f;
        Reputations.GetRank(RequiredReputation.GetReputation(), ref rank);
        return FloatToInt(rank);
    }

    public virtual ShipAi.Personality GetPersonality()
    {
        return Personality;
    }

    public void SetFleePosition(in Vector position, float distance)
    {
        FleeMode = FleeDestinationType.Position;
        FleePosition = position;
        FleeDistance = distance;
    }

    public void SetFleeObject(ObjectId @object, float distance, bool dock)
    {
        FleeObject = @object;
        FleeDistance = distance;
        FleeMode = dock ? FleeDestinationType.Dock : FleeDestinationType.Object;
    }

    public void SetHailedBy(ContentPlayer player)
    {
        HailTime = GameSupport.GetGameTime();
        HailedBy = player;
    }

    public void ClearFlee()
    {
        FleeMode = FleeDestinationType.None;
        FleePosition = new Vector(0.0f, 0.0f, 0.0f);
        FleeObject = ObjectId.None;
        FleeDistance = 0.0f;
    }

    public NpcReputation GetShipReputation()
    {
        return (NpcReputation)RequiredReputation;
    }

    public override void DirectiveEvent()
    {
        base.DirectiveEvent();
        if (DirectivesDone() && Behavior.Object != null)
        {
            Behavior.Object.DirectiveEvent();
        }
    }

    public void SetQuiet(bool quiet)
    {
        this.Quiet = quiet;
        if (quiet)
        {
            ContentModule.Current._npcShipEvents.Cancel(this);
        }
    }

    public bool IsQuiet()
    {
        return Quiet;
    }

    public virtual void ShipInSightsEvent(ObjectId @object)
    {
        InsightsMessage message = new();
        message.Ship = Id;
        message.Object = @object;
        message.System = RequiredSystem.GetId();
        Controllers.SendMessage(ContentModule.Current._spaceSupportId, message);
    }

    public virtual void CombatDriftEvent()
    {
        CombatDriftMessage message = new();
        message.Ship = Id;
        message.System = RequiredSystem.GetId();
        Controllers.SendMessage(ContentModule.Current._spaceSupportId, message);
    }

    public virtual void CombatStateNotification(CombatState type, ObjectId sender, ObjectId receiver)
    {
        CombatStateMessage message = new();
        message.Type = type;
        message.Sender = sender;
        message.Receiver = receiver;
        message.System = RequiredSystem.GetId();

        InCombat = type == CombatState.Attacking;
        Controllers.SendMessage(ObjectIds.All, message);
    }

    public void ReportTarget()
    {
        if (--ReportCountdown > 0)
        {
            return;
        }

        ShipTargetMessage message = new();
        message.Target = FormattedStringIds.IdsSpace;
        if (Directives.Count != 0)
        {
            NpcDirective directive = Directives[0];
            switch (directive.GetDirectiveType())
            {
                case NpcDirectiveType.GotoShip:
                case NpcDirectiveType.GotoSpline:
                case NpcDirectiveType.GotoPosition:
                    message.Target = ((NpcGotoDirective)directive).Report;
                    break;

                case NpcDirectiveType.Follow:
                    message.Target = ((NpcFollowObjectDirective)directive).Report;
                    break;

                case NpcDirectiveType.Guide:
                    message.Target = ((NpcGuideDirective)directive).Report;
                    break;

                case NpcDirectiveType.GuideShip:
                    message.Target = ((NpcGuideShipDirective)directive).Report;
                    break;
            }
        }
        Controllers.SendMessage(GetController(), message);
    }

    private int GetFactionScanCargo(global::System.Span<ArchetypeId> cargo, int maxCount)
    {
        FactionProperties? properties = FactionProperties.Find(RequiredReputation.GetAffiliation());
        if (properties == null)
        {
            return 0;
        }
        int count = 0;
        foreach (ScanCargo entry in properties.Scan.Cargo)
        {
            if (count >= maxCount)
            {
                break;
            }
            cargo[count++] = entry.Archetype;
        }
        return count;
    }

    public virtual void TetherObjectEvent(ObjectId ship, ObjectId @object, ShipAi.IContentCallback.TetherStatusType status, in Vector position)
    {
        if (Quiet || ContentModule.Current._npcShipEvents.LastTether == status)
        {
            return;
        }
        SystemInfo? system = GetSystem();
        if (system == null)
        {
            return;
        }

        uint line = 0;
        uint voice = 0;
        SpaceObjects.GetVoiceId(Id, ref voice);
        switch (status)
        {
            case ShipAi.IContentCallback.TetherStatusType.EnterNear:
                line = GetBehaviorLine(BehaviorLine.EnterNearTether, voice);
                ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                break;

            case ShipAi.IContentCallback.TetherStatusType.EnterFar:
                line = GetBehaviorLine(BehaviorLine.EnterFarTether, voice);
                ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                break;

            case ShipAi.IContentCallback.TetherStatusType.ExitFar:
                line = GetBehaviorLine(BehaviorLine.ExitFarTether, voice);
                ContentModule.Current._npcShipEvents.SetReportLine(this, (int)line);
                ContentModule.Current._npcShipEvents.DelayTether(this, @object, status, in position);
                break;
        }

        if (!NicknameId.IsNull(line))
        {
            system.SendComm(Id, @object, line, 0, StringId.None, null, 0.5f);
        }

        ShipTetherMessage message = new();
        message.Ship = ship;
        message.Object = @object;
        Controllers.SendMessage(GetController(), message);
    }

    public virtual void LeadObjectEvent(ObjectId @object, ShipAi.IContentCallback.LeadProgressType status, float distance, in Vector position)
    {
        SystemInfo? system = GetSystem();
        if (!Quiet && ContentModule.Current._npcShipEvents.LastLead != status && system != null)
        {
            uint line = 0;
            uint voice = 0;
            SpaceObjects.GetVoiceId(Id, ref voice);

            BehaviorLine delayedLine = BehaviorLine.None;
            switch (status)
            {
                case ShipAi.IContentCallback.LeadProgressType.FollowStartNear:
                    line = GetBehaviorLine(BehaviorLine.GoToPositive, voice);
                    ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                    break;

                case ShipAi.IContentCallback.LeadProgressType.FollowStartFar:
                    if (ContentModule.Current._npcShipEvents.LastLead != ShipAi.IContentCallback.LeadProgressType.FollowEndClose)
                    {
                        line = GetBehaviorLine(BehaviorLine.GoToFlat, voice);
                        ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                    }
                    break;

                case ShipAi.IContentCallback.LeadProgressType.NotClosing:
                    delayedLine = BehaviorLine.GoToNegative;
                    break;

                case ShipAi.IContentCallback.LeadProgressType.KeepingUp:
                case ShipAi.IContentCallback.LeadProgressType.FollowOnCourse:
                    ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                    break;

                case ShipAi.IContentCallback.LeadProgressType.FollowEndOffCourse:
                    delayedLine = BehaviorLine.FollowPositiveApproachOff;
                    break;

                case ShipAi.IContentCallback.LeadProgressType.FollowEndClose:
                    if (ContentModule.Current._npcShipEvents.LastLead != ShipAi.IContentCallback.LeadProgressType.FollowStartFar)
                    {
                        delayedLine = BehaviorLine.FollowFlat;
                    }
                    break;

                case ShipAi.IContentCallback.LeadProgressType.FollowEndStopped:
                    delayedLine = BehaviorLine.FollowNegative;
                    break;
            }

            if (delayedLine != BehaviorLine.None)
            {
                line = GetBehaviorLine(delayedLine, voice);
                ContentModule.Current._npcShipEvents.SetReportLine(this, (int)line);
                ContentModule.Current._npcShipEvents.DelayLead(this, @object, status, distance, in position);
            }

            if (!NicknameId.IsNull(line))
            {
                system.SendComm(Id, @object, line, 0, StringId.None, null, 0.5f);
            }
        }
    }

    public void Destroy()
    {
        SpaceObjects.Destroy(Id, DestroyType.Vanish);
    }

    public void Relocate(SystemInfo? system, Vector? position, Matrix3? orientation)
    {
        if (System != null)
        {
            System.RemoveShip(Id, false);
        }

        SystemId systemId = SystemId.None;
        if (system != null)
        {
            systemId = system.GetId();
        }
        else if (System != null)
        {
            NpcSystemExitMessage message = new();
            message.Ship = Id;
            message.System = System.GetId();
            Controllers.SendMessage(GetController(), message);
        }

        Vector placedPosition = position ?? new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 placedOrientation = orientation ?? default;

        NpcGroups.RelocateShip(Id, systemId, in placedPosition, in placedOrientation);
        if (system != null)
        {
            system.AddShip(this);
        }
        else
        {
            System = null;
        }
    }

    public virtual void ScanStateChange(bool scanning)
    {
        if (Behavior.Object != null)
        {
            Behavior.Object.ScanStateChange(scanning);
        }
    }

    public void SetBehavior(MetaBehaviorInfo info, bool start)
    {
        if (Behavior.Object != null)
        {
            ShipAi.CancelDirective cancel = new();
            SubmitDirective(cancel);
            Behavior.Release();
        }

        if (info.Type != MetaBehaviorType.None)
        {
            MetaBehavior.Create(info, Behavior);
            if (start && Directives.Count == 0)
            {
                Behavior.Required.Apply();
            }
        }
    }

    public void SetBehavior(MetaBehavior? newBehavior, bool start, bool reset)
    {
        if (newBehavior != null)
        {
            Behavior.CopyFrom(newBehavior);
            Behavior.Required.SetOwner(this);
            if (reset)
            {
                Behavior.Required.Reset();
            }
            if (start && Directives.Count == 0)
            {
                Behavior.Required.Apply();
            }
        }
        else
        {
            if (Behavior.Object != null)
            {
                ShipAi.CancelDirective cancel = new();
                SubmitDirective(cancel);
            }
            Behavior.Release();
        }
    }

    public void UpdateBehavior(ControllerMessage message)
    {
        if (Behavior.Object != null)
        {
            Behavior.Object.HandleEvent(message);
            if (Behavior.Object.IsDone())
            {
                Behavior.Release();
            }
        }
    }

    public MetaBehaviorType GetBehaviorType()
    {
        if (Behavior.Object != null)
        {
            return Behavior.Object.GetBehaviorType();
        }
        return MetaBehaviorType.None;
    }

    public MetaBehavior? GetBehavior()
    {
        return Behavior.Object;
    }

    public virtual NpcCreationType GetCreationType()
    {
        return CreationType;
    }

    public virtual bool RequestFleeDestination(ShipAi.IContentCallback.FleeReason reason, ref FleeDestinationType type, ref Vector position, ref ObjectId @object, ref float distance)
    {
        bool result = false;

        if (FleeMode != FleeDestinationType.None)
        {
            type = FleeMode;
            if (FleeMode == FleeDestinationType.Position)
            {
                position = FleePosition;
            }
            else
            {
                @object = FleeObject;
            }
            distance = FleeDistance;
            result = true;
        }
        else if (Behavior.Object != null)
        {
            FleeDestinationType kind = type;
            result = Behavior.Object.GetDestination(ref kind, ref position, ref @object, ref distance);
            type = kind;
            if (result)
            {
                Vector target = new Vector(0.0f, 0.0f, 0.0f);
                switch (kind)
                {
                    case FleeDestinationType.Object:
                    case FleeDestinationType.Dock:
                    {
                        Matrix3 orientation = default;
                        SpaceObjects.GetLocation(@object, ref target, ref orientation);
                        break;
                    }

                    case FleeDestinationType.Position:
                        target = position;
                        break;
                }

                NpcGotoDirective directive = (NpcGotoDirective)NpcDirective.Require(NpcDirectiveType.GotoPosition);
                directive.SetTarget(in target, distance, -1.0f, ObjectId.None, false, false);
                Current = directive;
            }
        }

        FleeMessage message = new();
        message.Ship = Id;
        message.Reason = reason;
        message.System = RequiredSystem.GetId();
        Controllers.SendMessage(ContentModule.Current._spaceSupportId, message);
        return result;
    }

    internal const int ReportCountdownStart = 5;

    private static readonly ImmutableArray<string> s_behaviorLines =
    [
        "bc_enter_dist_follow",
        "bc_exit_dist_follow",
        "bc_enter_near_teth",
        "bc_enter_far_teth",
        "bc_exit_far_teth",
        "bc_goto_pos",
        "bc_goto_flat",
        "bc_goto_neg",
        "bc_follow_pos_app_off",
        "bc_follow_flat",
        "bc_follow_neg",
        "bc_giving_up",
    ];

    private static uint GetBehaviorLine(BehaviorLine behaviorLine, uint voice)
    {
        if (GcsLineParts.GetLineVariant(s_behaviorLines[(int)behaviorLine], "", voice, out string text))
        {
            return GameApi.GetNicknameId(text);
        }
        return 0;
    }
}
