namespace Liberty.Game.Common.Ai;

public class Countermeasures
{
    public PilotState? Pilot;
    public float CycleTime;
    public bool Active;
    public int DropperCount;
    public ushort[] DropperIds = new ushort[8];

    public void Initialize(PilotState? pilot)
    {
        if (pilot == null || pilot.Ship.Get() == null)
        {
            return;
        }

        Pilot = pilot;
        if (!Pilot.OwnShip.IsPlayer())
        {
            Active = false;
            CycleTime = 0.0f;
            DropperCount = 0;
            if (Pilot.Ship.Get().FindEquipment(DropperIds, 8, EquipType.CountermeasureDropper) == 0)
            {
                for (int dropperIndex = 0; dropperIndex < 8 && DropperIds[dropperIndex] != 0; dropperIndex++)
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
        else if (CycleTime < Pilot.Personality.Countermeasure.CountermeasureUnactiveTime && !Pilot.Ship.Get().IsPlayer())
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
            if (Pilot.Ship.Get().GetEquipmentStatus(status, DropperIds[dropperIndex]) == 0 && status.Active != enable)
            {
                Pilot.Ship.Get().ToggleItem(DropperIds[dropperIndex], enable, -1);
            }
        }
        Active = enable;
    }
}
