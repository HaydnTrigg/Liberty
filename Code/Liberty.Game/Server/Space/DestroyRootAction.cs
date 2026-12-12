namespace Liberty.Game.Server.Space;

public class DestroyRootAction : ServerFuseAction
{
    public override FuseAction? Clone()
    {
        DestroyRootAction action = new DestroyRootAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            ReadFuseActionValue(ini);
        }
        return true;
    }

    public override void Trigger(uint @object, ushort subObject)
    {
        if (!IsTriggered())
        {
            Owner.ObjectDestroyed(DestroyType.Fuse, @object);
        }
        base.Trigger(@object, subObject);
    }
}
