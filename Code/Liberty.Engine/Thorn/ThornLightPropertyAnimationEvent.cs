namespace Liberty.Engine.Thorn;

public sealed class ThornLightPropertyAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartLightPropertyAnimation, entity, target)
{
    public PropertySet<LightPropertyIndex> AnimatedProperties;

    public ThornLightProperties TargetProperties;

    private ThornLightProperties _startProperties;

    internal override bool Start(uint now)
    {
        if (Entity is ThornLightEntity light)
        {
            _startProperties = light.GetProperties();
        }
        else if (Entity is ThornSceneEntity { EntityType: ThornEntityType.Scene } scene)
        {
            _startProperties = default;
            _startProperties.Color = scene.Current.Ambient;
        }
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now)
    {
        if (!AnimatedProperties.IsEmpty)
        {
            ThornLightProperties target = TargetProperties;
            if (Target is ThornLightEntity targetLight)
            {
                target = targetLight.GetProperties();
            }
            else if (Target is ThornSceneEntity { EntityType: ThornEntityType.Scene } targetScene)
            {
                target.Color = targetScene.Current.Ambient;
            }

            float percent = GetPercent(now);
            ThornLightEntity? light = Entity as ThornLightEntity;
            ThornSceneEntity? scene = Entity.EntityType == ThornEntityType.Scene ? Entity as ThornSceneEntity : null;

            ThornLightProperties properties = default;
            if (light != null)
            {
                properties = light.Current;
            }
            else if (scene != null)
            {
                properties.Color = scene.Current.Ambient;
            }

            Animate(ref properties, target, percent);

            if (light != null)
            {
                light.SetProperties(properties);
            }
            else if (scene != null)
            {
                SceneEntityProperties sceneProperties = scene.Current;
                sceneProperties.Ambient = properties.Color;
                scene.SetProperties(sceneProperties);
            }
        }
        return IsRunning(now);
    }

    private void Animate(ref ThornLightProperties properties, in ThornLightProperties target, float percent)
    {
        PropertySet<LightPropertyIndex> mask = AnimatedProperties;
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
