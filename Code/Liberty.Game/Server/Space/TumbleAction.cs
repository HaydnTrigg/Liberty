namespace Liberty.Game.Server.Space;

public class TumbleAction : ServerFuseAction
{
    public TumbleAction()
    {
        AngularDragScale = 1.0f;
        TurnThrottleLow = new Vector(0.0f, 0.0f, 0.0f);
        TurnThrottleHigh = new Vector(1.0f, 1.0f, 1.0f);
        ThrottleLow = 0.0f;
        ThrottleHigh = 0.0f;
        EngineKill = false;
    }

    protected internal float AngularDragScale;
    protected internal Vector TurnThrottleLow;
    protected internal Vector TurnThrottleHigh;
    protected internal float ThrottleLow;
    protected internal float ThrottleHigh;
    protected internal bool EngineKill;

    public override FuseAction Clone()
    {
        TumbleAction action = new TumbleAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ReadFuseActionValue(ini))
            {
                continue;
            }

            if (ini.IsValue("ang_drag_scale"))
            {
                AngularDragScale = ini.GetValueFloat(0);
            }
            else if (ini.IsValue("turn_throttle_x"))
            {
                TurnThrottleLow.X = ini.GetValueFloat(0);
                TurnThrottleHigh.X = ini.GetValueFloat(1);
            }
            else if (ini.IsValue("turn_throttle_y"))
            {
                TurnThrottleLow.Y = ini.GetValueFloat(0);
                TurnThrottleHigh.Y = ini.GetValueFloat(1);
            }
            else if (ini.IsValue("turn_throttle_z"))
            {
                TurnThrottleLow.Z = ini.GetValueFloat(0);
                TurnThrottleHigh.Z = ini.GetValueFloat(1);
            }
            else if (ini.IsValue("throttle"))
            {
                ThrottleLow = ini.GetValueFloat(0);
                ThrottleHigh = ini.GetValueFloat(1);
            }
            else if (ini.IsValue("engine_kill"))
            {
                EngineKill = ini.GetValueBool(0);
            }
        }
        return true;
    }

    public override void Trigger(ObjectId @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            Ship? ship = Owner?.GetCommonObject() as Ship;
            if (RequiredOwner.CommonSimpleObject().GetOwnerPlayer() == ClientId.None && ship != null)
            {
                EquippedObject equippedObject = RequiredOwner.CommonEquippedObject();
                if (equippedObject.GetBehaviorInterface() == null)
                {
                    ship.AngularDragFactor = AngularDragScale;

                    Vector turn = default;
                    turn.X = GameRandom.NextSingle(TurnThrottleLow.X, TurnThrottleHigh.X);
                    turn.Y = GameRandom.NextSingle(TurnThrottleLow.Y, TurnThrottleHigh.Y);
                    turn.Z = GameRandom.NextSingle(TurnThrottleLow.Z, TurnThrottleHigh.Z);
                    RequiredOwner.SetAxisThrottle(RequiredOwner.GetTransform().Rotate(turn));
                    RequiredOwner.SetThrottle(GameRandom.NextSingle(ThrottleLow, ThrottleHigh));

                    if (EngineKill)
                    {
                        EquipTraverser traverser = new EquipTraverser(EquipType.Engine);
                        Equip? engine;
                        while ((engine = equippedObject.EquipManager.Traverse(traverser)) != null)
                        {
                            RequiredOwner.ToggleItem(engine.GetId(), false, ClientId.None);
                        }
                    }
                }
            }
        }
        base.Trigger(@object, subObject);
    }

    protected internal void CopyArchetypeProperties(TumbleAction other)
    {
        base.CopyArchetypeProperties(other);
        AngularDragScale = other.AngularDragScale;
        ThrottleLow = other.ThrottleLow;
        ThrottleHigh = other.ThrottleHigh;
        EngineKill = other.EngineKill;
    }
}
