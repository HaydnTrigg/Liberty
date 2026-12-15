using Liberty.Files.Profile;

namespace Liberty.Rendering.Alchemy;

public sealed record AlchemyOptions(
    int BasicPool = AlchemyOptions.DefaultPoolSize,
    int ParticlePool = AlchemyOptions.DefaultPoolSize,
    int RectPool = AlchemyOptions.DefaultPoolSize,
    int PerpPool = AlchemyOptions.DefaultPoolSize,
    int MeshPool = AlchemyOptions.DefaultPoolSize,
    int OrientedPool = AlchemyOptions.DefaultPoolSize,
    int DustPool = AlchemyOptions.DefaultPoolSize,
    int BeamPool = AlchemyOptions.DefaultPoolSize)
{
    public const int DefaultPoolSize = 1000;

    public static AlchemyOptions Read(ProfileSection section) => new(
        (int)section.GetUnsigned("FxBasicAppearance.poolSize", DefaultPoolSize),
        (int)section.GetUnsigned("FxParticleAppearance.poolSize", DefaultPoolSize),
        (int)section.GetUnsigned("FxRectAppearance.poolSize", DefaultPoolSize),
        (int)section.GetUnsigned("FxPerpAppearance.poolSize", DefaultPoolSize),
        (int)section.GetUnsigned("FxMeshAppearance.poolSize", DefaultPoolSize),
        (int)section.GetUnsigned("FxOrientedAppearance.poolSize", DefaultPoolSize),
        (int)section.GetUnsigned("FLDustAppearance.poolSize", DefaultPoolSize),
        (int)section.GetUnsigned("FLBeamAppearance.poolSize", DefaultPoolSize));
}
