namespace Liberty.Game.Common;

public interface ISwitchableController : PhysicsSystem.IController
{
    SwitchableControllerState SwitchableControllerState { get; }

    ref bool Enabled => ref SwitchableControllerState.Enabled;

    bool IsControllerEnabled()
    {
        return IsControllerEnabled(this);
    }

    static bool IsControllerEnabled(ISwitchableController self)
    {
        return self.Enabled;
    }

    static void Destruct(ISwitchableController self)
    {
        if (IsControllerEnabled(self))
        {
            DisableController(self);
        }
    }

    void ControlObject(GameObject? @object)
    {
        ControlObject(this, @object);
    }

    static void ControlObject(ISwitchableController self, GameObject? @object)
    {
        if (!self.Enabled)
        {
            self.Enabled = true;
            PhysicsSystem.IController.Register(self, @object);
            self.Wakeup();
        }
    }

    void DisableController()
    {
        DisableController(this);
    }

    static void DisableController(ISwitchableController self)
    {
        if (self.Enabled)
        {
            self.Enabled = false;
            PhysicsSystem.IController.UnRegister(self);
        }
    }
}
