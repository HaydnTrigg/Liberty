using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Rendering.Interop;

namespace Liberty.Rendering.Materials;

public sealed class UVBone
{
    public float PlaneDistance;

    public float XToUScale;

    public float YToVScale;

    public float MinimumDu;

    public float MaximumDu;

    public float MinimumDv;

    public float MaximumDv;

    public bool GetUVOffset(in Vector look, out float du, out float dv)
    {
        float u = XToUScale * look.X * PlaneDistance;
        float v = look.Y * YToVScale * PlaneDistance;
        du = 0;
        dv = 0;
        bool result = Math.Abs(u) > 1e-4 || Math.Abs(v) > 1e-4;
        if (result)
        {
            if (u < MinimumDu)
            {
                u = MinimumDu;
            }
            else if (u > MaximumDu)
            {
                u = MaximumDu;
            }
            if (v < MinimumDv)
            {
                v = MinimumDv;
            }
            else if (v > MaximumDv)
            {
                v = MaximumDv;
            }
            du = u;
            dv = v;
        }
        return result;
    }
}

public sealed class UVBoneContext
{
    public UVBone? UVBone;

    public Transform BoneTransform = Transform.Identity;

    public nint BoneInstance = -1;

    public IEngineServices? Engine;

    public uint RenderedCount;
}

public sealed class EyeMaterial : MaterialBase
{
    public const string MapPattern = "^eye*";

    public const string Type = "EyeMaterial";

    private enum Option
    {
        AmbientColor,
        DiffuseColor,
        EmissiveColor,
        SpecularColor,
        SpecularPower,
        Opacity,
        TextureName,
        TextureWrapMode,
        TextureAddressU,
        TextureAddressV,
    }

    private static readonly MaterialOption[] OptionTable =
    [
        FloatOption(MaterialOptionType.Float3, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Ec", "Emissive Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Sc", "Specular Color", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, 0, "Sp", "Specular Power", 0.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float, 0, "Oc", "Opacity ", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Texture Name"),
        WrapModeOption("Dt_flags", "Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Texture U Address Mode", AddressClamp),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Texture V Address Mode", AddressClamp),
    ];

    public override string TypeName => Type;

    public override uint Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.Unknown08;

    protected override MaterialOption[] Options => OptionTable;

    public static bool AddMaterialMap(MaterialLibrary library) => library.AddMaterialMap(MaterialLibrary.MapByName, MapPattern, Type);

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, textures[0]);
        SetStageStates(0, MaterialStates.StageModulate);
        SetStageStates(1, MaterialStates.StageDisable);
        SetRenderStates(alphaBlend ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        if (context?.Extra is UVBoneContext uv && uv.UVBone != null && GetUVOffset(uv, out float du, out float dv))
        {
            Span<float> offset = stackalloc float[16];
            offset.Clear();
            offset[0] = 1.0f;
            offset[5] = 1.0f;
            offset[10] = 1.0f;
            offset[15] = 1.0f;
            offset[2] = du;
            offset[6] = dv;
            pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformCount2);
            PipelineAccess.SetTextureTransform(pipeline, 0, offset);
            uv.RenderedCount++;
        }
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (context != null)
        {
            pipeline.SetStageState(0, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
            SetColorVertex(context, false);
        }
        return true;
    }

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.AmbientColor => new(ref material.Ambient),
        Option.DiffuseColor => new(ref material.Diffuse),
        Option.EmissiveColor => new(ref material.Emissive),
        Option.SpecularColor => new(ref material.Specular),
        Option.SpecularPower => new(ref material.Power),
        Option.Opacity => new(ref material.Diffuse.W),
        Option.TextureName => new(ref textures[0].Name),
        Option.TextureWrapMode => new(ref textures[0].WrapMode),
        Option.TextureAddressU => new(ref textures[0].AddressU),
        Option.TextureAddressV => new(ref textures[0].AddressV),
        _ => default,
    };

    private static bool GetUVOffset(UVBoneContext uv, out float du, out float dv)
    {
        Vector look = uv.BoneTransform.Orientation.GetK();
        nint parent = uv.Engine?.GetParent(uv.BoneInstance) ?? -1;
        if (parent != -1)
        {
            look = Matrix3.TransposeMultiply(uv.Engine!.GetTransform(parent).Orientation, look);
        }
        return uv.UVBone!.GetUVOffset(look, out du, out dv);
    }
}
