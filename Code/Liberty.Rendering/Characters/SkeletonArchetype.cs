using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Files.FileSystems;

namespace Liberty.Rendering.Characters;

public sealed class SkeletonArchetype(SceneEngine engine)
{
    public List<BoneArchetype> Bones { get; } = [];

    public int Root { get; private set; } = SceneEngine.InvalidIndex;

    public bool Load(string name, FileSystem file)
    {
        nint search = file.FindFirst("*.3db", out FindData found);
        if (search != FileSystem.InvalidHandle)
        {
            do
            {
                if (file.CreateInstance(SceneFiles.Describe(found.Name, search), out FileSystem? boneFile) == GeneralResult.Ok && boneFile != null)
                {
                    bool inDirectory = boneFile.SetCurrentDirectory("DFMSkeleton");
                    Transform boneToRoot = default;
                    bool read = SceneFiles.ReadValue(boneFile, "Bone to root", ref boneToRoot);
                    if (inDirectory)
                    {
                        file.SetCurrentDirectory("..");
                    }

                    if (read)
                    {
                        Bones.Add(new BoneArchetype
                        {
                            Archetype = engine.CreateArchetype(PartName.FromName(found.Name), boneFile),
                            BoneToRoot = boneToRoot,
                        });
                    }
                }
                boneFile?.Release();
            }
            while (file.FindNext(search, out found));

            file.FindClose(search);
        }

        FileSystem? searchPath = engine.SearchPath;
        engine.SearchPath = file;

        Root = engine.CreateArchetype(PartName.FromName(name), file);

        engine.SearchPath = searchPath;

        return Root != SceneEngine.InvalidIndex;
    }

    public void Release()
    {
        foreach (BoneArchetype bone in Bones)
        {
            if (bone.Archetype != SceneEngine.InvalidIndex)
            {
                engine.ReleaseArchetype(bone.Archetype);
            }
        }

        if (Root != SceneEngine.InvalidIndex)
        {
            engine.ReleaseArchetype(Root);
        }
        Bones.Clear();
        Root = SceneEngine.InvalidIndex;
    }
}
