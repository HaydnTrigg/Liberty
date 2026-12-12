using System.Collections.Generic;
using System.Collections.Immutable;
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

    public int FleeMode;

    public float FleeDistance;

    public Vector FleePosition;

    public uint FleeObject;

    public ContentPlayer? HailedBy;

    public double HailTime;

    public bool Quiet;

    public int CreationType;

    public int ReportCountdown;

    public float DespawnTime;

    public float DespawnTimer;

    public IdString Pilot = new();

    public ShipAi.Personality Personality = new();

    public NpcShip(NpcShipInfo? info) : base(info)
    {
        HailedBy = null;
        HailTime = -1.0;
        Quiet = false;
        CreationType = info.CreationType;
        ReportCountdown = 5;
        DespawnTime = info.DespawnTime;
        DespawnTimer = info.DespawnTimer;

        ((IReferenceCounted)info.Reputation.Object).AddReference();

        SpaceObjects.ShipInfo ship = new();
        ship.Loadout = info.Loadout;
        ship.ArchetypeId = ShipArchetype;
        ship.HitPoints = info.HitPoints;
        ship.System = info.System.GetId();
        ship.Position = info.Position;
        ship.Orientation = info.Orientation;
        ship.AngularVelocity = ship.Velocity = new Vector(0.0f, 0.0f, 0.0f);
        ship.Controller = Controller;
        ship.Base = info.Base != null ? info.Base.Base : 0;

        foreach (GoodCount good in info.Cargo)
        {
            SpaceObjects.CargoDescription cargo = new();
            cargo.Count = good.Count;
            cargo.Good = good.Id;
            ship.Cargo.Append(cargo);
        }

        ship.Costume = info.Costume;
        ship.Vibe = info.Reputation.Object.GetReputation();
        ship.VoiceId = info.Voice;
        ship.Rank = (uint)info.Level;
        Labels.Clear();
        Labels.AddRange(info.Labels);
        CreationType = info.CreationType;
        SpaceObjects.Create(ref Id, ship);

        Personality.CopyFrom(info.Personality);
        Personality.Job.WantedGoodCount = GetFactionScanCargo(Personality.Job.WantedGoods, 16);

        ShipAi.SetPersonalityParameters parameters = new();
        parameters.PersonalityValid = true;
        parameters.Personality.CopyFrom(Personality);

        int stateGraph = info.StateGraph;
        if (stateGraph == -1)
        {
            stateGraph = StateGraphs.GetStateGraph("NOTHING", (StateGraphs.GraphType)0);
        }
        parameters.StateGraph = stateGraph;
        parameters.ContentCallback = this;
        parameters.DirectiveCallback = this;
        ShipAi.SubmitState(Id, parameters);

        SetPriority((ShipAi.DirectivePriority)0);
        SetDirectives(info.Directives, (ShipAi.DirectivePriority)0);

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
                if (info.SpawnObject != 0)
                {
                    ObjectType type = ObjectType.None;
                    SpaceObjects.GetType(info.SpawnObject, ref type);
                    if ((type & ObjectType.Gates) == 0)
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
        ((IReferenceCounted)Reputation).Release();
        Behavior.Dispose();
        base.Destruct();
    }

    public int GetRank()
    {
        float rank = 0.0f;
        Reputations.GetRank(Reputation.GetReputation(), ref rank);
        return FloatToInt(rank);
    }

    public virtual ShipAi.Personality? GetPersonality()
    {
        return Personality;
    }

    public void SetFleePosition(in Vector position, float distance)
    {
        FleeMode = 1;
        FleePosition = position;
        FleeDistance = distance;
    }

    public void SetFleeObject(uint @object, float distance, bool dock)
    {
        FleeObject = @object;
        FleeDistance = distance;
        FleeMode = dock ? 3 : 2;
    }

    public void SetHailedBy(ContentPlayer? player)
    {
        HailTime = GameSupport.GetGameTime();
        HailedBy = player;
    }

    public void ClearFlee()
    {
        FleeMode = 0;
        FleePosition = new Vector(0.0f, 0.0f, 0.0f);
        FleeObject = 0;
        FleeDistance = 0.0f;
    }

    public NpcReputation? GetShipReputation()
    {
        return (NpcReputation?)Reputation;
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

    public virtual void ShipInSightsEvent(uint @object)
    {
        ShipObjectMessage message = new();
        message.Ship = Id;
        message.Object = @object;
        message.System = GetSystem().GetId();
        ContentMessage.Send(ContentModule.Current._spaceSupportId, ContentMessage.Insights, message);
    }

    public virtual void CombatDriftEvent()
    {
        ShipSystemMessage message = new();
        message.Ship = Id;
        message.System = GetSystem().GetId();
        ContentMessage.Send(ContentModule.Current._spaceSupportId, ContentMessage.CombatDrift, message);
    }

    public virtual void CombatStateNotification(ShipAi.IContentCallback.CombatState type, uint sender, uint receiver)
    {
        CombatStateMessage message = new();
        message.Type = type;
        message.Sender = sender;
        message.Receiver = receiver;
        message.System = GetSystem().GetId();

        InCombat = type == (ShipAi.IContentCallback.CombatState)0;
        ContentMessage.Send(ObjectIds.All, ContentMessage.CombatState, message);
    }

    public void ReportTarget()
    {
        if (--ReportCountdown > 0)
        {
            return;
        }

        ShipTargetMessage message = new();
        message.Target = 1;
        if (Directives.Count != 0)
        {
            NpcDirective? directive = Directives[0];
            switch (directive.GetDirectiveType())
            {
                case NpcDirectiveType.GotoShip:
                case NpcDirectiveType.GotoSpline:
                case NpcDirectiveType.GotoPosition:
                    message.Target = (uint)((NpcGotoDirective)directive).Report;
                    break;

                case NpcDirectiveType.Follow:
                    message.Target = (uint)((NpcFollowObjectDirective)directive).Report;
                    break;

                case NpcDirectiveType.Guide:
                    message.Target = (uint)((NpcGuideDirective)directive).Report;
                    break;

                case NpcDirectiveType.GuideShip:
                    message.Target = (uint)((NpcGuideShipDirective)directive).Report;
                    break;
            }
        }
        ContentMessage.Send(GetController(), ContentMessage.ShipTarget, message);
    }

    private int GetFactionScanCargo(global::System.Span<uint> goods, int maxCount)
    {
        FactionProperties? properties = FactionProperties.Find(Reputation.GetAffiliation());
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
            goods[count++] = entry.Archetype;
        }
        return count;
    }

    public virtual void TetherObjectEvent(uint ship, uint @object, ShipAi.IContentCallback.TetherStatusType status, in Vector position)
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
        switch ((int)status)
        {
            case 1:
                line = GetBehaviorLine(2, voice);
                ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                break;

            case 2:
                line = GetBehaviorLine(3, voice);
                ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                break;

            case 3:
                line = GetBehaviorLine(4, voice);
                ContentModule.Current._npcShipEvents.SetReportLine(this, (int)line);
                ContentModule.Current._npcShipEvents.DelayTether(this, @object, status, in position);
                break;
        }

        if (!NicknameId.IsNull(line))
        {
            system.SendComm(Id, @object, line, 0, 0, null, 0.5f);
        }

        ShipTetherMessage message = new();
        message.Ship = ship;
        message.Object = @object;
        ContentMessage.Send(GetController(), ContentMessage.ShipTether, message);
    }

    public virtual void LeadObjectEvent(uint @object, ShipAi.IContentCallback.LeadProgressType status, float distance, in Vector position)
    {
        SystemInfo? system = GetSystem();
        if (!Quiet && ContentModule.Current._npcShipEvents.LastLead != status && system != null)
        {
            uint line = 0;
            uint voice = 0;
            SpaceObjects.GetVoiceId(Id, ref voice);

            int delayedLineIndex = -1;
            switch ((int)status)
            {
                case 1:
                    line = GetBehaviorLine(5, voice);
                    ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                    break;

                case 2:
                    if ((int)ContentModule.Current._npcShipEvents.LastLead != 7)
                    {
                        line = GetBehaviorLine(6, voice);
                        ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                    }
                    break;

                case 3:
                    delayedLineIndex = 7;
                    break;

                case 4:
                case 5:
                    ContentModule.Current._npcShipEvents.Delay(this, 1.0f);
                    break;

                case 6:
                    delayedLineIndex = 8;
                    break;

                case 7:
                    if ((int)ContentModule.Current._npcShipEvents.LastLead != 2)
                    {
                        delayedLineIndex = 9;
                    }
                    break;

                case 8:
                    delayedLineIndex = 10;
                    break;
            }

            if (delayedLineIndex != -1)
            {
                line = GetBehaviorLine(delayedLineIndex, voice);
                ContentModule.Current._npcShipEvents.SetReportLine(this, (int)line);
                ContentModule.Current._npcShipEvents.DelayLead(this, @object, status, distance, in position);
            }

            if (!NicknameId.IsNull(line))
            {
                system.SendComm(Id, @object, line, 0, 0, null, 0.5f);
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

        uint systemId = 0;
        if (system != null)
        {
            systemId = system.GetId();
        }
        else if (System != null)
        {
            ShipSystemMessage message = new();
            message.Ship = Id;
            message.System = System.GetId();
            ContentMessage.Send(GetController(), ContentMessage.NpcSystemExit, message);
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
                Behavior.Object.Apply();
            }
        }
    }

    public void SetBehavior(MetaBehavior? newBehavior, bool start, bool reset)
    {
        if (newBehavior != null)
        {
            Behavior.CopyFrom(newBehavior);
            Behavior.Object.SetOwner(this);
            if (reset)
            {
                Behavior.Object.Reset();
            }
            if (start && Directives.Count == 0)
            {
                Behavior.Object.Apply();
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

    public void UpdateBehavior(uint @event, object? data)
    {
        if (Behavior.Object != null)
        {
            Behavior.Object.HandleEvent((int)@event, data);
            if (Behavior.Object.IsDone())
            {
                Behavior.Release();
            }
        }
    }

    public int GetBehaviorType()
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

    public virtual ShipAi.IContentCallback.CreationType GetCreationType()
    {
        switch (CreationType)
        {
            case 0:
                return (ShipAi.IContentCallback.CreationType)2;
            case 1:
                return (ShipAi.IContentCallback.CreationType)1;
            case 2:
                return (ShipAi.IContentCallback.CreationType)0;
            default:
                return (ShipAi.IContentCallback.CreationType)3;
        }
    }

    public virtual bool RequestFleeDestination(ShipAi.IContentCallback.FleeReason reason, ref int type, ref Vector position, ref uint @object, ref float distance)
    {
        bool result = false;

        if (FleeMode != 0)
        {
            switch (FleeMode)
            {
                case 1:
                    type = 3;
                    position = FleePosition;
                    distance = FleeDistance;
                    result = true;
                    break;

                case 2:
                    type = 1;
                    @object = FleeObject;
                    distance = FleeDistance;
                    result = true;
                    break;

                case 3:
                    type = 2;
                    @object = FleeObject;
                    distance = FleeDistance;
                    result = true;
                    break;
            }
        }
        else if (Behavior.Object != null)
        {
            int kind = type;
            result = Behavior.Object.GetDestination(ref kind, ref position, ref @object, ref distance);
            type = kind;
            if (result)
            {
                Vector target = new Vector(0.0f, 0.0f, 0.0f);
                switch (kind)
                {
                    case 1:
                    case 2:
                    {
                        Matrix3 orientation = default;
                        SpaceObjects.GetLocation(@object, ref target, ref orientation);
                        break;
                    }

                    case 3:
                        target = position;
                        break;
                }

                NpcGotoDirective? directive = (NpcGotoDirective?)NpcDirective.Create(NpcDirectiveType.GotoPosition);
                directive.SetTarget(in target, distance, -1.0f, 0, false, false);
                Current = directive;
            }
        }

        ShipObjectMessage message = new();
        message.Ship = Id;
        message.Object = (uint)reason;
        message.System = GetSystem().GetId();
        ContentMessage.Send(ContentModule.Current._spaceSupportId, ContentMessage.Flee, message);
        return result;
    }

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

    private static uint GetBehaviorLine(int lineIndex, uint voice)
    {
        if (GcsLineParts.GetLineVariant(s_behaviorLines[lineIndex], "", voice, out string text))
        {
            return GameApi.GetNicknameId(text);
        }
        return 0;
    }
}
