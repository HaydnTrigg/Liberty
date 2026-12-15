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
        effect?.Release();
        return null;
    }

    public void Read(Liberty.Files.FileSystems.FileSystem? files)
    {
        if (files is UtfFileSystem utf)
        {
            Read(utf.Archive, utf.CurrentEntry);
        }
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

    public void Read(UtfArchive archive, UtfEntry directory)
    {
        FxFileReader? file = FxFileReader.Open(archive, directory, Section);
        if (file == null)
        {
            return;
        }
        bool result = file.ReadSingle(out float version) & file.ReadInt32(out int count);
        if (!result)
        {
            version = 0.0f;
            count = 0;
        }
        for (int index = 0; index < count && result; index++)
        {
            FxEffectArchetype archetype = new();
            bool succeeded = file.ReadString(out string name);
            if (succeeded)
            {
                archetype.Name = name;
                if (version >= 1.1f)
                {
                    succeeded = file.ReadSingle(out _) && file.ReadSingle(out _) && file.ReadSingle(out _) && file.ReadSingle(out _);
                }
            }
            int entries = 0;
            succeeded = succeeded && file.ReadInt32(out entries);
            for (int node = 0; succeeded && node < entries; node++)
            {
                FxNodeReference reference = default;
                succeeded = file.ReadUInt32(out reference.PlainNode) && file.ReadUInt32(out reference.NameHash) &&
                    file.ReadUInt32(out reference.ParentId) && file.ReadUInt32(out reference.Id);
                if (succeeded)
                {
                    archetype.AddNode(reference, reference.Id);
                }
            }
            succeeded = succeeded && file.ReadInt32(out entries);
            for (int association = 0; succeeded && association < entries; association++)
            {
                FxAssociation pair = default;
                succeeded = file.ReadUInt32(out pair.SourceId) && file.ReadUInt32(out pair.TargetId);
                if (succeeded)
                {
                    archetype.AddAssociation(pair);
                }
            }
            if (succeeded)
            {
                Add(archetype);
            }
            else
            {
                result = false;
            }
        }
    }
}
