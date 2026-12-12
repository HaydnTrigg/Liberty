using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class CameraFlash : Effect
{
    public override bool IsActive()
    {
        return true;
    }

    public float TimeLeft;
    public bool CloseBy;
    public global::Liberty.Engine.Cameras.IRenderCamera? Camera;

    public CameraFlash() : base(EffectTypes.CodeProjectileEffect)
    {
        TimeLeft = FlashTime * 2.0f;
        CloseBy = true;
        Camera = null;
    }

    public override float GetSphere(ref Vector center)
    {
        center = new Vector(0.0f, 0.0f, 0.0f);
        return 100.0f;
    }

    public override bool StartEffect(EffectArchetype? archetype)
    {
        Transform world = Transform.Identity;
        GetWorldTransform(ref world);
        Camera = EngineCamera.GetCurrent();
        if (Camera != null)
        {
            float distance = (Camera.Position - world.Translation).Magnitude();
            float fraction = (distance - FlashNear) / (FlashFar - FlashNear);
            CloseBy = fraction <= 0.0f;
            if (!CloseBy)
            {
                if (fraction > 1.0f)
                {
                    return false;
                }
                TimeLeft *= fraction;
            }
        }
        AddToKindList();
        ScreenFade.FadeOutTo(new Vector(1.0f, 1.0f, 1.0f), FlashTime);
        return base.StartEffect(archetype);
    }

    public override bool UpdateVisibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        return true;
    }

    public override bool Update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (this.Camera != null && this.Camera != camera)
        {
            TimeLeft = FlashTime * 2.0f;
        }
        bool done = ScreenFade.IsCovered();
        if (!done && TimeLeft > 0.0f)
        {
            TimeLeft -= seconds;
            done = TimeLeft <= 0.0f;
        }
        if (done)
        {
            ScreenFade.FadeInFrom(new Vector(1.0f, 1.0f, 1.0f), FlashTime, CloseBy);
            base.Stop();
        }
        return !done;
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
    }

    internal const float FlashTime = 0.4f;
    internal const float FlashFar = 3000.0f;
    internal const float FlashNear = 2000.0f;
}
