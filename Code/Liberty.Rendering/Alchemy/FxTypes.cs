using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

public enum FxPropertyType : ushort
{
    Bool = 0x001,

    Int = 0x002,

    Float = 0x003,

    RampSingle = 0x100,

    RampColor = 0x101,

    AnimatedSingle = 0x102,

    String = 0x103,

    Blend = 0x104,

    Transform = 0x105,

    RampSingleRamp = 0x200,

    RampColorRamp = 0x201,

    AnimatedSingleRamp = 0x202,
}

[Flags]
public enum FxNodeFlags : uint
{
    None = 0,

    Expired = 0x00000001,

    StaticTransform = 0x00000002,

    LocalSet = 0x00000004,

    WorldSet = 0x00000008,

    Detached = 0x80000000,
}

public enum FxTransformSelector
{
    World = 0,

    Local = 1,
}

[Flags]
public enum FxNodeKinds : uint
{
    Emitter = 1,

    Field = 2,

    Appearance = 4,

    All = 7,
}

public struct FxSphere
{
    public Vector Center;

    public float Radius;

    public FxSphere(in Vector center, float radius)
    {
        Center = center;
        Radius = radius;
    }
}

public struct FxParticleMotion
{
    public Vector Position;

    public Vector Velocity;
}

public struct FxNodeReference
{
    public uint DacomNode;

    public uint NameHash;

    public uint ParentId;

    public uint Id;
}

public struct FxAssociation
{
    public uint SourceId;

    public uint TargetId;
}

public struct FxAnimatedKey
{
    public float Value;

    public float SlopeIn;

    public float SlopeOut;
}

public struct FxBlendPair
{
    public uint Source;

    public uint Destination;

    public FxBlendPair(uint source, uint destination)
    {
        Source = source;
        Destination = destination;
    }
}

public struct FxDrawStatistics
{
    public uint Batches;

    public uint BasicFills;

    public uint RectFills;

    public uint PerpFills;

    public uint OrientedFills;

    public uint BeamFills;

    public uint DustFills;
}
