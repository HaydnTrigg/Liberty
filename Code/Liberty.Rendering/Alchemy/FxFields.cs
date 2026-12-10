using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

internal abstract class FxField : FxNode
{
    public override int ClassId => 200;

    public abstract void Prepare(FxAppearance appearance);

    public abstract void Affect(ref FxParticleMotion particle, ref float particleAge);

    public virtual void EndPass()
    {
    }
}

internal sealed class FxAirFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Approach = FxAnimatedSingleRamp.Constant(1.0f);

    public readonly FxAnimatedSingleRamp Magnitude = FxAnimatedSingleRamp.Constant(1.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.AirFieldApproach => Approach,
        FxPropertyKeys.AirFieldMagnitude => Magnitude,
        _ => null,
    };
}

internal sealed class FxAirField : FxField
{
    private float magnitude;
    private float share;
    private Vector target;

    private FxAirFieldProperties AirProperties => (FxAirFieldProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxAirFieldProperties();

    internal override FxNode Clone()
    {
        FxAirField node = CloneInto(new FxAirField());
        node.target = target;
        return node;
    }

    public override void Update(float seconds)
    {
        Advance(seconds);
        float approach = AirProperties.Approach.Sample(parameter, age);
        magnitude = AirProperties.Magnitude.Sample(parameter, age);
        share = seconds * approach * 4.0f;
        if (share > 1.0f)
        {
            share = 1.0f;
        }
    }

    public override void Prepare(FxAppearance appearance) => target = GetRelativeTransform(appearance).Rotate(new Vector(0.0f, magnitude, 0.0f));

    public override void Affect(ref FxParticleMotion particle, ref float particleAge) =>
        particle.Velocity = Vector.Lerp(particle.Velocity, target, share);
}

internal sealed class FxGravityFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Gravity = FxAnimatedSingleRamp.Constant(9.8f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key == FxPropertyKeys.GravityFieldGravity ? Gravity : null;
}

internal sealed class FxGravityField : FxField
{
    private float impulse;
    private Vector localGravity;

    internal override FxNodeProperties CreateProperties() => new FxGravityFieldProperties();

    internal override FxNode Clone() => CloneInto(new FxGravityField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        impulse = ((FxGravityFieldProperties)Properties).Gravity.Sample(parameter, age) * seconds;
    }

    public override void Prepare(FxAppearance appearance) => localGravity = GetRelativeTransform(appearance).Rotate(new Vector(0.0f, -impulse, 0.0f));

    public override void Affect(ref FxParticleMotion particle, ref float particleAge) =>
        particle.Velocity = particle.Velocity + localGravity;
}

internal sealed class FxCollideFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Reflectivity = FxAnimatedSingleRamp.Constant(0.7f);

    public readonly FxAnimatedSingleRamp Width = FxAnimatedSingleRamp.Constant(10.0f);

    public readonly FxAnimatedSingleRamp Height = FxAnimatedSingleRamp.Constant(10.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.CollideFieldReflectivity or FxPropertyKeys.CollideFieldReflectivityAlias => Reflectivity,
        FxPropertyKeys.CollideFieldWidth or FxPropertyKeys.CollideFieldWidthAlias => Width,
        FxPropertyKeys.CollideFieldHeight or FxPropertyKeys.CollideFieldHeightAlias => Height,
        _ => null,
    };
}

internal sealed class FxCollideField : FxField
{
    private float reflectivity;
    private float lastSeconds;
    private Vector normal;
    private Vector point;
    private Vector offset;

    internal override FxNodeProperties CreateProperties() => new FxCollideFieldProperties();

    internal override FxNode Clone() => CloneInto(new FxCollideField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        reflectivity = ((FxCollideFieldProperties)Properties).Reflectivity.Sample(parameter, age);
        lastSeconds = seconds;
    }

    public override void Prepare(FxAppearance appearance)
    {
        Transform toAppearance = GetRelativeTransform(appearance);
        normal = toAppearance.Rotate(new Vector(0.0f, 1.0f, 0.0f));
        normal.Normalize();
        point = toAppearance.RotateTranslate(new Vector(1.0f, 0.0f, 1.0f));
        offset = normal * 5.0f;
    }

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
        Vector raised = particle.Position + offset;
        float before = Vector.Dot(raised - point, normal);
        if (before < 0.0f)
        {
            return;
        }
        Vector step = particle.Velocity * lastSeconds;
        if (Vector.Dot(step, normal) > 0.0f)
        {
            return;
        }
        Vector lowered = step - offset;
        float after = Vector.Dot(raised + lowered - point, normal);
        if (after > 0.0f)
        {
            return;
        }
        float crossing = before / (before - after);
        particle.Position = lowered * crossing + raised;
        float speed = particle.Velocity.Magnitude();
        if (speed > 0.001)
        {
            particle.Velocity = Vector.Reflection(normal, particle.Velocity / speed);
            particle.Velocity = particle.Velocity * -(speed * reflectivity);
            particle.Position = particle.Position - particle.Velocity * ((1.0f - crossing) * lastSeconds);
        }
    }
}

