using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public sealed class FxEffectLibrary(AlchemyRenderer renderer)
{
    private const string Section = "ALEffectLib";

    private readonly Dictionary<uint, FxEffectArchetype> _archetypes = [];

    public IReadOnlyDictionary<uint, FxEffectArchetype> Archetypes => _archetypes;

    public void Add(FxEffectArchetype archetype)
    {
        uint id = renderer.Nodes.NameHash(archetype.Name);
        if (_archetypes.TryGetValue(id, out FxEffectArchetype? existing))
        {
            if (existing.Name != archetype.Name)
            {
                Log.Error("Different name generates same Hash value!!\n");
            }
            return;
        }
        _archetypes.Add(id, archetype);
    }

    public FxEffectArchetype? Get(uint id) => _archetypes.GetValueOrDefault(id);

    public void Shutdown() => _archetypes.Clear();

    public FxEffect? Create(FxNode? attachment, uint id)
    {
        if (CreateEffect(attachment, id, out FxEffect? effect))
        {
            return effect;
        }
        effect?.Dispose();
        return null;
    }

    public bool CreateEffect(FxNode? attachment, uint id, [NotNullWhen(true)] out FxEffect? effect)
    {
        effect = null;
        if (!_archetypes.TryGetValue(id, out FxEffectArchetype? archetype))
        {
            return false;
        }
        effect = new FxEffect(renderer, archetype);
        return effect.Initialize(attachment);
    }

    public void Read(UtfEntry? directory)
    {
        if ((directory is UtfEntry found ? FxFileReader.Open(found, Section) : null) is not FxFileReader file)
        {
            return;
        }
        try
        {
            float version = file.ReadSingle();
            int count = file.ReadInt32();
            for (int index = 0; index < count; index++)
            {
                if (file.ReadString() is not string name)
                {
                    return;
                }
                FxEffectArchetype archetype = new() { Name = name };
                if (version >= 1.1f)
                {
                    file.ReadSingle();
                    file.ReadSingle();
                    file.ReadSingle();
                    file.ReadSingle();
                }
                int entries = file.ReadInt32();
                for (int node = 0; node < entries; node++)
                {
                    FxNodeReference reference = new()
                    {
                        PlainNode = file.ReadUInt32(),
                        NameHash = file.ReadUInt32(),
                        ParentId = file.ReadUInt32(),
                        Id = file.ReadUInt32(),
                    };
                    archetype.AddNode(reference, reference.Id);
                }
                entries = file.ReadInt32();
                for (int association = 0; association < entries; association++)
                {
                    archetype.AddAssociation(new FxAssociation { SourceId = file.ReadUInt32(), TargetId = file.ReadUInt32() });
                }
                Add(archetype);
            }
        }
        catch (FxFileReader.EndOfDataException)
        {
        }
    }
}
