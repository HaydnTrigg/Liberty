using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Engine.Components;
using Liberty.Engine.Meshes;
using Liberty.Files.Utf;

namespace Liberty.Rendering.Materials;

public sealed class MaterialAnimation : IMaterialAnimations
{
    private sealed class Instance(MaterialAnimation library, MaterialAnimationData animation) : IMaterialAnimation
    {
        private float _time;
        private int _frame;

        public void Update(float seconds)
        {
            if (seconds <= 0.0f || animation.Deltas.Length == 0)
            {
                return;
            }
            _time += seconds;
            while (_time > animation.Deltas[_frame].Duration)
            {
                _time -= animation.Deltas[_frame].Duration;
                if (++_frame >= animation.Deltas.Length)
                {
                    _frame = 0;
                }
            }
        }

        public bool GetTransform(Span<float> matrix)
        {
            if (animation.Deltas.Length == 0)
            {
                return false;
            }
            for (int index = 0; index < 16; index++)
            {
                matrix[index] = index % 5 == 0 ? 1.0f : 0.0f;
            }
            MaterialAnimationKey key = _frame != 0 ? animation.Keys[_frame - 1] : default;
            MaterialAnimationDelta delta = animation.Deltas[_frame];
            matrix[2] = delta.UOffset * _time + key.UOffset;
            matrix[6] = delta.VOffset * _time + key.VOffset;
            matrix[0] = delta.UScale * _time + key.UScale + 1.0f;
            matrix[5] = delta.VScale * _time + key.VScale + 1.0f;
            return true;
        }

        public void Release() => library._instances.Remove(this);
    }

    private readonly SortedDictionary<uint, MaterialAnimationData> _animations = [];
    private readonly List<Instance> _instances = [];

    public List<MaterialAnimationData>? LoadLibrary(Liberty.Files.FileSystems.FileSystem? files) =>
        files is UtfFileSystem utf ? LoadLibrary(utf.Archive, utf.CurrentEntry) : null;

    public List<MaterialAnimationData>? LoadLibrary(UtfArchive archive, UtfEntry directory)
    {
        if (MeshFile.Directory(directory, "MaterialAnim") is not UtfEntry folder)
        {
            return null;
        }
        List<MaterialAnimationData>? loaded = null;
        foreach (UtfEntry child in archive.Children(folder))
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
        uint count = MeshFile.Read(directory, "MACount") is byte[] { Length: >= 4 } countBytes ? BitConverter.ToUInt32(countBytes) : 0;
        if (count == 0)
        {
            return new MaterialAnimationData(crc, 0, [], []);
        }
        uint flags = MeshFile.Read(directory, "MAFlags") is byte[] { Length: >= 4 } flagBytes ? BitConverter.ToUInt32(flagBytes) : 0;
        MaterialAnimationDelta[] deltas = MeshFile.Read(directory, "MADeltas") is byte[] deltaBytes ? ReadArray<MaterialAnimationDelta>(deltaBytes, (int)count) : [];
        return new MaterialAnimationData(crc, flags, deltas, ReadArray<MaterialAnimationKey>(MeshFile.Read(directory, "MAKeys"), (int)count - 1));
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

    public IMaterialAnimation? CreateInstance(uint nameCrc)
    {
        if (!_animations.TryGetValue(nameCrc, out MaterialAnimationData? animation))
        {
            return null;
        }
        Instance instance = new(this, animation);
        _instances.Add(instance);
        return instance;
    }

    public void Update(float seconds)
    {
        foreach (Instance instance in _instances)
        {
            instance.Update(seconds);
        }
    }
}
