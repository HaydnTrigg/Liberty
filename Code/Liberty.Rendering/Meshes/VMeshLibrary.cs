using System.Collections.Generic;
using Liberty.Engine.Meshes;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshLibrary(RenderPipeline pipeline)
{
    private const string DirectoryName = "VMeshLibrary";

    private readonly Dictionary<uint, VMeshEntry> _meshes = [];

    public VMeshSet LoadLibrary(UtfEntry? directory)
    {
        if (directory?.Directory(DirectoryName) is not UtfEntry library)
        {
            return VMeshSet.None;
        }

        List<VMeshEntry> loaded = [];
        VMeshBufferGroup? group = null;
        foreach (UtfEntry entry in library.Children)
        {
            string name = entry.Name;
            if (!entry.IsDirectory || name.StartsWith('.'))
            {
                continue;
            }

            VMeshEntry? mesh = Load(entry, name);
            if (mesh == null)
            {
                Log.Warning($"couldnt load {name}");
                continue;
            }

            loaded.Add(mesh);
            group ??= new VMeshBufferGroup(pipeline);
            if (!group.Add(mesh))
            {
                if (group.IsEmpty)
                {
                    group.FreeBuffers();
                }
                group = new VMeshBufferGroup(pipeline);
                if (!group.Add(mesh))
                {
                    Log.Warning($"couldnt add vmesh to vmeshlibrary? {name}");
                }
            }
        }

        if (group != null && group.IsEmpty)
        {
            group.FreeBuffers();
        }
        return loaded.Count != 0 ? new VMeshSet(loaded) : VMeshSet.None;
    }

    public VMeshEntry? Find(uint nameCrc) => _meshes.GetValueOrDefault(nameCrc);

    internal void Forget(uint nameCrc) => _meshes.Remove(nameCrc);

    private VMeshEntry? Load(UtfEntry directory, string name)
    {
        uint crc = DacomCrc.Compute(name);
        if (Find(crc) is VMeshEntry shared)
        {
            shared.AddReference();
            return shared;
        }
        VMeshData? data = VMeshData.Read(directory);
        if (data == null)
        {
            Log.Error("couldnt load vmesh persistant data; bad version?");
            return null;
        }
        if (!data.HasGroupIndices)
        {
            Log.Warning($"mesh in old format: {name}");
            return null;
        }
        VMeshEntry mesh = new(this, crc, data);
        _meshes[crc] = mesh;
        return mesh;
    }
}
