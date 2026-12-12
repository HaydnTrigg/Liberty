using System.Collections.Generic;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Players;

public class PlayerShip : NpcDirectives
{
    public uint LastJumpObject;

    public double PeaceTime;

    public List<PlayerThreat> NearThreats = new();

    public int ThreatCount;

    public PlayerShip(PlayerShipInfo? info) : base(info)
    {
        LastJumpObject = 0;
        PeaceTime = ContentTime.NotSet;
        ThreatCount = 0;

        Id = info!.Ship;

        ShipAi.SetPersonalityParameters parameters = new();
        parameters.PersonalityValid = false;
        parameters.StateGraph = StateGraphs.GetStateGraph("PLAYER", (StateGraphs.GraphType)0);
        parameters.ContentCallback = null;
        parameters.DirectiveCallback = null;
        ShipAi.SubmitState(Id, parameters);
    }

    public void SetLastJumpObject(uint target)
    {
        this.LastJumpObject = target;

        ObjectType type = ObjectType.None;
        SpaceObjects.GetType(target, ref type);

        ContentPlayer? player = ContentPlayer.FindByShip(GetId());
        if (player != null && (type & ObjectType.JumpHole) != 0)
        {
            player.Stats.VisitHole(target);

            uint system = 0;
            uint targetHole = 0;
            SpaceObjects.GetJumpTarget(target, ref system, ref targetHole);
            player.Stats.VisitHole(targetHole);
        }
    }

    public void Update(float time)
    {
        foreach (PlayerThreat threat in NearThreats)
        {
            threat.TimeUnseen += time;
        }

        SystemInfo? shipSystem = GetSystem();
        Vector position = GetPosition();
        foreach (NpcShip? npc in shipSystem!.Ships)
        {
            Vector offset = npc!.GetPosition() - position;
            if (offset.MagnitudeSquared() > ThreatRange * ThreatRange)
            {
                continue;
            }

            PlayerThreat? known = NearThreats.Find(threat => threat.Npc == npc);

            float attitude = 0.0f;
            if (known != null)
            {
                if (GameApi.SinglePlayer())
                {
                    Reputations.GetAttitude(npc.Reputation!.GetReputation(), Reputation!.GetReputation(), ref attitude);
                    if (attitude > ReputationScale.Hostile)
                    {
                        continue;
                    }
                }
                known.TimeUnseen = 0.0f;
            }
            else
            {
                Reputations.GetAttitude(npc.Reputation!.GetReputation(), Reputation!.GetReputation(), ref attitude);
                if (attitude <= ReputationScale.Hostile)
                {
                    NearThreats.Add(new PlayerThreat(npc));
                    ThreatCount++;
                }
            }
        }

        NearThreats.RemoveAll(threat => threat.TimeUnseen != 0.0f);

        if (NearThreats.Count == 0)
        {
            if (InCombat)
            {
                InCombat = false;
                PeaceTime = GameSupport.GetGameTime();
                ThreatCount = 0;

                SystemInfo? system = GetSystem();
                if (system != null)
                {
                    system.SetShipsVoices(true);
                }
            }
        }
        else if (!InCombat)
        {
            InCombat = true;
            PeaceTime = ContentTime.NotSet;

            SystemInfo? system = GetSystem();
            if (system != null)
            {
                system.SetShipsVoices(false);
            }
        }
    }

    public double GetPeaceTime()
    {
        return PeaceTime;
    }

    public void ResetThreats()
    {
        InCombat = false;
        PeaceTime = ContentTime.NotSet;
        ThreatCount = 0;
    }

    public int GetThreatCount()
    {
        return ThreatCount;
    }

    internal const float ThreatRange = 2500.0f;

    public const string ScriptNickname = "Player";
}
