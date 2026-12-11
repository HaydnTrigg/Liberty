using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Shading;

public abstract class TwoPassDetailMapMaterial : MaterialBase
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

        Detail0TextureName,

        Detail0TextureWrapMode,

        Detail0TextureAddressU,

        Detail0TextureAddressV,

        TileRate0,

        Detail1TextureName,

        Detail1TextureWrapMode,

        Detail1TextureAddressU,

        Detail1TextureAddressV,

        TileRate1,
    }

    protected const int DiffuseTexture = 0;

    protected const int Detail0Texture = 1;

    protected const int Detail1Texture = 2;

    private static readonly MaterialOption[] OptionTable =
    [
        FloatOption(MaterialOptionType.Float3, 0, "Ac", "Ambient Color", 1.0f, 0.0f, 1.0f),
        FloatOption(MaterialOptionType.Float3, 0, "Dc", "Diffuse Color", 1.0f, 0.0f, 1.0f),
        TextureNameOption("Dt_name", "Diffuse Texture Name"),
        WrapModeOption("Dt_flags", "Diffuse Texture Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dt_flags", "Diffuse Texture U Address Mode", AddressClamp),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dt_flags", "Diffuse Texture V Address Mode", AddressClamp),
        UIntOption(MaterialOptionType.UInt32, 0, "flip u", "Flip U ", 0, 0, 1),
        UIntOption(MaterialOptionType.UInt32, 0, "flip v", "Flip V ", 0, 0, 1),
        TextureNameOption("Dm0_name", "Detail Texture Alpha0 Name"),
        WrapModeOption("Dm0_flags", "Detail Texture Alpha0 Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dm0_flags", "Detail Texture Alpha0 U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dm0_flags", "Detail Texture Alpha0 V Address Mode"),
        FloatOption(MaterialOptionType.Float, 0, "TileRate0", "Tile Rate Alpha0", TileRateDefault, float.MinValue, float.MaxValue),
        TextureNameOption("Dm1_name", "Detail Texture Alpha1 Name"),
        WrapModeOption("Dm1_flags", "Detail Texture Alpha1 Wrap Mode"),
        AddressModeOption(MaterialOptionFlags.AddressU, "Dm1_flags", "Detail Texture Alpha1 U Address Mode"),
        AddressModeOption(MaterialOptionFlags.AddressV, "Dm1_flags", "Detail Texture Alpha1 V Address Mode"),
        FloatOption(MaterialOptionType.Float, 0, "TileRate1", "Tile Rate Alpha1", TileRateDefault, float.MinValue, float.MaxValue),
    ];

    protected float tileRate0;

    protected float tileRate1;

    protected uint flipU;

    protected uint flipV;

    protected uint passCount = 2;

    protected bool useDetailMaps = true;

    protected bool useDetailStage = true;

    public override uint PassCount => passCount;

    public override MaterialFlags Flags => MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => OptionTable;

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
        Option.Detail0TextureName => new(ref textures[Detail0Texture].Name),
        Option.Detail0TextureWrapMode => new(ref textures[Detail0Texture].WrapMode),
        Option.Detail0TextureAddressU => new(ref textures[Detail0Texture].AddressU),
        Option.Detail0TextureAddressV => new(ref textures[Detail0Texture].AddressV),
        Option.TileRate0 => new(ref tileRate0),
        Option.Detail1TextureName => new(ref textures[Detail1Texture].Name),
        Option.Detail1TextureWrapMode => new(ref textures[Detail1Texture].WrapMode),
        Option.Detail1TextureAddressU => new(ref textures[Detail1Texture].AddressU),
        Option.Detail1TextureAddressV => new(ref textures[Detail1Texture].AddressV),
        Option.TileRate1 => new(ref tileRate1),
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

    public override bool Apply(MaterialContext? context) => true;

    public override bool Unapply(MaterialContext? context)
    {
        ResetDetailStage();
        return true;
    }

    protected void UpdateUseDetailMaps() => useDetailMaps = services.Library.IsGlobalOptionSet(MaterialLibrary.DetailTextureOption);
}

