namespace Liberty.Game.Common.Ai;

public class Countermeasures
{
    public const int MaxDroppers = 8;

    public readonly PilotState Pilot;
    public float CycleTime;
    public bool Active;
    public int DropperCount;
    public ushort[] DropperIds = new ushort[MaxDroppers];

    public Countermeasures(PilotState pilot)
    {
        Pilot = pilot;
    }

    public void Initialize()
    {
        if (!Pilot.OwnShip.IsPlayer())
        {
            Active = false;
            CycleTime = 0.0f;
            DropperCount = 0;
            if (Pilot.RequiredShip.FindEquipment(DropperIds, MaxDroppers, EquipType.CountermeasureDropper) == ObjectResult.Ok)
            {
                for (int dropperIndex = 0; dropperIndex < MaxDroppers && DropperIds[dropperIndex] != 0; dropperIndex++)
                {
                    DropperCount++;
                }
            }
            Activate(true);
        }
    }

    public void Update(float deltaTime)
    {
        if (Pilot.OwnShip.IsPlayer())
        {
            return;
        }

        CycleTime += deltaTime;
        if (CycleTime >= Pilot.Personality.Countermeasure.CountermeasureUnactiveTime)
        {
            CycleTime = 0.0f;
        }
        if (CycleTime < Pilot.Personality.Countermeasure.CountermeasureActiveTime)
        {
            Activate(true);
        }
        else if (CycleTime < Pilot.Personality.Countermeasure.CountermeasureUnactiveTime && !Pilot.RequiredShip.IsPlayer())
        {
            Activate(false);
        }
    }

    public void Activate(bool enable)
    {
        if (Active == enable)
        {
            return;
        }
        for (int dropperIndex = 0; dropperIndex < DropperCount; dropperIndex++)
        {
            EquipStatus status = new EquipStatus();
            if (Pilot.RequiredShip.GetEquipmentStatus(ref status, DropperIds[dropperIndex]) == ObjectResult.Ok && status.Active != enable)
            {
                Pilot.RequiredShip.ToggleItem(DropperIds[dropperIndex], enable, ClientId.Local);
            }
        }
        Active = enable;
    }
}
