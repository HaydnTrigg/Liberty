using System;
using Liberty.Files.Profile;
using Liberty.Graphics.Textures;
using Liberty.Rendering.Alchemy;

namespace Liberty.Rendering.Interop;

public static class AlchemyEntryPoints
{
    public static AlchemyRenderer Create(Func<TextureLibrary?> textures)
    {
        ProfileSection? section = ProfileFile.Dacom?.Section("Alchemy");
        AlchemyRenderer alchemy = new(section != null ? AlchemyOptions.Read(section) : new AlchemyOptions(), RenderHost.Pipeline, textures);
        alchemy.Runtime.NodeLibrary = alchemy.Nodes;
        alchemy.Runtime.EffectLibrary = new FxEffectLibrary(alchemy);
        return alchemy;
    }
}
