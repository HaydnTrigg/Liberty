using System.Collections.Generic;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public sealed class FxEffectLibrary(AlchemyRenderer renderer)
{
    private const string Section = "ALEffectLib";

    private readonly Dictionary<uint, FxEffectArchetype> archetypes = [];

    public IReadOnlyDictionary<uint, FxEffectArchetype> Archetypes => archetypes;

    public bool Add(FxEffectArchetype archetype, out uint id)
    {
        id = renderer.Nodes.NameHash(archetype.Name);
        if (archetypes.TryGetValue(id, out FxEffectArchetype? existing))
        {
            if (existing.Name != archetype.Name)
            {
                Log.Error("Different name generates same Hash value!!\n");
            }
            return false;
        }
        archetypes.Add(id, archetype);
        return true;
    }

    public FxEffectArchetype? Get(uint id) => archetypes.GetValueOrDefault(id);

    public void Shutdown() => archetypes.Clear();

    public FxEffect? Create(FxNode? attachment, uint id)
    {
        if (CreateEffect(attachment, id, out FxEffect? effect))
        {
            return effect;
        }
        effect?.Release();
        return null;
    }

    public bool Read(Liberty.Files.FileSystems.FileSystem? files) => files is UtfFileSystem utf && Read(utf.Archive, utf.CurrentEntry);

    public bool CreateEffect(FxNode? attachment, uint id, out FxEffect? effect)
    {
        effect = null;
        if (!archetypes.TryGetValue(id, out FxEffectArchetype? archetype))
        {
            return false;
        }
        effect = new FxEffect(renderer, archetype);
        return effect.Initialize(attachment);
    }

    public bool Read(UtfArchive archive, UtfEntry directory)
    {
        FxFileReader? file = FxFileReader.Open(archive, directory, Section);
        if (file == null)
        {
            return false;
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
            bool ok = file.ReadString(out string name);
            if (ok)
            {
                archetype.Name = name;
                FxSphere extra = default;
                if (version >= 1.1f)
                {
                    ok = file.ReadSingle(out extra.Center.X) && file.ReadSingle(out extra.Center.Y) && file.ReadSingle(out extra.Center.Z) &&
                        file.ReadSingle(out extra.Radius);
                }
                archetype.Extra = extra;
            }
            int entries = 0;
            ok = ok && file.ReadInt32(out entries);
            for (int node = 0; ok && node < entries; node++)
            {
                FxNodeReference reference = default;
                ok = file.ReadUInt32(out reference.DacomNode) && file.ReadUInt32(out reference.NameHash) &&
                    file.ReadUInt32(out reference.ParentId) && file.ReadUInt32(out reference.Id);
                if (ok)
                {
                    archetype.AddNode(reference, reference.Id);
                }
            }
            ok = ok && file.ReadInt32(out entries);
            for (int association = 0; ok && association < entries; association++)
            {
                FxAssociation pair = default;
                ok = file.ReadUInt32(out pair.SourceId) && file.ReadUInt32(out pair.TargetId);
                if (ok)
                {
                    archetype.AddAssociation(pair);
                }
            }
            if (ok)
            {
                Add(archetype, out _);
            }
            else
            {
                result = false;
            }
        }
        return result;
    }
}
