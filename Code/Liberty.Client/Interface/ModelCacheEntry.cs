using Liberty.Client.Common;
using Liberty.Engine.Scene;

namespace Liberty.Client.Interface;

public class ModelCacheEntry
{
    public ModelCacheEntry(ArchetypeLease? archetype) => this.Archetype = archetype;

    public bool Equal(EngineArchetype? other) => Archetype?.Archetype == other;

    public ArchetypeLease? Archetype;

    public ModelLibraries? ModelMaterials;
}
