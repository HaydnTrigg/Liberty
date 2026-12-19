using System;

namespace Liberty.Client.Flight;

public class ShipLaneState
{
    public struct LaneProgress
    {
        public bool LaneSide;
        public bool RingSide;
        public bool TravelStarted;
        public bool Traveling;
        public bool Splashed;
        public bool Entered;
        public bool Exited;
    }

    public TradeLane? Lane;

    public readonly EffectInstance LaneEffect = new();
    public readonly EffectInstance TunnelEffect = new();
    public ShipLaneState.LaneProgress Progress;

    public virtual void Delete()
    {
        TunnelEffect.Delete();
        LaneEffect.Delete();
    }
}
