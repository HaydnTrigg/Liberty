using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public abstract class DetailMapMaterialBase : MaterialBase
{
    protected enum Option
    {
        AmbientColor,

        DiffuseColor,

        DiffuseTextureName,

        DiffuseTextureWrapMode,

        DiffuseTextureAddressU,

        DiffuseTextureAddressV,

        FlipU,

        FlipV,

        DetailTextureName,

        DetailTextureWrapMode,

        DetailTextureAddressU,

        DetailTextureAddressV,

        TileRate,
    }

    protected const int DiffuseTexture = 0;

    protected const int DetailTexture = 1;

    protected float tileRate;

    protected uint flipU;

    protected uint flipV;

    protected static MaterialOption[] MakeOptions(string detailNameFile, string detailFlagsFile) =>
    [
        FloatOption(MaterialOptionType.Float3, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, ColorMax),
        TextureNameOption("Dt_name", "Diffuse Texture Name"),
        WrapModeOption("Dt_flags", "Diffuse Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Diffuse Texture U Address Mode", AddressClamp),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Diffuse Texture V Address Mode", AddressClamp),
        UIntOption(MaterialOptionType.UInt32, 0, "flip u", "Flip U ", 0, 0, 1),
        UIntOption(MaterialOptionType.UInt32, 0, "flip v", "Flip V ", 0, 0, 1),
        TextureNameOption(detailNameFile, "Detail Texture Name"),
        WrapModeOption(detailFlagsFile, "Detail Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, detailFlagsFile, "Detail Texture U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, detailFlagsFile, "Detail Texture V Address Mode"),
        FloatOption(MaterialOptionType.Float, 0, "TileRate", "Tile Rate ", TileRateDefault, float.MinValue, float.MaxValue),
    ];

    protected override OptionSlot GetOptionSlot(int index) => (Option)index switch
    {
        Option.AmbientColor => new(ref material.Ambient),
        Option.DiffuseColor => new(ref material.Diffuse),
        Option.DiffuseTextureName => new(ref textures[DiffuseTexture].Name),
        Option.DiffuseTextureWrapMode => new(ref textures[DiffuseTexture].WrapMode),
        Option.DiffuseTextureAddressU => new(ref textures[DiffuseTexture].AddressU),
        Option.DiffuseTextureAddressV => new(ref textures[DiffuseTexture].AddressV),
        Option.FlipU => new(ref flipU),
        Option.FlipV => new(ref flipV),
        Option.DetailTextureName => new(ref textures[DetailTexture].Name),
        Option.DetailTextureWrapMode => new(ref textures[DetailTexture].WrapMode),
        Option.DetailTextureAddressU => new(ref textures[DetailTexture].AddressU),
        Option.DetailTextureAddressV => new(ref textures[DetailTexture].AddressV),
        Option.TileRate => new(ref tileRate),
        _ => default,
    };

    protected override bool SetMaterialOption(int index, in MaterialOption option, in MaterialOptionValue value)
    {
        bool result = base.SetMaterialOption(index, option, value);
        if (index == (int)Option.FlipU)
        {
            flipU = (int)flipU > 0 ? 1u : 0u;
        }
        else if (index == (int)Option.FlipV)
        {
            flipV = (int)flipV > 0 ? 1u : 0u;
        }
        return result;
    }

    public override bool Unapply(MaterialContext? context)
    {
        ResetDetailStage();
        return true;
    }
}

public sealed class DetailMapMaterial : DetailMapMaterialBase
{
    private static readonly MaterialOption[] OptionTable = MakeOptions("Dm_name", "Dm_flags");

    private bool detailEnabled = true;

    private bool useDetailStage = true;

    public override string TypeName => "DetailMapMaterial";

