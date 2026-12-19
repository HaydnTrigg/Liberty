using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files.Utf;

namespace Liberty.Rendering.Characters;

public sealed class SkeletonArchetype(SceneEngine engine)
{
    private ArchetypeLease? _root;

    public List<BoneArchetype> Bones { get; } = [];

    public EngineArchetype? Root => _root?.Archetype;

    public bool Load(string name, UtfEntry root)
    {
        foreach (UtfEntry entry in root.Children)
        {
            if (!entry.Name.EndsWith(".3db", StringComparison.OrdinalIgnoreCase) || entry.OpenDirectory() is not UtfEntry bone)
            {
                continue;
            }
            UtfEntry skeleton = bone.Directory("DFMSkeleton") ?? bone;
            Transform boneToRoot = default;
            if (skeleton.Read("Bone to root", ref boneToRoot))
            {
                Bones.Add(new BoneArchetype
                {
                    Lease = engine.CreateArchetype(PartName.FromName(entry.Name), skeleton),
                    BoneToRoot = boneToRoot,
                });
            }
        }

        UtfEntry? searchPath = engine.SearchPath;
        engine.SearchPath = root;

        _root = engine.CreateArchetype(PartName.FromName(name), root);

        engine.SearchPath = searchPath;

        return _root != null;
    }

    public void Release()
    {
        foreach (BoneArchetype bone in Bones)
        {
            bone.Lease?.Dispose();
        }

        _root?.Dispose();
        Bones.Clear();
        _root = null;
    }
}
