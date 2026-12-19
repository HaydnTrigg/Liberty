namespace Liberty.Engine.Thorn;

public sealed class ThornLightEntity : ThornEntity
{
    public ThornLightProperties Properties = ThornUtilities.InitialLight();

    internal ThornLightProperties Current;

    internal override void Initialize() => Current = Properties;

    internal ThornLightProperties GetProperties()
    {
        if (Control != null)
        {
            Current.D3DLight = Control.GetLight(Current.D3DLight);
            Current.IsOn = Control.GetOn(Current.IsOn);
            Current.Direction = Control.GetDirection(Current.Direction);
        }
        return Current;
    }

    internal void SetProperties(in ThornLightProperties properties)
    {
        Current = properties;
        if (Control != null)
        {
            Control.SetOn(Current.IsOn);
            Control.SetDirection(Current.Direction);
            Control.SetLight(Current.D3DLight);
        }
    }
}
