using System;

namespace Liberty.Game.Content;

public abstract class BehaviorTask
{
    public BehaviorTask(NpcShip? owner)
    {
        this.Owner = owner;
    }

    protected BehaviorTask(BehaviorTask other)
    {
        Owner = other.Owner;
    }

    public abstract BehaviorTask CloneTask();

    public abstract BehaviorTaskStatus Update(DirectiveList directives);

    public virtual void SetOwner(NpcShip? owner)
    {
        this.Owner = owner;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public NpcShip? Owner;

    public NpcShip RequiredOwner => Owner ?? throw new InvalidOperationException("The task has no ship.");
}
