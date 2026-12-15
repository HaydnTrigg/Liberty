using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class LightPropertyAnimationEvent() : TypedEvent<ThornLightPropertyAnimationEvent>(ThornEventType.StartLightPropertyAnimation)
{
    private ThornLightProperties _startProperties;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<LightEntity>(entities, EntityIndex, ThornEntityType.Light) is LightEntity light)
        {
            _startProperties = light.GetProperties();
        }
        else if (Find<SceneEntity>(entities, EntityIndex, ThornEntityType.Scene) is SceneEntity scene)
        {
            _startProperties = default;
            _startProperties.Color = scene.Properties.Ambient;
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (!EventData.AnimatedProperties.IsEmpty)
        {
            ThornLightProperties target = EventData.TargetProperties;
            if (TargetEntityIndex != ThornEntity.InvalidIndex)
            {
                if (Find<LightEntity>(entities, TargetEntityIndex, ThornEntityType.Light) is LightEntity targetLight)
                {
                    target = targetLight.GetProperties();
                }
                else if (Find<SceneEntity>(entities, TargetEntityIndex, ThornEntityType.Scene) is SceneEntity targetScene)
                {
                    target.Color = targetScene.Properties.Ambient;
                }
            }

            if (Find<ScriptEntity>(entities, EntityIndex) != null)
            {
                float percent = GetPercent(now);

                LightEntity? light = Find<LightEntity>(entities, EntityIndex, ThornEntityType.Light);
                SceneEntity? scene = Find<SceneEntity>(entities, EntityIndex, ThornEntityType.Scene);

                ThornLightProperties properties = default;
                if (light != null)
                {
                    properties = light.Properties;
                }
                else if (scene != null)
                {
                    properties.Color = scene.Properties.Ambient;
                }

                Animate(ref properties, target, percent);

                if (light != null)
                {
                    light.SetProperties(properties);
                }
                else if (scene != null)
                {
                    SceneEntityProperties sceneProperties = scene.Properties;
                    sceneProperties.Ambient = properties.Color;
                    scene.SetProperties(sceneProperties);
                }
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornLightPropertyAnimationEvent light)
    {
        EventData.AnimatedProperties = light.AnimatedProperties;
        EventData.TargetProperties = light.TargetProperties;
    }

    protected override void ClearProperties() => EventData.AnimatedProperties = default;

    private void Animate(ref ThornLightProperties properties, in ThornLightProperties target, float percent)
    {
        PropertySet<LightPropertyIndex> mask = EventData.AnimatedProperties;
        ref readonly D3DLight startLight = ref _startProperties.D3DLight;
        ref readonly D3DLight targetLight = ref target.D3DLight;
        ref D3DLight light = ref properties.D3DLight;

        if (mask.Contains(LightPropertyIndex.Range))
        {
            light.Range = Interpolate(startLight.Range, targetLight.Range, percent);
        }
        if (mask.Contains(LightPropertyIndex.Cutoff))
        {
            light.Phi = Interpolate(startLight.Phi, targetLight.Phi, percent);
        }
        if (mask.Contains(LightPropertyIndex.Type) && percent >= 1.0f)
        {
            light.Type = targetLight.Type;
        }
        if (mask.Contains(LightPropertyIndex.Theta))
        {
            light.Theta = Interpolate(startLight.Theta, targetLight.Theta, percent);
        }
        if (mask.Contains(LightPropertyIndex.Specular))
        {
            light.Specular.R = Interpolate(startLight.Specular.R, targetLight.Specular.R, percent);
            light.Specular.G = Interpolate(startLight.Specular.G, targetLight.Specular.G, percent);
            light.Specular.B = Interpolate(startLight.Specular.B, targetLight.Specular.B, percent);
        }
        if (mask.Contains(LightPropertyIndex.Ambient))
        {
            light.Ambient.R = Interpolate(startLight.Ambient.R, targetLight.Ambient.R, percent);
            light.Ambient.G = Interpolate(startLight.Ambient.G, targetLight.Ambient.G, percent);
            light.Ambient.B = Interpolate(startLight.Ambient.B, targetLight.Ambient.B, percent);
        }
        if (mask.Contains(LightPropertyIndex.Diffuse))
        {
            light.Diffuse.R = Interpolate(startLight.Diffuse.R, targetLight.Diffuse.R, percent);
            light.Diffuse.G = Interpolate(startLight.Diffuse.G, targetLight.Diffuse.G, percent);
            light.Diffuse.B = Interpolate(startLight.Diffuse.B, targetLight.Diffuse.B, percent);
        }
        if (mask.Contains(LightPropertyIndex.Attenuation))
        {
            light.ConstantAttenuation = Interpolate(startLight.ConstantAttenuation, targetLight.ConstantAttenuation, percent);
            light.LinearAttenuation = Interpolate(startLight.LinearAttenuation, targetLight.LinearAttenuation, percent);
            light.QuadraticAttenuation = Interpolate(startLight.QuadraticAttenuation, targetLight.QuadraticAttenuation, percent);
        }
        if (mask.Contains(LightPropertyIndex.Color))
        {
            properties.Color.R = Interpolate(_startProperties.Color.R, target.Color.R, percent);
            properties.Color.G = Interpolate(_startProperties.Color.G, target.Color.G, percent);
            properties.Color.B = Interpolate(_startProperties.Color.B, target.Color.B, percent);
        }
        if (mask.Contains(LightPropertyIndex.Infinite) && percent >= 1.0f)
        {
            properties.Infinite = target.Infinite;
        }
        if (mask.Contains(LightPropertyIndex.Direction))
        {
            properties.Direction = Interpolate(_startProperties.Direction, target.Direction, percent);
        }
        if (mask.Contains(LightPropertyIndex.IsOn) && percent >= 1.0f)
        {
            properties.IsOn = target.IsOn;
        }
    }
}
