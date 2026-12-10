using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Files.Profile;

namespace Liberty.Graphics.Textures;

public enum TextureLibraryState : uint
{
    LodLoad,

    LodLoadBias,

    DimSquare,

    DimPow2,

    LodLoadMin,

    LodLoadScale,

    LoadMode,

    Count,
}

public enum TexturePlayMode : uint
{
    OneTime,
    Looped,
}

public sealed partial class TextureLibrary
{
    public const uint InvalidId = uint.MaxValue;

    public const uint NoTexture = RenderPipeline.SpecialId;

    public const uint FrameCurrent = uint.MaxValue;

    public const uint FrameLast = uint.MaxValue - 1;

    private const uint UseLast = 1;

    private readonly RenderPipeline pipeline;
    private readonly FormatMaps formatMaps;
    private readonly uint[] states = new uint[(int)TextureLibraryState.Count];
    private readonly SortedDictionary<uint, TextureObject> textures = [];
    private readonly Dictionary<string, uint> names = new(NameComparer.Instance);
    private readonly Dictionary<uint, uint> crcs = [];
    private readonly Dictionary<uint, TextureReference> references = [];
    private readonly Dictionary<uint, Library> libraries = [];
    private uint nextTextureId = 1;
    private uint nextReferenceId = 1;
    private uint nextLibraryId = 1;

    public TextureLibrary(string? profileLines, string? formatMapLines, RenderPipeline pipeline)
    {
        this.pipeline = pipeline;
        formatMaps = new FormatMaps(formatMapLines);
        ProfileSection profile = new(profileLines);
        SetState(TextureLibraryState.LodLoad, profile.GetUnsigned("TEXTURE_LOD_LOAD", 1));
        SetState(TextureLibraryState.LodLoadBias, BitConverter.SingleToUInt32Bits(profile.GetFloat("TEXTURE_LOD_LOAD_BIAS", 0)));
        SetState(TextureLibraryState.LodLoadScale, BitConverter.SingleToUInt32Bits(profile.GetFloat("TEXTURE_LOD_LOAD_SCALE", 1)));
        SetState(TextureLibraryState.LodLoadMin, profile.GetUnsigned("TEXTURE_LOD_LOAD_MIN", 0));
        SetState(TextureLibraryState.DimSquare, profile.GetUnsigned("TEXTURE_DIM_SQUARE", 1));
        SetState(TextureLibraryState.DimPow2, profile.GetUnsigned("TEXTURE_DIM_POW2", 1));
        SetState(TextureLibraryState.LoadMode, profile.GetUnsigned("TEXTURE_LOAD_MODE", 0));
    }

    public uint GetState(TextureLibraryState state) => states[(int)state];

    public void SetState(TextureLibraryState state, uint value) => states[(int)state] = value;

    public void FreeLibrary(uint libraryId)
    {
        if (libraryId != 0 && libraries.Remove(libraryId, out Library? library))
        {
            foreach (uint referenceId in library.References)
            {
                ReleaseReference(referenceId);
            }
        }
        foreach (TextureObject texture in textures.Values.Where(texture => texture.ReferenceCount <= 0).ToList())
        {
            if (texture.PipelineTexture != NoTexture)
            {
                pipeline.DestroyTexture(texture.PipelineTexture);
            }
            crcs.Remove(NameCrc.Compute(texture.Name));
            names.Remove(texture.Name);
            textures.Remove(texture.Id);
        }
    }

    public void Update(uint libraryId, float milliseconds)
    {
        if (libraryId != 0)
        {
            return;
        }
        foreach (TextureReference reference in references.Values)
        {
            reference.Update(milliseconds);
        }
    }

    public GraphicsResult GetTextureIdByCrc(uint crc, bool addReference, out uint id)
    {
        if (!crcs.TryGetValue(crc, out id))
        {
            id = InvalidId;
            return GraphicsResult.Failed;
        }
        if (addReference && textures.TryGetValue(id, out TextureObject? texture))
        {
            texture.AddReference();
        }
        return GraphicsResult.Ok;
    }

    public void ReleaseTexture(uint id)
    {
        if (!textures.TryGetValue(id, out TextureObject? texture))
        {
            return;
        }
        ReleaseTexture(texture, remove: true);
    }

