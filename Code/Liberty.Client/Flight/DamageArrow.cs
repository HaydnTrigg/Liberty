using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class DamageArrow
{
    public Object3D Model = new();
    public float LightLeft;

    public DamageArrow(string? file, float angle)
    {
        LightLeft = 0.0f;
        Model.Load(file, null, true);
        if (Model.Instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            GameLog.Error($"HUD_DamageIndicator is missing: {file}.");
            return;
        }
        Transform transform = Transform.Identity;
        transform.Translation = new Vector(0.0f, 0.0f, -1.0f);
        transform.Orientation.SetZRotation(angle * MathConstants.DegreesToRadians);
        Model.SetTransform(transform);
        Model.UpdateInstance();
    }

    protected virtual void Destruct()
    {
        if (Model.Instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            Model.Release();
        }
        Model.Delete();
    }

    public void Delete() => Destruct();

    public void Draw(in Rgba baseColor)
    {
        float alpha = LightLeft / HitLight;
        if (alpha > 0.0f)
        {
            Rgba color = new Rgba();
            color.Set(baseColor.R / 255.0f, baseColor.G / 255.0f, baseColor.B / 255.0f, MaxAlpha < alpha ? MaxAlpha : alpha);
            Model.SetColor(color);
            ((ObjectHandle)Model).DrawInstance(WindowManager.Camera, 0);
        }
    }

    internal const float MaxLight = 1.0f;

    internal const float HitLight = 0.7f;
    internal const float MaxAlpha = 0.8f;

    internal static void AddLight(DamageArrow arrow, float amount)
    {
        float lit = arrow.LightLeft + amount;
        arrow.LightLeft = MaxLight < lit ? MaxLight : lit;
    }

    internal static void Fade(DamageArrow arrow, double delta)
    {
        if (arrow.LightLeft > 0.0f)
        {
            arrow.LightLeft = (float)(arrow.LightLeft - delta);
        }
        else
        {
            arrow.LightLeft = 0.0f;
        }
    }
}
