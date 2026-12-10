using Liberty.Engine.Components;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal static class FxPropertyKeys
{
    public const uint NodeClassName = 0xF54EF296;

    public const uint NodeName = 0xEFA8CE01;

    public const uint NodeLifeSpan = 0xF27FDE7D;

    public const uint NodeTransform = 0xE13A59A1;

    public const uint EmitterLodCurve = 0xFE077E05;

    public const uint EmitterInitialParticles = 0x0F9A9D52;

    public const uint EmitterFrequency = 0x023C350C;

    public const uint EmitterMaxParticles = 0xF5042852;

    public const uint EmitterEmitCount = 0xE7221F95;

    public const uint EmitterInitLifeSpan = 0x0A635880;

    public const uint EmitterPressure = 0x0AB180C5;

    public const uint EmitterVelocityApproach = 0x0681233E;

    public const uint ConeEmitterMinRadius = 0x1C73D16B;

    public const uint ConeEmitterMaxRadius = 0xF636F07F;

    public const uint ConeEmitterMinSpread = 0x100E7F55;

    public const uint ConeEmitterMaxSpread = 0xFA4B5E41;

    public const uint CubeEmitterWidth = 0xFD22A11C;

    public const uint CubeEmitterHeight = 0xEFB0F8CF;

    public const uint CubeEmitterDepth = 0x14B74EB2;

    public const uint CubeEmitterMinSpread = 0xE282006B;

    public const uint CubeEmitterMaxSpread = 0x08C7217F;

    public const uint SphereEmitterMinRadius = 0xF231FF60;

    public const uint SphereEmitterMaxRadius = 0x1874DE74;

    public const uint AirFieldMagnitude = 0xE5E3524C;

    public const uint AirFieldApproach = 0x10423CEB;

    public const uint GravityFieldGravity = 0xE02B8BD4;

    public const uint CollideFieldReflectivity = 0xF2468210;

    public const uint CollideFieldWidth = 0x138BDB51;

    public const uint CollideFieldHeight = 0x11336C98;

    public const uint CollideFieldReflectivityAlias = 0xE462B789;

    public const uint CollideFieldWidthAlias = 0x061AAF28;

    public const uint CollideFieldHeightAlias = 0x16FF3474;

    public const uint RadialFieldRadius = 0xFF28F620;

    public const uint RadialFieldAttenuation = 0x1A433168;

    public const uint RadialFieldMagnitude = 0x0064B3B9;

    public const uint RadialFieldApproach = 0xF3CF5EA5;

    public const uint TurbulenceFieldMagnitude = 0x1CEAC6D1;

    public const uint TurbulenceFieldApproach = 0x1B970B9A;

    public const uint BasicAppLodCurve = 0x0C53B008;

    public const uint BasicAppTriTexture = 0xF863872E;

    public const uint BasicAppQuadTexture = 0xF87B5FD5;

    public const uint BasicAppMotionBlur = 0xE91467F1;

    public const uint BasicAppColor = 0x048767E8;

    public const uint BasicAppAlpha = 0x04FC9016;

    public const uint BasicAppSize = 0xF7C2EBA9;

    public const uint BasicAppHToVAspect = 0xE0E97650;

    public const uint BasicAppRotate = 0x05DB630E;

    public const uint BasicAppTexName = 0x1BA23359;

    public const uint BasicAppBlendInfo = 0x1506EB6C;

    public const uint BasicAppUseCommonTexFrame = 0xE2F60EEB;

    public const uint BasicAppTexFrame = 0x015A6F47;

    public const uint BasicAppCommonTexFrame = 0xF52B8DD5;

    public const uint BasicAppFlipTexU = 0xF3D52EE4;

    public const uint BasicAppFlipTexV = 0xE8DC7F5E;

    public const uint RectAppCenterOnPos = 0xFB7958C1;

    public const uint RectAppViewingAngleFade = 0xF9FEBF0D;

    public const uint RectAppScale = 0xFBA203B8;

    public const uint RectAppLength = 0xE48DDAE2;

    public const uint RectAppWidth = 0x1266735F;

    public const uint OrientedAppHeight = 0xF267B8E1;

    public const uint OrientedAppWidth = 0xFA03992F;

    public const uint MeshAppMeshId = 0x0B7EE41C;

    public const uint MeshAppMeshName = 0x18DADCA8;

    public const uint MeshAppUseParticleTransform = 0x001FC112;

    public const uint MeshAppParticleTransform = 0xF0004D58;

    public const uint ParticleAppLifeName = 0x0EC7A290;

    public const uint ParticleAppDeathName = 0x03B76E6C;

    public const uint ParticleAppUseDynamicRotation = 0xE34C3C55;

    public const uint ParticleAppSmoothRotation = 0x049A6DBE;

    public const uint BeamAppDupeFirstParticle = 0xE8B8CDE7;

    public const uint BeamAppDisablePlaceHolder = 0x08508C35;

    public const uint BeamAppLineAppearance = 0x1C65B7B9;

    public const uint BeamAppUnnamedTransform = 0x0BA0B3BB;

    public const uint OldEmitterLodCurve = 0xEE1429BA;

    public const uint OldBasicAppLodCurve = 0xF0382D6B;
}

internal class FxNodeProperties
{
    public string? ClassName;

    public readonly FxAnimatedTransform Transform = new();

    public float LifeSpan = 3.0f;

    public string? Name { get; private set; }

    public uint NameCrc { get; private set; }

    public void SetName(string? name)
    {
        Name = name;
        NameCrc = FxMath.Crc(name);
    }

    public virtual bool SetBool(uint key, bool value) => false;

