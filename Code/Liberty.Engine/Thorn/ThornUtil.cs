using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal static class ThornUtil
{
    private static readonly float RangeMax = (float)Math.Sqrt(float.MaxValue);

    private static readonly Vector[] Axes =
    [
        new(1, 0, 0),
        new(0, 1, 0),
        new(0, 0, 1),
        new(-1, 0, 0),
        new(0, -1, 0),
        new(0, 0, -1),
    ];

    public static void ComputeOrientation(ref Matrix3 orientation, in Vector direction, uint front, uint up, ThornScene? scene)
    {
        uint frontIndex = (uint)Axis.Z;
        uint upIndex = (uint)Axis.Y;

        if (scene != null && (uint)scene.Up < (uint)Axis.Undefined)
        {
            upIndex = (uint)scene.Up;
            if ((uint)scene.Front < (uint)Axis.Undefined)
            {
                frontIndex = (uint)scene.Front;
            }
        }

        Vector sceneSide = Vector.Cross(Axes[upIndex], Axes[frontIndex]);

        Vector frontDirection = direction;
        frontDirection.Normalize();

        Vector upDirection = Axes[upIndex];
        Vector sideDirection;

        if (front > (uint)Axis.Z)
        {
            frontDirection = -frontDirection;
        }
        if (up > (uint)Axis.Z)
        {
            upDirection = -upDirection;
        }

        if (Math.Abs((double)Vector.Dot(frontDirection, upDirection)) > 0.99)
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

        switch ((Axis)front)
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

        switch ((Axis)up)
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

    public static void ComputeD3DLight(in ThornLightProperties props, ref D3DLight light)
    {
        if (props.Infinite)
        {
            light.Type = D3DLightType.Directional;
        }
        else if (props.Cutoff < 0.0f)
        {
            light.Type = D3DLightType.Point;
            light.Theta = MathConstants.Pi;
            light.Phi = MathConstants.Pi;
        }
        else
        {
            light.Type = D3DLightType.Spot;
            light.Theta = MinPi(props.Cutoff * MathConstants.DegreesToRadians);
            light.Phi = MinPi(light.Theta * 1.1f);
        }

        light.Diffuse.R = props.Color.R * (1.0f / 255);
        light.Diffuse.G = props.Color.G * (1.0f / 255);
        light.Diffuse.B = props.Color.B * (1.0f / 255);
        light.Diffuse.A = 1.0f;

        light.Specular = default;
        light.Ambient = default;

        light.Falloff = 1.0f;

        if (props.Range < 0.0001)
        {
            light.Attenuation1 = 0.0001f;
            light.Attenuation0 = 0;
            light.Attenuation2 = 0;
            light.Range = RangeMax;
        }
        else
        {
            light.Attenuation0 = 1.0f;
            light.Attenuation1 = 0;
            light.Attenuation2 = 1.0f / (props.Range * props.Range * 0.25f);
            light.Range = props.Range * 2;
        }
    }

    public static void InitLight(ref ThornLightProperties props)
    {
        props.Cutoff = 180.0f;
        props.On = true;
        props.Infinite = false;
        props.Range = 1000.0f;
        props.Direction = new Vector(0.0f, 0.0f, 1.0f);
        props.Color = new LightRgb { R = 255, G = 255, B = 255 };

        props.D3DLight = default;
        ref D3DLight light = ref props.D3DLight;
        light.Type = D3DLightType.Spot;
        light.Diffuse = new D3DColorValue { R = 1.0f, G = 1.0f, B = 1.0f, A = 1.0f };
        light.Range = props.Range;
        light.Falloff = 1.0f;
        light.Phi = MathConstants.Pi;
        light.Theta = MathConstants.Pi * 0.8f;
        light.Attenuation0 = 0.0f;
        light.Attenuation1 = 0.0f;
        light.Attenuation2 = (float)(100.0 / (props.Range * props.Range));
    }

    private static float MinPi(float angle) => MathConstants.Pi < angle ? MathConstants.Pi : angle;
}
