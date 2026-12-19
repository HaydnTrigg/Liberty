using Liberty.Files.Profile;

namespace Liberty.Graphics;

public sealed class DeviceAbilities
{
    public bool Geometry { get; private init; }

    public bool SquareTexturesOnly { get; private init; }

    public uint TextureMaxWidth { get; private init; }

    public uint TextureMaxHeight { get; private init; }

    public bool CubeMaps { get; private init; }

    public bool DepthBias { get; private init; }

    public bool FogW { get; private init; }

    public uint SupportLevel { get; private init; }

    public uint BadModeWidth { get; private init; }

    internal static DeviceAbilities Read(ProfileSection profile, uint maxTextureSize) => new()
    {
        Geometry = profile.GetBool("DEVICE_GEOMETRY", true),
        SquareTexturesOnly = profile.GetBool("TEXTURE_SQUARE_ONLY", false),
        TextureMaxWidth = profile.GetUnsigned("TEXTURE_MAX_WIDTH", maxTextureSize),
        TextureMaxHeight = profile.GetUnsigned("TEXTURE_MAX_HEIGHT", maxTextureSize),
        CubeMaps = profile.GetBool("TEXTURE_CUBEMAPS", true),
        DepthBias = profile.GetBool("DEPTH_BIAS", true),
        FogW = profile.GetBool("FOG_W", true),
        SupportLevel = profile.GetUnsigned("DEVICE_SUPPORT_LEVEL", 0),
        BadModeWidth = profile.GetUnsigned("DEVICE_BAD_MODE", 0),
    };
}
