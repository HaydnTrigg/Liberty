
namespace Liberty.Game.Common;

public partial class SMMChangeState : StateMachineMessage
{
    public int new_state;

    public new SMMChangeState Clone()
    {
        SMMChangeState copy = new SMMChangeState(0);
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(SMMChangeState other)
    {
        base.CopyFrom(other);
        new_state = other.new_state;
    }
}
