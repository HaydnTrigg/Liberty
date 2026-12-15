namespace Liberty.Game.Content.Directives;

public abstract class NpcGotoDirective : NpcDirective
{
    public ShipAi.GotoDirective Operation = new();
    public StringId Report = StringId.None;

    public void SetTarget(ObjectId target, float range, float thrust)
    {
        Operation.GotoType = GotoType.Object;
        Operation.Target = target;
        Operation.Range = range;
        Operation.KeepMoving = false;
        Operation.Thrust = thrust;
    }

    public void SetTarget(in Vector position, float range, float thrust, ObjectId paceObject, bool noCruise, bool forceCruise)
    {
        Operation.GotoType = GotoType.Position;
        Operation.Position = position;
        Operation.Range = range;
        Operation.Thrust = thrust;
        Operation.KeepMoving = false;
        if (paceObject.IsValid)
        {
            Operation.PaceObject = paceObject;
        }
        Operation.NoCruise = noCruise;
        Operation.ForceCruise = forceCruise;
    }
}
