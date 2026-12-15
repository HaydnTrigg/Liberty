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

    public ShipLaneState()
    {
        Lane = null;
        Progress = default;
    }

    public TradeLane? Lane;

    public EffectInstance LaneEffect = new();
    public EffectInstance TunnelEffect = new();
    public ShipLaneState.LaneProgress Progress;

    protected virtual void Destruct()
    {
        TunnelEffect.Delete();
        LaneEffect.Delete();
    }

    public void Delete() => Destruct();
}
