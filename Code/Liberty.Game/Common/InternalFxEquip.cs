using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;

namespace Liberty.Game.Common;

public class InternalFxEquip : InternalEquip
{
    protected ContinualAnimHandle Effect = new();

    public InternalFxEquip(EquippedObject owner, ushort id, Archetype.InternalFxEquip archetype, bool temporary) : base(EquipType.InternalFx, owner, id, archetype, temporary)
    {
        string animation = archetype.UseAnimation.Value;
        if (animation.Length != 0)
        {
            Effect.Handle = owner.GetArchetype().GetScriptSet()?.CreateInstance(owner.Instance,
                animation);
            if (Effect.Handle != null)
            {
                Effect.Handle?.Start(new() { Loop = true },
                    AnimationTime.Current, 1.0f, 0.0f, 1.0f, 1.0f, null);
                AnimationDatabase.Add(Effect.Handle);
            }
        }
    }

    protected override void Destruct()
    {
        DestroyOwn();
        Effect.Destruct();
        base.Destruct();
    }

    public override void Destroy()
    {
        DestroyOwn();
    }

    private void DestroyOwn()
    {
        if (Effect.Handle != null)
        {
            AnimationDatabase.Remove(Effect.Handle);
            Effect.Handle?.Stop();
            Effect.Handle?.Dispose();
            Effect.Handle = null;
        }
        base.Destroy();
    }
}