    public override MaterialFlags Flags => (alphaBlend ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => OptionTable;

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        detailEnabled = services.Library.IsGlobalOptionSet(MaterialLibrary.DetailTextureOption);
        VerifyTextures();
        useDetailStage = true;
        Apply(null);
        GraphicsResult result = pipeline.VerifyState();
        useDetailStage = result >= GraphicsResult.Ok;
        if (!useDetailStage || !detailEnabled)
        {
            DisconnectTexture(textures[DetailTexture]);
            Apply(null);
            useDetailStage = false;
            detailEnabled = false;
            result = pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Apply(MaterialContext? context)
    {
        base.Apply(context);
        SetStageTexture(0, textures[DiffuseTexture]);
        SetStageStates(0, MaterialStates.StageModulate);
        uint nextStage = 1;
        if (useDetailStage)
        {
            SetStageTexture(1, textures[DetailTexture]);
            SetStageStates(1, MaterialStates.StageDetail);
            pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 0);
            SetStageTileRate(1, tileRate);
            nextStage = 2;
        }
        SetStageStates(nextStage, MaterialStates.StageDisable);
        SetRenderStates(MaterialStates.RenderOpaque);
        return true;
    }
}

public sealed class DetailMap2Dm1Msk2PassMaterial : DetailMapMaterialBase
{
    private static readonly MaterialOption[] OptionTable = MakeOptions("Dm1_name", "Dm1_flags");

    private uint passCount = 2;

    private bool detailEnabled = true;

    private bool useDetailStage = true;

    public override string TypeName => "DetailMap2Dm1Msk2PassMaterial";

    public override uint PassCount => passCount;

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => OptionTable;

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        passCount = 2;
        detailEnabled = services.Library.IsGlobalOptionSet(MaterialLibrary.DetailTextureOption);
        VerifyTextures();
        useDetailStage = true;
        ApplyPass(0);
        bool firstPassVerified = pipeline.VerifyState() >= GraphicsResult.Ok;
        ApplyPass(1);
        GraphicsResult result = pipeline.VerifyState();
        useDetailStage = firstPassVerified && result >= GraphicsResult.Ok;
        if (!useDetailStage || !detailEnabled)
        {
            DisconnectTexture(textures[DetailTexture]);
            useDetailStage = false;
            detailEnabled = false;
            passCount = 1;
            ApplyPass(0);
            result = pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Apply(MaterialContext? context) => true;

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (passCount == 1)
        {
            {
                using ScopedRenderState alphaTest = new(pipeline, RenderState.AlphaTestEnable, 0);
                ApplyPass(0);
                Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
            }
            Unapply(null);
            return true;
        }

        {
            using ScopedRenderState alphaTest = new(pipeline, RenderState.AlphaTestEnable, 1);
            using ScopedRenderState alphaReference = new(pipeline, RenderState.AlphaReference, 254);
            using ScopedRenderState alphaFunction = new(pipeline, RenderState.AlphaFunction, D3D8Values.CompareLess);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);

            pipeline.SetRenderState(RenderState.AlphaReference, 1);
            pipeline.SetRenderState(RenderState.AlphaFunction, D3D8Values.CompareGreater);
            using ScopedRenderState zFunction = new(pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
            ApplyPass(1);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        Unapply(null);
        return true;
    }

    private void ApplyPass(uint pass)
    {
        if (passCount == 1)
        {
            pipeline.SetMaterial(material);
            SetStageTexture(0, textures[DiffuseTexture]);
            SetStageStates(0, MaterialStates.StageModulate);
            SetStageStates(1, MaterialStates.StageDisable);
            SetRenderStates(MaterialStates.RenderOpaque);
            return;
        }
        if (pass == 0)
        {
            pipeline.SetMaterial(material);
            SetStageTexture(0, textures[DiffuseTexture]);
            SetStageStates(0, MaterialStates.StageModulate);
            uint nextStage = 1;
            if (useDetailStage)
            {
                SetStageTexture(1, textures[DetailTexture]);
                SetStageStates(1, MaterialStates.StageDetail);
                pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 0);
                SetStageTileRate(1, tileRate);
                nextStage = 2;
            }
            SetStageStates(nextStage, MaterialStates.StageDisable);
            SetRenderStates(MaterialStates.RenderOpaque);
        }
        else if (pass == 1 && useDetailStage)
        {
            SetStageStates(1, MaterialStates.StageDisable);
            SetRenderStates(MaterialStates.RenderAlphaBlend);
            pipeline.SetStageState(1, StageState.TextureTransformFlags, D3D8Values.TextureTransformDisable);
        }
    }
}
