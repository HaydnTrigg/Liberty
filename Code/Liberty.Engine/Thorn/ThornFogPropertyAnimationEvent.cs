namespace Liberty.Engine.Thorn;

public sealed class ThornFogPropertyAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartFogPropertyAnimation, entity, target)
{
    public PropertySet<FogPropertyIndex> AnimatedProperties;

    public ThornFogProperties TargetProperties;

    private ThornFogProperties _startProperties;

    internal override bool Start(uint now)
    {
        if (Entity is ThornSceneEntity { EntityType: ThornEntityType.Scene } scene)
        {
            if (scene.Control != null)
            {
                scene.Current.Fog = scene.Control.GetFogProperties(scene.Current.Fog);
            }
            _startProperties = scene.Current.Fog;
        }
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now)
    {
        if (!AnimatedProperties.IsEmpty)
        {
            ref readonly ThornFogProperties target = ref TargetProperties;
            float percent = GetPercent(now);
            PropertySet<FogPropertyIndex> mask = AnimatedProperties;

            if (Entity is ThornSceneEntity { EntityType: ThornEntityType.Scene } scene)
            {
                SceneEntityProperties properties = scene.Current;

                if (percent >= 1.0f)
                {
                    if (mask.Contains(FogPropertyIndex.IsOn))
                    {
                        properties.Fog.FogOn = target.FogOn;
                    }
                    if (mask.Contains(FogPropertyIndex.Table))
                    {
                        properties.Fog.FogTable = target.FogTable;
                    }
                    if (mask.Contains(FogPropertyIndex.Mode))
                    {
                        properties.Fog.FogMode = target.FogMode;
                    }
                }

                if (mask.Contains(FogPropertyIndex.Start))
                {
                    properties.Fog.FogStart = Interpolate(_startProperties.FogStart, target.FogStart, percent);
                }
                if (mask.Contains(FogPropertyIndex.End))
                {
                    properties.Fog.FogEnd = Interpolate(_startProperties.FogEnd, target.FogEnd, percent);
                }
                if (mask.Contains(FogPropertyIndex.Density))
                {
                    properties.Fog.FogDensity = Interpolate(_startProperties.FogDensity, target.FogDensity, percent);
                }
                if (mask.Contains(FogPropertyIndex.Color))
                {
                    properties.Fog.FogColor.R = Interpolate(_startProperties.FogColor.R, target.FogColor.R, percent);
                    properties.Fog.FogColor.G = Interpolate(_startProperties.FogColor.G, target.FogColor.G, percent);
                    properties.Fog.FogColor.B = Interpolate(_startProperties.FogColor.B, target.FogColor.B, percent);
                }

                scene.SetProperties(properties);
                scene.SetFog(mask);
            }
        }
        return IsRunning(now);
    }
}
