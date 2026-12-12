using System;
using System.Collections.Generic;
using Liberty.Engine.Components;
using Liberty.Engine.Meshes;
using Liberty.Files.FileSystems;
using Liberty.Files.Utf;
using Liberty.Graphics;
using Liberty.Platform;

namespace Liberty.Rendering.Meshes;

public sealed class VMeshLibrary(RenderPipeline pipeline)
{
    private const string DirectoryName = "VMeshLibrary";
    private const string LodTag = ".lod";

    private readonly Dictionary<uint, VMeshEntry> _meshes = [];

    internal RenderPipeline Pipeline { get; } = pipeline;

    public IReadOnlyList<VMeshEntry>? LoadLibrary(FileSystem? files, int minimumLod) =>
        files is UtfFileSystem utf ? LoadLibrary(utf.CurrentEntry, minimumLod) : null;

    public IReadOnlyList<VMeshEntry>? LoadLibrary(UtfEntry directory, int minimumLod)
    {
        if (MeshFile.Directory(directory, DirectoryName) is not UtfEntry library)
        {
            return null;
        }

        List<VMeshEntry>? loaded = null;
        VMeshBufferGroup? group = null;
        foreach (UtfEntry entry in library.Archive.Children(library))
        {
            string name = entry.Name;
            if (!entry.IsDirectory || name.StartsWith('.'))
            {
                continue;
            }
            if (minimumLod >= 0)
            {
                int lod = name.IndexOf(LodTag, StringComparison.Ordinal);
                if (lod >= 0 && CharacterAfterLodTag(name, lod) - '0' < minimumLod)
                {
                    continue;
                }
            }

            VMeshEntry? mesh = Load(entry, name);
            if (mesh == null)
            {
                Log.Warning($"couldnt load {name}");
                continue;
            }

            (loaded ??= []).Add(mesh);
            mesh.AddReference();
            group ??= new VMeshBufferGroup(Pipeline);
            if (!group.Add(mesh))
            {
                if (group.IsEmpty)
                {
                    group.FreeBuffers();
                }
                group = new VMeshBufferGroup(Pipeline);
                if (!group.Add(mesh))
                {
                    Log.Warning($"couldnt add vmesh to vmeshlibrary? {name}");
                }
            }

            mesh.Release();
        }

        if (group != null && group.IsEmpty)
        {
            group.FreeBuffers();
        }
        return loaded;
    }

    public void FreeLibrary(IReadOnlyList<VMeshEntry>? library)
    {
        if (library == null)
        {
            return;
        }
        foreach (VMeshEntry mesh in library)
        {
            mesh.Release();
        }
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
        if ((data.Flags & VMeshData.GroupIndices) == 0)
        {
            Log.Warning($"mesh in old format: {name}");
            return null;
        }
        VMeshEntry mesh = new(this, crc, data);
        _meshes[crc] = mesh;
        return mesh;
    }

    private static char CharacterAfterLodTag(string name, int tagIndex) =>
        tagIndex + LodTag.Length < name.Length ? name[tagIndex + LodTag.Length] : '\0';
}
