namespace Liberty.Game.Common;

public class InternalFxEquip : InternalEquip
{
    protected ContinualAnimHandle Effect = new();

    public InternalFxEquip(EquippedObject? owner, ushort id, Archetype.InternalFxEquip? archetype, bool temporary) : base(EquipType.InternalFx, owner, id, archetype, temporary)
    {
        string animation = archetype!.UseAnimation.Value;
        if (animation.Length != 0)
        {
            Effect.Handle = EngineHost.Animation.CreateScriptInstance(owner!.GetArchetype()!.GetScriptSet(), owner.GetIndex(),
                animation);
            if (Effect.Handle != -1)
            {
                EngineHost.Animation.ScriptStart(Effect.Handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Loop,
                    global::Liberty.Engine.Scene.Animation.AnimationTime.Current, 1.0f, 0.0f, 1.0f, 1.0f, null);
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
        if (Effect.Handle != -1)
        {
            AnimationDatabase.Remove(Effect.Handle);
            EngineHost.Animation.ScriptStop(Effect.Handle);
            EngineHost.Animation.ReleaseScriptInstance(Effect.Handle);
            Effect.Handle = -1;
        }
        base.Destroy();
    }
}
