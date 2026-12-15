namespace Liberty.Client.Flight;

public class EngineTrailEffect : ParticleEffect
{
    public EngineTrailEffect() : base(EffectType.None)
    {
        Strength = 1.0f;
    }

    public float Strength;

    public override float GetSphere(ref Vector center)
    {
        float radius = Strength * Radius;
        if (radius < 10.0f)
        {
            radius = 10.0f;
        }
        Transform world = GetWorldTransform();
        center = world.Translation;
        return radius;
    }

    public override bool UpdateVisibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        float fade = Lod;
        Shown = base.UpdateVisibility(seconds, camera);
        if (!Shown && fade > 0.0f)
        {
            float level = fade - seconds * 0.5f;
            if (level < 0.0f)
            {
                level = 0.0f;
            }
            Lod = level;
            Shown = true;
        }
        return Shown;
    }

    public override void SetStrength(float strength)
    {
        Strength = strength;
        base.SetStrength(strength);
    }
}
