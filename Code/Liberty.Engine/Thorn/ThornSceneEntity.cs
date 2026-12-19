namespace Liberty.Engine.Thorn;

public sealed class ThornSceneEntity : ThornEntity
{
    public SceneEntityProperties Properties = new() { UpAxis = Axis.Undefined, FrontAxis = Axis.Undefined };

    internal SceneEntityProperties Current;

    internal ThornControl? ReverbControl { get; private set; }

    internal override void Initialize() => Current = Properties;

    internal void SetFog(PropertySet<FogPropertyIndex> fogMask)
    {
        if (Control == null)
        {
            return;
        }
        if (fogMask.Contains(FogPropertyIndex.IsOn))
        {
            Control.SetFogOn(Current.Fog.FogOn);
        }
        if (fogMask.Contains(FogPropertyIndex.Table) || fogMask.Contains(FogPropertyIndex.Mode))
        {
            Control.SetFogMode(Current.Fog.FogTable, Current.Fog.FogMode);
        }
        if (fogMask.Contains(FogPropertyIndex.Start) || fogMask.Contains(FogPropertyIndex.End) || fogMask.Contains(FogPropertyIndex.Density))
        {
            Control.SetFogRange(Current.Fog.FogStart, Current.Fog.FogEnd, Current.Fog.FogDensity);
        }
        if (fogMask.Contains(FogPropertyIndex.Color))
        {
            Control.SetFogColor(Current.Fog.FogColor);
        }
    }

    internal void SetProperties(in SceneEntityProperties properties)
    {
        Current = properties;
        if (Scene != null)
        {
            Scene.UpAxis = Current.UpAxis;
            Scene.FrontAxis = Current.FrontAxis;
        }
    }

    public override void Bind(ThornControl control)
    {
        base.Bind(control);
        ReverbControl = control;

        if (Properties.FrontAxis == Axis.Undefined)
        {
            Properties.FrontAxis = Axis.NegativeZ;
            Current.FrontAxis = Axis.NegativeZ;
        }
        if (Properties.UpAxis == Axis.Undefined)
        {
            Properties.UpAxis = Axis.Y;
            Current.UpAxis = Axis.Y;
        }
    }
}
