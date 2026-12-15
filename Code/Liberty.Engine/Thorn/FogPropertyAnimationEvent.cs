using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class FogPropertyAnimationEvent() : TypedEvent<ThornFogPropertyAnimationEvent>(ThornEventType.StartFogPropertyAnimation)
{
    private ThornFogProperties _startProperties;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<SceneEntity>(entities, EntityIndex, ThornEntityType.Scene) is SceneEntity scene)
        {
            scene.FogControl?.GetFogProperties(ref scene.Properties.Fog);
            _startProperties = scene.Properties.Fog;
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (!EventData.AnimatedProperties.IsEmpty && Find<ScriptEntity>(entities, EntityIndex) != null)
        {
            ref readonly ThornFogProperties target = ref EventData.TargetProperties;
            float percent = GetPercent(now);
            PropertySet<FogPropertyIndex> mask = EventData.AnimatedProperties;

            if (Find<SceneEntity>(entities, EntityIndex, ThornEntityType.Scene) is SceneEntity scene)
            {
                SceneEntityProperties properties = scene.Properties;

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

    protected override void SetProperties(ThornFogPropertyAnimationEvent fog)
    {
        EventData.AnimatedProperties = fog.AnimatedProperties;
        EventData.TargetProperties = fog.TargetProperties;
    }

    protected override void ClearProperties() => EventData.AnimatedProperties = default;
}
