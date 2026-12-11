using System;
using System.Numerics;

namespace Liberty.Rendering.Materials.FL;

public sealed class ColorizeMaterial : StandardMaterial
{
    public const uint OwnTexture = 0x01;

    private const int ColorizeOptionsIndex = (int)StandardOption.Count;

    private static readonly MaterialOption[] OptionTable =
        StandardOptions(MaterialOptionType.Float4, UIntOption(MaterialOptionType.UInt32, 0, "flcopt", "Colorize Options", 0, 0, 0));

    private float alpha;

    private uint colorizeOptions;

    public override string TypeName => "ColorizeMaterial";

    public override MaterialFlags Flags => (alphaBlend || alpha < 1.0f ? MaterialFlags.Translucent : 0) | MaterialFlags.OpacityPass;

    protected override MaterialOption[] Options => OptionTable;

    public override bool Verify(uint maxPasses, float maxDetailLevel) => true;

    public override bool Apply(MaterialContext? context)
    {
        float opacity = alpha;
        if ((colorizeOptions & OwnTexture) == 0)
        {
            if (context?.Material is not IMaterial group)
            {
                return false;
            }
            GroupMaterial.Apply(context);
            const int groupOpacity = (int)StandardOption.Opacity;
            if (group.GetOption(groupOpacity, out MaterialOption option) && option.Name.StartsWith("Oc", StringComparison.Ordinal))
            {
                group.GetOptionValue(groupOpacity, out MaterialOptionValue value);
                opacity *= value.Floats.X;
            }
        }
        else
        {
            SetDisabledTexture();
        }

        material.Diffuse.W = opacity;
        pipeline.SetMaterial(material);
        SetRenderStates(material.Diffuse.W < 1.0f ? MaterialStates.RenderAlphaBlend : MaterialStates.RenderOpaque);
        return true;
    }

    public override bool Unapply(MaterialContext? context)
    {
        if (context?.Material != null)
        {
            GroupMaterial.Unapply(context);
        }
        return true;
    }

    protected override OptionSlot GetOptionSlot(int index) => index == ColorizeOptionsIndex ? new(ref colorizeOptions) : base.GetOptionSlot(index);

    protected override bool SetMaterialOption(int index, in MaterialOption option, in MaterialOptionValue value)
    {
        switch (index)
        {
            case (int)StandardOption.AmbientColor:
                material.Ambient = new Vector4(value.Floats.X, value.Floats.Y, value.Floats.Z, 1.0f);
                if (value.Type == MaterialOptionType.Float4)
                {
                    alpha = value.Floats.W;
                }
                return true;
            case ColorizeOptionsIndex:
                colorizeOptions = value.UInt;
                return true;
        }
        return base.SetMaterialOption(index, option, value);
    }
}