    public GraphicsResult GetFrame(uint id, uint frame, out TextureFrame result)
    {
        result = TextureFrame.None;
        if (!TryGetFrameNumber(id, frame, out TextureObject? texture, out int number))
        {
            return GraphicsResult.Failed;
        }
        texture.GetFrame(number, out result);
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetPipelineTextureFormat(uint pipelineTexture, out PixelFormat format) =>
        pipeline.GetTextureFormat(pipelineTexture, out format);

    public void GetTextureFormat(uint id, out PixelFormat format)
    {
        format = PixelFormat.Unknown;
        uint pipelineTexture = NoTexture;
        if (textures.TryGetValue(id, out TextureObject? texture) && texture.Frames.Count > 0 && texture.FrameTextures.Count > 0)
        {
            pipelineTexture = texture.FrameTextures[0]?.PipelineTexture ?? NoTexture;
        }
        if (pipelineTexture == 0 || pipelineTexture == NoTexture)
        {
            return;
        }
        pipeline.GetTextureFormat(pipelineTexture, out format);
    }

    public void GetFrameCount(uint id, out uint count)
    {
        count = 0;
        if (!textures.TryGetValue(id, out TextureObject? texture))
        {
            return;
        }
        count = (uint)texture.Frames.Count;
    }

    public GraphicsResult AddReference(uint id, bool makeReference, out uint referenceId)
    {
        referenceId = InvalidId;
        if (!textures.TryGetValue(id, out TextureObject? texture))
        {
            return GraphicsResult.Failed;
        }
        texture.AddReference();
        if (makeReference)
        {
            referenceId = nextReferenceId++;
            references[referenceId] = new TextureReference(texture) { ReferenceCount = 1 };
        }
        return GraphicsResult.Ok;
    }

    public void ReleaseReference(uint referenceId)
    {
        if (!references.TryGetValue(referenceId, out TextureReference? reference))
        {
            return;
        }
        if (--reference.ReferenceCount == 0)
        {
            ReleaseTexture(reference.Texture, remove: true);
            references.Remove(referenceId);
        }
    }

    public GraphicsResult GetReferenceFrame(uint referenceId, uint frame, out TextureFrame result)
    {
        result = TextureFrame.None;
        if (!references.TryGetValue(referenceId, out TextureReference? reference))
        {
            return GraphicsResult.Failed;
        }
        reference.GetFrame(frame, out result);
        return GraphicsResult.Ok;
    }

    public void SetReferencePlayMode(uint referenceId, TexturePlayMode mode) =>
        WithReference(referenceId, reference => reference.PlayMode = mode);

    public void UpdateReference(uint referenceId, float milliseconds) =>
        WithReference(referenceId, reference => reference.Update(milliseconds));

    public GraphicsResult ChooseFormat(PixelFormat source, out PixelFormat format) =>
        formatMaps.Choose(source, out format) ? GraphicsResult.Ok : GraphicsResult.Failed;

    private void WithReference(uint referenceId, Action<TextureReference> action)
    {
        if (!references.TryGetValue(referenceId, out TextureReference? reference))
        {
            return;
        }
        action(reference);
    }

    private bool TryGetFrameNumber(uint id, uint frame, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TextureObject? texture, out int number)
    {
        number = 0;
        if (!textures.TryGetValue(id, out texture))
        {
            return false;
        }
        if (frame == FrameLast)
        {
            frame = (uint)texture.Frames.Count - 1;
        }
        number = (int)frame;
        return frame < (uint)texture.Frames.Count;
    }

    private bool BuildNormalTexture(uint pipelineTexture, string name, out uint id, bool addReference)
    {
        bool built = false;
        if (names.TryGetValue(name, out id) && textures.TryGetValue(id, out TextureObject? texture))
        {
            if (states[(int)TextureLibraryState.LoadMode] == UseLast)
            {
                MakeNormal(texture, pipelineTexture, name);
                built = true;
            }
        }
        else
        {
            id = nextTextureId++;
            texture = new TextureObject(id, name);
            textures[id] = texture;
            MakeNormal(texture, pipelineTexture, name);
            InsertName(name, id);
            built = true;
        }
        if (addReference)
        {
            texture.AddReference();
        }
        if (built && pipelineTexture != NoTexture)
        {
            pipeline.SetTextureName(pipelineTexture, name);
        }
        return built;
    }

    private static void MakeNormal(TextureObject texture, uint pipelineTexture, string name)
    {
        texture.PipelineTexture = pipelineTexture;
        texture.Name = name;
        texture.SetFrameIndex(0, 0);
        texture.SetFrameRect(0);
        texture.FramesPerSecond = 0;
        texture.SetFrameTexture(0, texture);
    }

    private void InsertName(string name, uint id)
    {
        names.TryAdd(name, id);
        crcs[NameCrc.Compute(name)] = id;
    }

    private void ReleaseTexture(TextureObject? texture, bool remove)
    {
        if (texture == null)
        {
            return;
        }
        if (texture.Frames.Count > 1)
        {
            foreach (TextureObject? frameTexture in texture.FrameTextures)
            {
                ReleaseTexture(frameTexture, remove);
            }
        }
        texture.ReferenceCount--;
        if (texture.ReferenceCount > 0 || !remove ||
            !names.TryGetValue(texture.Name, out uint id) || !textures.TryGetValue(id, out TextureObject? named))
        {
            return;
        }
        if (named.PipelineTexture != NoTexture)
        {
            pipeline.DestroyTexture(named.PipelineTexture);
        }
        textures.Remove(id);
        crcs.Remove(NameCrc.Compute(texture.Name));
        names.Remove(texture.Name);
    }

    private sealed class Library(List<uint> references)
    {
        public List<uint> References { get; } = references;
    }

    private sealed class NameComparer : IEqualityComparer<string>
    {
        public static readonly NameComparer Instance = new();

        public bool Equals(string? left, string? right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return left == right;
            }
            for (int index = 0; index < left.Length; index++)
            {
                if (Lower(left[index]) != Lower(right[index]))
                {
                    return false;
                }
            }
            return true;
        }

        public int GetHashCode(string name)
        {
            HashCode hash = new();
            foreach (char character in name)
            {
                hash.Add(Lower(character));
            }
            return hash.ToHashCode();
        }

        private static char Lower(char character) => character is >= 'A' and <= 'Z' ? (char)(character + 32) : character;
    }
}
