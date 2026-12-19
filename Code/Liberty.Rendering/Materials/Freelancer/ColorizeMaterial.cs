using System.Numerics;

namespace Liberty.Rendering.Materials.Freelancer;

public sealed class ColorizeMaterial : StandardMaterial
{
    private float _alpha = 1.0f;

    public bool UsesOwnTexture { get; set; }

    public Vector4 Color
    {
        set
        {
            Material.Ambient = new Vector4(value.X, value.Y, value.Z, 1.0f);
            _alpha = value.W;
        }
    }

    public override string TypeName => "ColorizeMaterial";

    public override bool IsTranslucent => AlphaBlend || _alpha < 1.0f;

    protected override bool VerifyStates() => true;

    public override void Apply(MaterialContext? context)
    {
        float opacity = _alpha;
        if (!UsesOwnTexture)
        {
            if (context?.Material is not MaterialBase group)
            {
                return;
            }
            group.Apply(context);
            opacity *= group.Opacity;
        }
        else
        {
            SetDisabledTexture();
        }

        Material.Diffuse.W = opacity;
        Pipeline.SetMaterial(Material);
        MaterialStates.Lit(ref Pipeline.States, Material.Diffuse.W < 1.0f);
    }

    public override void Unapply(MaterialContext? context)
    {
        if (context?.Material != null)
        {
            context.RequiredMaterial.Unapply(context);
        }
    }

    protected override void LoadAmbient(MaterialReader reader)
    {
        Vector4 color = default;
        if (reader.Color4("Ac", ref color))
        {
            Color = color;
        }
    }

    protected override void Load(MaterialReader reader)
    {
        base.Load(reader);
        uint options = 0;
        if (reader.UInt("flcopt", ref options))
        {
            UsesOwnTexture = (options & 1) != 0;
        }
    }
}
