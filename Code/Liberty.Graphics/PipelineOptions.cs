using Liberty.Files.Profile;

namespace Liberty.Graphics;

internal sealed class PipelineOptions
{
    public static readonly PipelineOptions Default = Read(ProfileSection.None);

    public bool Textures { get; private init; }

    public bool TextureLevels { get; private init; }

    public uint LastStage { get; private init; }

    public bool ViewSpaceLights { get; private init; }

    public uint ClearColor { get; private init; }

    public float ClearDepth { get; private init; }

    public bool BrokenModulate2X { get; private init; }

    public bool BrokenFlip { get; private init; }

    public static PipelineOptions Read(ProfileSection profile) => new()
    {
        Textures = profile.GetBool("TEXTURE", true),
        TextureLevels = profile.GetBool("TEXTURE_LOD", true),
        LastStage = System.Math.Min(profile.GetUnsigned("BROKEN_MULTITEXTURE", RenderPipeline.StageCount - 1), RenderPipeline.StageCount - 1),
        ViewSpaceLights = profile.GetBool("VIEWSPACE_LIGHTS", true),
        ClearColor = profile.GetUnsigned("CLEAR_COLOR", 0),
        ClearDepth = profile.GetFloat("CLEAR_ZDEPTH", 1.0f),
        BrokenModulate2X = profile.GetBool("BROKEN_MOD2X", false),
        BrokenFlip = profile.GetBool("BROKEN_FLIP", false),
    };
}
