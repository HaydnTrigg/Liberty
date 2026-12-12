namespace Liberty.Rendering.Alchemy;

internal sealed class FxMeshAppearanceProperties : FxAppearanceProperties
{
    public readonly FxAnimatedTransform ParticleTransform = new();

    public string? MeshName = "";

    public bool UseParticleTransform;

    public override void SetBool(uint key, bool value)
    {
        if (key != FxPropertyKeys.MeshAppearanceUseParticleTransform)
        {
            return;
        }
        UseParticleTransform = value;
    }

    public override bool SetString(uint key, string? value)
    {
        if (key != FxPropertyKeys.MeshAppearanceMeshName)
        {
            return base.SetString(key, value);
        }
        MeshName = value;
        return true;
    }

    public override FxAnimatedTransform? GetTransform(uint key) => key == FxPropertyKeys.MeshAppearanceParticleTransform ? ParticleTransform : base.GetTransform(key);
}
