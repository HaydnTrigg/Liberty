namespace Liberty.Rendering.Alchemy;

internal sealed class FxMeshAppearanceProperties : FxAppearanceProperties
{
    public readonly FxAnimatedTransform ParticleTransform = new();

    public string? MeshName = "";

    public bool UseParticleTransform;

    public override void SetBool(FxPropertyKey key, bool value)
    {
        if (key != FxPropertyKey.MeshAppearanceUseParticleTransform)
        {
            return;
        }
        UseParticleTransform = value;
    }

    public override bool SetString(FxPropertyKey key, string? value)
    {
        if (key != FxPropertyKey.MeshAppearanceMeshName)
        {
            return base.SetString(key, value);
        }
        MeshName = value;
        return true;
    }

    public override FxAnimatedTransform? GetTransform(FxPropertyKey key) => key == FxPropertyKey.MeshAppearanceParticleTransform ? ParticleTransform : base.GetTransform(key);
}