    public virtual bool SetInt(uint key, int value) => false;

    public virtual bool SetFloat(uint key, float value)
    {
        if (key != FxPropertyKeys.NodeLifeSpan)
        {
            return false;
        }
        LifeSpan = value;
        return true;
    }

    public virtual bool SetBlend(uint key, FxBlendPair value) => false;

    public virtual bool SetString(uint key, string? value)
    {
        if (key == FxPropertyKeys.NodeName)
        {
            SetName(value);
            return true;
        }
        if (key == FxPropertyKeys.NodeClassName)
        {
            Log.Warning("You can't set class name!!\n");
        }
        return false;
    }

    public virtual FxRampSingleRamp? GetRampSingleRamp(uint key) => null;

    public virtual FxRampColorRamp? GetRampColorRamp(uint key) => null;

    public virtual FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => null;

    public virtual FxAnimatedTransform? GetTransform(uint key) => key == FxPropertyKeys.NodeTransform ? Transform : null;
}

internal class FxEmitterProperties : FxNodeProperties
{
    public readonly FxAnimatedSingleRamp Frequency = FxAnimatedSingleRamp.Constant(100.0f);

    public readonly FxAnimatedSingleRamp MaxParticles = FxAnimatedSingleRamp.Constant(10000.0f);

    public readonly FxAnimatedSingleRamp InitLifeSpan = FxAnimatedSingleRamp.Constant(2.0f);

    public readonly FxAnimatedSingleRamp Pressure = FxAnimatedSingleRamp.Constant(10.0f);

    public readonly FxAnimatedSingleRamp EmitCount = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp VelocityApproach = FxAnimatedSingleRamp.Constant(0.0f);

    public readonly FxRampSingleRamp LodCurve = FxRampSingleRamp.Constant(1.0f);

    public int InitialParticles;

    public override bool SetInt(uint key, int value)
    {
        if (key != FxPropertyKeys.EmitterInitialParticles)
        {
            return false;
        }
        InitialParticles = value;
        return true;
    }

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key == FxPropertyKeys.EmitterLodCurve ? LodCurve : null;

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.EmitterFrequency => Frequency,
        FxPropertyKeys.EmitterMaxParticles => MaxParticles,
        FxPropertyKeys.EmitterEmitCount => EmitCount,
        FxPropertyKeys.EmitterPressure => Pressure,
        FxPropertyKeys.EmitterInitLifeSpan => InitLifeSpan,
        FxPropertyKeys.EmitterVelocityApproach => VelocityApproach,
        _ => null,
    };
}

internal class FxAppearanceProperties : FxNodeProperties
{
    public readonly FxRampSingleRamp LodCurve = FxRampSingleRamp.Constant(1.0f);

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key == FxPropertyKeys.BasicAppLodCurve ? LodCurve : null;
}

internal static class FxAppearanceFlags
{
    public const uint TriTexture = 0x0001;

    public const uint QuadTexture = 0x0002;

    public const uint MotionBlur = 0x0004;

    public const uint UseCommonTexFrame = 0x0008;

    public const uint FlipTexU = 0x1000;

    public const uint FlipTexV = 0x2000;

    public const uint CenterOnPos = 0x0001;

    public const uint ViewingAngleFade = 0x0010;

    public const uint DupeFirstParticle = 0x0100;

    public const uint DisablePlaceHolder = 0x0200;

    public const uint LineAppearance = 0x0400;

    public const uint UseDynamicRotation = 0x0001;

    public const uint SmoothRotation = 0x0002;
}

internal abstract class FxTexturedProperties(FxRampColorRamp color, FxBlendPair blend, uint flags) : FxAppearanceProperties
{
    public uint Flags = flags;

    public uint TextureCrc;

    public FxBlendPair Blend = blend;

    public readonly FxRampColorRamp Color = color;

    public readonly FxRampSingleRamp Alpha = FxRampSingleRamp.Constant(1.0f);

    public readonly FxRampSingleRamp TexFrame = FxRampSingleRamp.Constant(0.0f);

    public readonly FxAnimatedSingleRamp CommonTexFrame = FxAnimatedSingleRamp.Constant(0.0f);

    public static FxBlendPair AlphaBlend => new(D3D8Values.BlendSourceAlpha, D3D8Values.BlendInverseSourceAlpha);

    protected abstract uint FlagOf(uint key);

    public override bool SetBool(uint key, bool value)
    {
        uint bit = FlagOf(key);
        if (bit == 0)
        {
            return false;
        }
        Flags = value ? Flags | bit : Flags & ~bit;
        return true;
    }

    public override bool SetBlend(uint key, FxBlendPair value)
    {
        if (key != FxPropertyKeys.BasicAppBlendInfo)
        {
            return false;
        }
        Blend = value;
        return true;
    }

    public override bool SetString(uint key, string? value)
    {
        if (key != FxPropertyKeys.BasicAppTexName)
        {
            return base.SetString(key, value);
        }
        TextureCrc = DacomCrc.Compute(value ?? "");
        return true;
    }

    public override FxRampColorRamp? GetRampColorRamp(uint key) => key == FxPropertyKeys.BasicAppColor ? Color : null;

    public override FxRampSingleRamp? GetRampSingleRamp(uint key) => key switch
    {
        FxPropertyKeys.BasicAppAlpha => Alpha,
        FxPropertyKeys.BasicAppTexFrame => TexFrame,
        _ => base.GetRampSingleRamp(key),
    };

    public override FxAnimatedSingleRamp? GetAnimatedSingleRamp(uint key) => key == FxPropertyKeys.BasicAppCommonTexFrame ? CommonTexFrame : null;
}