public sealed class IllumDetailMapMaterial : TwoPassDetailMapMaterial
{
    public override string TypeName => "IllumDetailMapMaterial";

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        GraphicsResult result = GraphicsResult.Ok;
        passCount = 2;
        UpdateUseDetailMaps();
        VerifyTextures();
        bool pass0Verified = false;
        bool pass1Verified = false;
        useDetailStage = true;
        if (useDetailMaps)
        {
            ApplyPass(0);
            pass0Verified = pipeline.VerifyState() >= GraphicsResult.Ok;
            ApplyPass(1);
            pass1Verified = pipeline.VerifyState() >= GraphicsResult.Ok;
        }
        useDetailStage = pass0Verified && pass1Verified;
        if (!pass0Verified || !pass1Verified || !useDetailMaps)
        {
            passCount = 1;
            useDetailStage = pass0Verified;
            if (!pass0Verified || !useDetailMaps)
            {
                DisconnectTexture(textures[Detail0Texture]);
                useDetailStage = false;
                useDetailMaps = false;
                ApplyPass(0);
                result = pipeline.VerifyState();
            }
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (passCount == 1)
        {
            using ScopedRenderState alphaTest = new(pipeline, RenderState.AlphaTestEnable, 0);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        else
        {
            using ScopedRenderState alphaTest = new(pipeline, RenderState.AlphaTestEnable, 0);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
            pipeline.SetRenderState(RenderState.AlphaTestEnable, 1);
            using ScopedRenderState alphaReference = new(pipeline, RenderState.AlphaReference, 1);
            using ScopedRenderState alphaFunction = new(pipeline, RenderState.AlphaFunction, D3D8Values.CompareGreater);
            using ScopedRenderState zFunction = new(pipeline, RenderState.ZFunction, D3D8Values.CompareLessEqual);
            using ScopedRenderState zWrite = new(pipeline, RenderState.ZWriteEnable, 0);
            ApplyPass(1);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        Unapply(null);
        return true;
    }

    private void ApplyPass(uint pass)
    {
        switch (pass)
        {
            case 0:
            {
                pipeline.SetMaterial(material);
                SetStageTexture(0, textures[DiffuseTexture]);
                SetStageStates(0, MaterialStates.StageModulate);
                uint nextStage = 1;
                if (useDetailStage)
                {
                    SetStageTexture(1, textures[Detail0Texture]);
                    SetStageStates(1, MaterialStates.StageDetail);
                    pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 0);
                    SetStageTileRate(1, tileRate0);
                    nextStage = 2;
                }
                SetStageStates(nextStage, MaterialStates.StageDisable);
                SetRenderStates(MaterialStates.RenderOpaque);
                break;
            }
            case 1:
                SetStageStates(0, MaterialStates.StageSelectTexture);
                SetStageStates(1, MaterialStates.StageDetail);
                SetStageStates(2, MaterialStates.StageDisable);
                SetRenderStates(MaterialStates.RenderUnlitAlphaBlend);
                SetStageTexture(1, textures[Detail1Texture]);
                SetStageTileRate(1, tileRate1);
                break;
        }
    }
}

public sealed class Masked2DetailMapMaterial : TwoPassDetailMapMaterial
{
    public override string TypeName => "Masked2DetailMapMaterial";

    public override bool Verify(uint maxPasses, float maxDetailLevel)
    {
        passCount = 2;
        UpdateUseDetailMaps();
        VerifyTextures();
        useDetailStage = true;
        ApplyPass(0);
        bool pass0Verified = pipeline.VerifyState() >= GraphicsResult.Ok;
        ApplyPass(1);
        GraphicsResult result = pipeline.VerifyState();
        bool pass1Verified = result >= GraphicsResult.Ok;
        useDetailStage = pass0Verified && pass1Verified;
        if (!pass0Verified || !pass1Verified || !useDetailMaps)
        {
            DisconnectTexture(textures[Detail0Texture]);
            useDetailStage = false;
            useDetailMaps = false;
            passCount = 1;
            ApplyPass(0);
            result = pipeline.VerifyState();
        }
        Unapply(null);
        return result >= GraphicsResult.Ok;
    }

    public override bool Render(MaterialContext context, uint primitiveType, int startVertex, int vertexCount, int startIndex, int indexCount, MaterialRenderFlags flags)
    {
        if (passCount == 1)
        {
            using ScopedRenderState alphaTest = new(pipeline, RenderState.AlphaTestEnable, 0);
            ApplyPass(0);
            Draw(context, primitiveType, startVertex, vertexCount, startIndex, indexCount, flags);
        }
        else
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
        switch (pass)
        {
            case 0:
                pipeline.SetMaterial(material);
                SetStageTexture(0, textures[DiffuseTexture]);
                SetStageTexture(1, textures[Detail0Texture]);
                SetStageStates(0, MaterialStates.StageModulate);
                SetStageStates(1, MaterialStates.StageDetail);
                SetStageStates(2, MaterialStates.StageDisable);
                SetRenderStates(MaterialStates.RenderOpaque);
                pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 0);
                SetStageTileRate(1, tileRate0);
                break;
            case 1:
                SetStageStates(1, MaterialStates.StageDetail);
                SetStageStates(2, MaterialStates.StageDisable);
                SetRenderStates(MaterialStates.RenderAlphaBlend);
                SetStageTexture(1, textures[Detail1Texture]);
                pipeline.SetStageState(1, StageState.TextureCoordinateIndex, 0);
                SetStageTileRate(1, tileRate1);
                break;
        }
    }
}