internal sealed class FxRadialFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Magnitude = FxAnimatedSingleRamp.Constant(10.0f);

    public readonly FxAnimatedSingleRamp Approach = FxAnimatedSingleRamp.Constant(0.3f);

    public readonly FxAnimatedSingleRamp Radius = FxAnimatedSingleRamp.Constant(50.0f);

    public readonly FxRampSingleRamp Attenuation = FxRampSingleRamp.Constant(1.0f);

    public FxRadialFieldProperties()
    {
        FxRampSingle curve = Attenuation.GetKeyCurve(0);
        curve.AddKey(1.0f, 0.001f);
        curve.Easing = FxEasing.Out;
    }

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key == FxPropertyKeys.RadialFieldAttenuation ? Attenuation : null;

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.RadialFieldRadius => Radius,
        FxPropertyKeys.RadialFieldMagnitude => Magnitude,
        FxPropertyKeys.RadialFieldApproach => Approach,
        _ => null,
    };
}

internal sealed class FxRadialField : FxField
{
    private float negativeMagnitude;
    private float blend;
    private float inverseRadius;
    private Vector center;

    private FxRadialFieldProperties RadialProperties => (FxRadialFieldProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxRadialFieldProperties();

    internal override FxNode Clone() => CloneInto(new FxRadialField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        float radius = RadialProperties.Radius.Sample(parameter, age);
        if (radius < 0.001)
        {
            radius = 0.001f;
        }
        inverseRadius = 1.0f / radius;
        float approach = RadialProperties.Approach.Sample(parameter, age);
        negativeMagnitude = -RadialProperties.Magnitude.Sample(parameter, age);
        blend = seconds * approach * 4.0f;
        if (blend > 1.0f)
        {
            blend = 1.0f;
        }
    }

    public override void Prepare(FxAppearance appearance) => center = GetRelativeTransform(appearance).Translation;

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
        Vector offset = center - particle.Position;
        float distance = MathF.Sqrt(Vector.Dot(offset, offset)) * inverseRadius;
        if (distance > 1.0f)
        {
            distance = 1.0f;
        }
        offset = offset * (RadialProperties.Attenuation.Sample(parameter, distance) * negativeMagnitude);
        particle.Velocity = Vector.Lerp(particle.Velocity, offset, blend);
    }
}

internal sealed class FxTurbulenceFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Approach = FxAnimatedSingleRamp.Constant(1.0f);

    public readonly FxAnimatedSingleRamp Magnitude = FxAnimatedSingleRamp.Constant(10.0f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.TurbulenceFieldApproach => Approach,
        FxPropertyKeys.TurbulenceFieldMagnitude => Magnitude,
        _ => null,
    };
}

internal sealed class FxTurbulenceField : FxField
{
    private float share;
    private float magnitude;

    private FxTurbulenceFieldProperties TurbulenceProperties => (FxTurbulenceFieldProperties)Properties;

    internal override FxNodeProperties CreateProperties() => new FxTurbulenceFieldProperties();

    internal override FxNode Clone() => CloneInto(new FxTurbulenceField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        float approach = TurbulenceProperties.Approach.Sample(parameter, age);
        magnitude = TurbulenceProperties.Magnitude.Sample(parameter, age);
        share = seconds * approach * 4.0f;
        if (share > 1.0f)
        {
            share = 1.0f;
        }
    }

    public override void Prepare(FxAppearance appearance)
    {
    }

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
        float y = (FxRandom.Next() - 0.5f) * 2.0f;
        float x = (FxRandom.Next() - 0.5f) * 2.0f;
        float z = (FxRandom.Next() - 0.5f) * 2.0f;
        Vector direction = new Vector(x, y, z) * FastMath.InverseSquareRoot(y * y + (x * x + z * z));
        direction = direction * (FxRandom.Next() * magnitude);
        particle.Velocity = Vector.Lerp(particle.Velocity, direction, share);
    }
}

internal sealed class FLDustFieldProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Radius = FxAnimatedSingleRamp.Constant(60.1f);

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key == FxPropertyKeys.SphereEmitterMaxRadius ? Radius : null;
}

internal sealed class FLDustField : FxField
{
    private float radius;
    private float radiusSquared;

    internal override FxNodeProperties CreateProperties() => new FLDustFieldProperties();

    internal override FxNode Clone() => CloneInto(new FLDustField());

    public override void Update(float seconds)
    {
        Advance(seconds);
        radius = ((FLDustFieldProperties)Properties).Radius.Sample(parameter, age);
        radiusSquared = radius * radius;
    }

    public override void Prepare(FxAppearance appearance)
    {
    }

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
        Vector local = world.InverseRotateTranslate(particle.Position);
        float distanceSquared = local.Z * local.Z + local.X * local.X + local.Y * local.Y;
        if (distanceSquared > radiusSquared)
        {
            particleAge = float.MaxValue;
            return;
        }
        float front = (float)(1.0 - (radius - local.Z) / (radius + radius));
        float edge = 1.0f;
        if (local.Z < 0.0f)
        {
            float inner = radiusSquared * 0.8f;
            if (distanceSquared > inner)
            {
                edge = 1.0f - (distanceSquared - inner) / (radiusSquared - inner);
            }
        }
        particleAge = front * edge * 10.0f;
    }
}

internal sealed class FLBeamField : FxField
{
    internal override FxNode Clone() => CloneInto(new FLBeamField());

    public override void Prepare(FxAppearance appearance)
    {
    }

    public override void Affect(ref FxParticleMotion particle, ref float particleAge)
    {
    }
}
