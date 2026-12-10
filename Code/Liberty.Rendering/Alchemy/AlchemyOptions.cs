using Liberty.Files.Profile;

namespace Liberty.Rendering.Alchemy;

public sealed record AlchemyOptions(
    int BasicPool = 1000,
    int ParticlePool = 1000,
    int RectPool = 1000,
    int PerpPool = 1000,
    int MeshPool = 1000,
    int OrientedPool = 1000,
    int DustPool = 1000,
    int BeamPool = 1000)
{
    public static AlchemyOptions Read(ProfileSection section) => new(
        (int)section.GetUnsigned("FxBasicAppearance.poolSize", 1000),
        (int)section.GetUnsigned("FxParticleAppearance.poolSize", 1000),
        (int)section.GetUnsigned("FxRectAppearance.poolSize", 1000),
        (int)section.GetUnsigned("FxPerpAppearance.poolSize", 1000),
        (int)section.GetUnsigned("FxMeshAppearance.poolSize", 1000),
        (int)section.GetUnsigned("FxOrientedAppearance.poolSize", 1000),
        (int)section.GetUnsigned("FLDustAppearance.poolSize", 1000),
        (int)section.GetUnsigned("FLBeamAppearance.poolSize", 1000));
}
