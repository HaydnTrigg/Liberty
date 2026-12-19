using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Liberty.Engine.Meshes;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Rendering.Materials;

public sealed class MaterialAnimation
{
    private readonly SortedDictionary<uint, MaterialAnimationData> _animations = [];
    private readonly List<MaterialAnimationInstance> _instances = [];

    public List<MaterialAnimationData>? LoadLibrary(UtfEntry? directory)
    {
        if (directory?.Directory("MaterialAnim") is not UtfEntry folder)
        {
            return null;
        }
        List<MaterialAnimationData>? loaded = null;
        foreach (UtfEntry child in folder.Children)
        {
            string name = child.Name;
            if (!child.IsDirectory || name.StartsWith('.'))
            {
                continue;
            }
            MaterialAnimationData animation = Read(child, DacomCrc.Compute(name));
            loaded ??= [];
            _animations[animation.Crc] = animation;
            loaded.Add(animation);
        }
        return loaded;
    }

    private static MaterialAnimationData Read(UtfEntry directory, uint crc)
    {
        uint count = directory.ReadAll("MACount") is byte[] { Length: >= 4 } countBytes ? BitConverter.ToUInt32(countBytes) : 0;
        if (count == 0)
        {
            return new MaterialAnimationData(crc, 0, [], []);
        }
        uint flags = directory.ReadAll("MAFlags") is byte[] { Length: >= 4 } flagBytes ? BitConverter.ToUInt32(flagBytes) : 0;
        MaterialAnimationDelta[] deltas = directory.ReadAll("MADeltas") is byte[] deltaBytes ? ReadArray<MaterialAnimationDelta>(deltaBytes, (int)count) : [];
        return new MaterialAnimationData(crc, flags, deltas, ReadArray<MaterialAnimationKey>(directory.ReadAll("MAKeys"), (int)count - 1));
    }

    private static T[] ReadArray<T>(byte[]? bytes, int count) where T : struct
    {
        T[] items = new T[count];
        if (bytes != null)
        {
            Span<byte> target = MemoryMarshal.AsBytes(items.AsSpan());
            bytes.AsSpan(0, Math.Min(bytes.Length, target.Length)).CopyTo(target);
        }
        return items;
    }

    public void FreeLibrary(IReadOnlyList<MaterialAnimationData>? library)
    {
        foreach (MaterialAnimationData animation in library ?? [])
        {
            _animations.Remove(animation.Crc);
        }
    }

    public MaterialAnimationInstance? CreateInstance(uint nameCrc)
    {
        if (!_animations.TryGetValue(nameCrc, out MaterialAnimationData? animation))
        {
            return null;
        }
        MaterialAnimationInstance instance = new(this, animation);
        _instances.Add(instance);
        return instance;
    }

    internal void Remove(MaterialAnimationInstance instance) => _instances.Remove(instance);

    public void Update(float seconds)
    {
        foreach (MaterialAnimationInstance instance in _instances)
        {
            instance.Update(seconds);
        }
    }
}
