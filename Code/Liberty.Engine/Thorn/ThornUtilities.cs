using System;
using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Engine.Thorn;

internal static class ThornUtilities
{
    private static readonly float s_rangeMax = (float)Math.Sqrt(float.MaxValue);

    private static readonly Vector[] s_axes =
    [
        new(1, 0, 0),
        new(0, 1, 0),
        new(0, 0, 1),
        new(-1, 0, 0),
        new(0, -1, 0),
        new(0, 0, -1),
    ];

    public static void ComputeOrientation(ref Matrix3 orientation, in Vector direction, Axis frontAxis, Axis upAxis, ThornScene? scene)
    {
        uint frontIndex = (uint)Axis.Z;
        uint upIndex = (uint)Axis.Y;

        if (scene != null && (uint)scene.UpAxis < (uint)Axis.Undefined)
        {
            upIndex = (uint)scene.UpAxis;
            if ((uint)scene.FrontAxis < (uint)Axis.Undefined)
            {
                frontIndex = (uint)scene.FrontAxis;
            }
        }

        Vector sceneSide = Vector.Cross(s_axes[upIndex], s_axes[frontIndex]);

        Vector frontDirection = direction;
        frontDirection.Normalize();

        Vector upDirection = s_axes[upIndex];
        Vector sideDirection;

        if ((uint)frontAxis > (uint)Axis.Z)
        {
            frontDirection = -frontDirection;
        }
        if ((uint)upAxis > (uint)Axis.Z)
        {
            upDirection = -upDirection;
        }

        bool directionIsNearlyUp = Math.Abs((double)Vector.Dot(frontDirection, upDirection)) > 0.99;
        if (directionIsNearlyUp)
        {
            sideDirection = sceneSide;
            upDirection = Vector.Cross(frontDirection, sideDirection);
            upDirection.Normalize();
            sideDirection = Vector.Cross(upDirection, frontDirection);
            sideDirection.Normalize();
        }
        else
        {
            sideDirection = Vector.Cross(upDirection, frontDirection);
            sideDirection.Normalize();
            upDirection = Vector.Cross(frontDirection, sideDirection);
            upDirection.Normalize();
        }

        bool haveI = false;
        bool haveJ = false;
        bool haveK = false;

        switch (frontAxis)
        {
            case Axis.X:
            case Axis.NegativeX:
                orientation.SetI(frontDirection);
                haveI = true;
                break;
            case Axis.Y:
            case Axis.NegativeY:
                orientation.SetJ(frontDirection);
                haveJ = true;
                break;
            case Axis.Z:
            case Axis.NegativeZ:
                orientation.SetK(frontDirection);
                haveK = true;
                break;
        }

        switch (upAxis)
        {
            case Axis.X:
            case Axis.NegativeX:
                orientation.SetI(upDirection);
                haveI = true;
                break;
            case Axis.Y:
            case Axis.NegativeY:
                orientation.SetJ(upDirection);
                haveJ = true;
                break;
            case Axis.Z:
            case Axis.NegativeZ:
                orientation.SetK(upDirection);
                haveK = true;
                break;
        }

        if (!haveI)
        {
            sideDirection = Vector.Cross(orientation.GetJ(), orientation.GetK());
            sideDirection.Normalize();
            orientation.SetI(sideDirection);
        }
        else if (!haveJ)
        {
            sideDirection = Vector.Cross(orientation.GetK(), orientation.GetI());
            sideDirection.Normalize();
            orientation.SetJ(sideDirection);
        }
        else if (!haveK)
        {
            sideDirection = Vector.Cross(orientation.GetI(), orientation.GetJ());
            sideDirection.Normalize();
            orientation.SetK(sideDirection);
        }
    }

    public static void ComputeD3DLight(in ThornLightProperties properties, ref D3DLight light)
    {
        if (properties.Infinite)
        {
            light.Type = LightType.Directional;
        }
        else if (properties.Cutoff < 0.0f)
        {
            light.Type = LightType.Point;
            light.Theta = MathConstants.Pi;
            light.Phi = MathConstants.Pi;
        }
        else
        {
            light.Type = LightType.Spot;
            light.Theta = MinPi(properties.Cutoff * MathConstants.DegreesToRadians);
            light.Phi = MinPi(light.Theta * 1.1f);
        }

        light.Diffuse.R = properties.Color.R * (1.0f / 255);
        light.Diffuse.G = properties.Color.G * (1.0f / 255);
        light.Diffuse.B = properties.Color.B * (1.0f / 255);
        light.Diffuse.A = 1.0f;

        light.Specular = default;
        light.Ambient = default;

        light.Falloff = 1.0f;

        if (properties.Range < 0.0001)
        {
            light.LinearAttenuation = 0.0001f;
            light.ConstantAttenuation = 0;
            light.QuadraticAttenuation = 0;
            light.Range = s_rangeMax;
        }
        else
        {
            light.ConstantAttenuation = 1.0f;
            light.LinearAttenuation = 0;
            light.QuadraticAttenuation = 1.0f / (properties.Range * properties.Range * 0.25f);
            light.Range = properties.Range * 2;
        }
    }

    public static void InitializeLight(ref ThornLightProperties properties)
    {
        properties.Cutoff = 180.0f;
        properties.IsOn = true;
        properties.Infinite = false;
        properties.Range = 1000.0f;
        properties.Direction = new Vector(0.0f, 0.0f, 1.0f);
        properties.Color = new LightRgb { R = 255, G = 255, B = 255 };

        properties.D3DLight = default;
        ref D3DLight light = ref properties.D3DLight;
        light.Type = LightType.Spot;
        light.Diffuse = new D3DColorValue { R = 1.0f, G = 1.0f, B = 1.0f, A = 1.0f };
        light.Range = properties.Range;
        light.Falloff = 1.0f;
        light.Phi = MathConstants.Pi;
        light.Theta = MathConstants.Pi * 0.8f;
        light.ConstantAttenuation = 0.0f;
        light.LinearAttenuation = 0.0f;
        light.QuadraticAttenuation = (float)(100.0 / (properties.Range * properties.Range));
    }

    private static float MinPi(float angle) => MathConstants.Pi < angle ? MathConstants.Pi : angle;
}
