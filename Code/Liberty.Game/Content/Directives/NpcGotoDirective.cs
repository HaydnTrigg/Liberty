namespace Liberty.Game.Content.Directives;

public abstract class NpcGotoDirective : NpcDirective
{
    public ShipAi.GotoDirective Operation = new();
    public int Report = 0;

    public void SetTarget(uint target, float range, float thrust)
    {
        Operation.GotoType = 0;
        Operation.Target = target;
        Operation.Range = range;
        Operation.KeepMoving = false;
        Operation.Thrust = thrust;
    }

    public void SetTarget(in Vector position, float range, float thrust, uint paceObject, bool noCruise, bool forceCruise)
    {
        Operation.GotoType = 1;
        Operation.Position = position;
        Operation.Range = range;
        Operation.Thrust = thrust;
        Operation.KeepMoving = false;
        if (!NicknameId.IsNull(paceObject))
        {
            Operation.PaceObject = paceObject;
        }
        Operation.NoCruise = noCruise;
        Operation.ForceCruise = forceCruise;
    }
}
