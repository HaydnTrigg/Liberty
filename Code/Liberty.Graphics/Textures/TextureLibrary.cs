using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Liberty.Files.Profile;
using Liberty.Files.Utf;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics.Textures;

public sealed class TextureLibrary
{
    public const uint InvalidId = uint.MaxValue;

    public const uint NoTexture = RenderPipeline.SpecialId;

    public const uint FrameCurrent = uint.MaxValue;

    public const uint FrameLast = uint.MaxValue - 1;

    private const uint UseLast = 1;

    private readonly RenderPipeline _pipeline;
    private readonly FormatMaps _formatMaps;
    private readonly uint[] _states = new uint[(int)TextureLibraryState.Count];
    private readonly SortedDictionary<uint, TextureObject> _textures = [];
    private readonly Dictionary<string, uint> _names = new(NameComparer.Instance);
    private readonly Dictionary<uint, uint> _crcs = [];
    private readonly Dictionary<uint, TextureReference> _references = [];
    private readonly Dictionary<uint, Library> _libraries = [];
    private uint _nextTextureId = 1;
    private uint _nextReferenceId = 1;
    private uint _nextLibraryId = 1;

    public TextureLibrary(string? profileLines, string? formatMapLines, RenderPipeline pipeline)
    {
        _pipeline = pipeline;
        _formatMaps = new FormatMaps(formatMapLines);
        ProfileSection profile = new(profileLines);
        SetState(TextureLibraryState.LodLoad, profile.GetUnsigned("TEXTURE_LOD_LOAD", 1));
        SetState(TextureLibraryState.LodLoadBias, BitConverter.SingleToUInt32Bits(profile.GetFloat("TEXTURE_LOD_LOAD_BIAS", 0)));
        SetState(TextureLibraryState.LodLoadScale, BitConverter.SingleToUInt32Bits(profile.GetFloat("TEXTURE_LOD_LOAD_SCALE", 1)));
        SetState(TextureLibraryState.LodLoadMin, profile.GetUnsigned("TEXTURE_LOD_LOAD_MIN", 0));
        SetState(TextureLibraryState.SquareDimensions, profile.GetUnsigned("TEXTURE_DIM_SQUARE", 1));
        SetState(TextureLibraryState.PowerOfTwoDimensions, profile.GetUnsigned("TEXTURE_DIM_POW2", 1));
        SetState(TextureLibraryState.LoadMode, profile.GetUnsigned("TEXTURE_LOAD_MODE", 0));
    }

    public uint GetState(TextureLibraryState state) => _states[(int)state];

    public void SetState(TextureLibraryState state, uint value) => _states[(int)state] = value;

    public void FreeLibrary(uint libraryId)
    {
        if (libraryId != 0 && _libraries.Remove(libraryId, out Library? library))
        {
            foreach (uint referenceId in library.References)
            {
                ReleaseReference(referenceId);
            }
        }
        foreach (TextureObject texture in _textures.Values.Where(texture => texture.ReferenceCount <= 0).ToList())
        {
            if (texture.PipelineTexture != NoTexture)
            {
                _pipeline.DestroyTexture(texture.PipelineTexture);
            }
            _crcs.Remove(NameCrc.Compute(texture.Name));
            _names.Remove(texture.Name);
            _textures.Remove(texture.Id);
        }
    }

    public void Update(uint libraryId, float milliseconds)
    {
        if (libraryId != 0)
        {
            return;
        }
        foreach (TextureReference reference in _references.Values)
        {
            reference.Update(milliseconds);
        }
    }

    public GraphicsResult GetTextureIdByCrc(uint crc, bool addReference, out uint id)
    {
        if (!_crcs.TryGetValue(crc, out id))
        {
            id = InvalidId;
            return GraphicsResult.Failed;
        }
        if (addReference && _textures.TryGetValue(id, out TextureObject? texture))
        {
            texture.AddReference();
        }
        return GraphicsResult.Ok;
    }

    public void ReleaseTexture(uint id)
    {
        if (!_textures.TryGetValue(id, out TextureObject? texture))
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
        _pipeline.GetTextureFormat(pipelineTexture, out format);

    public void GetTextureFormat(uint id, out PixelFormat format)
    {
        format = PixelFormat.Unknown;
        uint pipelineTexture = NoTexture;
        if (_textures.TryGetValue(id, out TextureObject? texture) && texture.Frames.Count > 0 && texture.FrameTextures.Count > 0)
        {
            pipelineTexture = texture.FrameTextures[0]?.PipelineTexture ?? NoTexture;
        }
        if (pipelineTexture == 0 || pipelineTexture == NoTexture)
        {
            return;
        }
        _pipeline.GetTextureFormat(pipelineTexture, out format);
    }

    public void GetFrameCount(uint id, out uint count)
    {
        count = 0;
        if (!_textures.TryGetValue(id, out TextureObject? texture))
        {
            return;
        }
        count = (uint)texture.Frames.Count;
    }

    public GraphicsResult AddReference(uint id, bool makeReference, out uint referenceId)
    {
        referenceId = InvalidId;
        if (!_textures.TryGetValue(id, out TextureObject? texture))
        {
            return GraphicsResult.Failed;
        }
        texture.AddReference();
        if (makeReference)
        {
            referenceId = _nextReferenceId++;
            _references[referenceId] = new TextureReference(texture) { ReferenceCount = 1 };
        }
        return GraphicsResult.Ok;
    }

    public void ReleaseReference(uint referenceId)
    {
        if (!_references.TryGetValue(referenceId, out TextureReference? reference))
        {
            return;
        }
        if (--reference.ReferenceCount == 0)
        {
            ReleaseTexture(reference.Texture, remove: true);
            _references.Remove(referenceId);
        }
    }

    public GraphicsResult GetReferenceFrame(uint referenceId, uint frame, out TextureFrame result)
    {
        result = TextureFrame.None;
        if (!_references.TryGetValue(referenceId, out TextureReference? reference))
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
        _formatMaps.Choose(source, out format) ? GraphicsResult.Ok : GraphicsResult.Failed;

    private void WithReference(uint referenceId, Action<TextureReference> action)
    {
        if (!_references.TryGetValue(referenceId, out TextureReference? reference))
        {
            return;
        }
        action(reference);
    }

    private bool TryGetFrameNumber(uint id, uint frame, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TextureObject? texture, out int number)
    {
        number = 0;
        if (!_textures.TryGetValue(id, out texture))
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
        if (_names.TryGetValue(name, out id) && _textures.TryGetValue(id, out TextureObject? texture))
        {
            if (_states[(int)TextureLibraryState.LoadMode] == UseLast)
            {
                MakeNormal(texture, pipelineTexture, name);
                built = true;
            }
        }
        else
        {
            id = _nextTextureId++;
            texture = new TextureObject(id, name);
            _textures[id] = texture;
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
            _pipeline.SetTextureName(pipelineTexture, name);
        }
        return built;
    }

    private static void MakeNormal(TextureObject texture, uint pipelineTexture, string name)
    {
        texture.PipelineTexture = pipelineTexture;
        texture.Name = name;
        texture.SetFrameIndex(0, 0);
        texture.SetFrameRectangle(0);
        texture.FramesPerSecond = 0;
        texture.SetFrameTexture(0, texture);
    }

    private void InsertName(string name, uint id)
    {
        _names.TryAdd(name, id);
        _crcs[NameCrc.Compute(name)] = id;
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
            !_names.TryGetValue(texture.Name, out uint id) || !_textures.TryGetValue(id, out TextureObject? named))
        {
            return;
        }
        if (named.PipelineTexture != NoTexture)
        {
            _pipeline.DestroyTexture(named.PipelineTexture);
        }
        _textures.Remove(id);
        _crcs.Remove(NameCrc.Compute(texture.Name));
        _names.Remove(texture.Name);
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

    private const string TextureDirectory = "Texture library";
    private const string AnimationDirectory = "Animation library";

    private static readonly string?[] s_searchDirectories = [null, TextureDirectory, AnimationDirectory];

    private const int MaxTextureSize = 2048;

    private const bool PipelineNeedsSquare = false;

    private const uint DdsImageFileFormat = 4;

    private const int DdsHeaderSize = 128;

    private const uint DdsFlagsPitch = 0x8;

    private const int FrameRecordSize = 20;

    public GraphicsResult LoadLibrary(UtfEntry directory, out uint libraryId) => LoadLibrary(directory, true, out libraryId);

    public GraphicsResult LoadTexture(UtfEntry directory, string name) => LoadTexture(directory, name, out _, false);

    public GraphicsResult LoadLibrary(Liberty.Files.FileSystems.FileSystem? files, out uint libraryId)
    {
        libraryId = InvalidId;
        return DirectoryOf(files, nameof(LoadLibrary)) is UtfEntry directory ? LoadLibrary(directory, out libraryId) : GraphicsResult.Failed;
    }

    public GraphicsResult LoadTexture(Liberty.Files.FileSystems.FileSystem? files, string? name) =>
        DirectoryOf(files, nameof(LoadTexture)) is UtfEntry directory && name != null ? LoadTexture(directory, name) : GraphicsResult.Failed;

    internal static UtfEntry? DirectoryOf(Liberty.Files.FileSystems.FileSystem? fileSystem, string call)
    {
        if (fileSystem is UtfFileSystem archive)
        {
            return archive.CurrentEntry;
        }
        Log.Warning(fileSystem == null ? $"TextureLibrary: no file system passed to {call}" : $"TextureLibrary: {call}: {fileSystem.GetFileName()} is no UTF file");
        return null;
    }

    private GraphicsResult LoadLibrary(UtfEntry directory, bool makeLibrary, out uint libraryId)
    {
        libraryId = InvalidId;
        List<uint> referenceIds = [];
        bool found = false;
        if (Directory(directory, TextureDirectory) is UtfEntry library)
        {
            foreach (UtfEntry entry in library.Archive.Children(library))
            {
                string name = entry.Name;
                if (name.StartsWith('.'))
                {
                    continue;
                }
                if (LoadTexture(library, name, out uint id, false) != GraphicsResult.Ok)
                {
                    Log.Warning($"failed to load '{name}'");
                }
                else if (AddReference(id, true, out uint referenceId) == GraphicsResult.Ok)
                {
                    referenceIds.Add(referenceId);
                }
            }
            found = true;
        }
        if (makeLibrary && found)
        {
            libraryId = _nextLibraryId++;
            _libraries[libraryId] = new Library(referenceIds);
        }
        return found ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    private GraphicsResult LoadTexture(UtfEntry directory, string path, out uint id, bool addReference)
    {
        string name = FileNamePart(path);
        id = InvalidId;
        if (_names.TryGetValue(name, out uint existing))
        {
            id = existing;
            if (addReference && _textures.TryGetValue(existing, out TextureObject? texture))
            {
                texture.AddReference();
            }
            if (_states[(int)TextureLibraryState.LoadMode] != UseLast)
            {
                return GraphicsResult.Ok;
            }
        }

        foreach (string? subdirectory in s_searchDirectories)
        {
            UtfEntry? search = subdirectory == null ? directory : Directory(directory, subdirectory);
            if (search is not UtfEntry from || directory.Archive.Find(path, from) is not UtfEntry entry)
            {
                continue;
            }
            if (!entry.IsDirectory)
            {
                Log.Warning($"load texture: file contains an old or unknown format, ignoring\n{name}");
                return GraphicsResult.Failed;
            }
            if (ReadUInt32(entry, "Texture count", out _))
            {
                return LoadAnimated(directory, entry, name, ref id, addReference);
            }
            if (ReadUInt32(entry, "Filename", out _))
            {
                Log.Once(LogSeverity.Warning, "TextureLibrary external reference", "TextureLibrary: textures of external files are not supported");
                return GraphicsResult.Failed;
            }
            return LoadNormal(entry, name, ref id, addReference);
        }
        return GraphicsResult.Failed;
    }

    private GraphicsResult LoadNormal(UtfEntry directory, string name, ref uint id, bool addReference)
    {
        GraphicsResult result = LoadDds(directory, name, out uint pipelineTexture);
        if (result == GraphicsResult.NotFound)
        {
            if (Directory(directory, "MIP0") != null || ReadUInt32(directory, "Image X size", out _))
            {
                Log.Warning($"TextureLibrary: '{name}' is in a format older than Freelancer's, which is not supported");
                return GraphicsResult.Failed;
            }
            uint levels = TargaLevelCount(directory);
            if (levels != 0)
            {
                return LoadTarga(directory, name, levels, ref id, addReference);
            }
            result = LoadCube(directory, out pipelineTexture);
            if (result == GraphicsResult.NotFound)
            {
                Log.Warning($"load texture: file contains an old or unknown format, ignoring\n{name}");
            }
        }
        if (result != GraphicsResult.Ok)
        {
            return GraphicsResult.Failed;
        }
        if (!BuildNormalTexture(pipelineTexture, name, out id, addReference))
        {
            _pipeline.DestroyTexture(pipelineTexture);
        }
        return GraphicsResult.Ok;
    }

    private GraphicsResult LoadAnimated(UtfEntry parent, UtfEntry animation, string name, ref uint id, bool addReference)
    {
        if (!ReadUInt32(animation, "Texture count", out uint count))
        {
            return GraphicsResult.Failed;
        }
        uint[] children = new uint[count];
        for (uint index = 0; index < count; index++)
        {
            if (LoadTexture(parent, $"{name}_{index}", out children[index], true) != GraphicsResult.Ok)
            {
                for (uint loaded = 0; loaded < index; loaded++)
                {
                    if (_textures.TryGetValue(children[loaded], out TextureObject? child))
                    {
                        ReleaseTexture(child, remove: true);
                    }
                }
                return GraphicsResult.Failed;
            }
        }

        float framesPerSecond = ReadSingle(animation, "FPS", out float rate) ? rate : 24;
        if (!ReadUInt32(animation, "Frame count", out uint frameCount))
        {
            return GraphicsResult.Failed;
        }
        long rectanglesSize = (long)frameCount * FrameRecordSize;
        if (File(animation, "Frame rects") is not UtfEntry rectanglesFile || rectanglesFile.Size < rectanglesSize)
        {
            return GraphicsResult.Failed;
        }
        byte[] rectangles = new byte[rectanglesSize];
        if (rectanglesFile.Archive.Read(rectanglesFile, rectangles, 0) != rectangles.Length)
        {
            return GraphicsResult.Failed;
        }

        id = _nextTextureId++;
        TextureObject texture = new(id, name);
        _textures[id] = texture;
        for (int frame = 0; frame < frameCount; frame++)
        {
            ReadOnlySpan<byte> record = rectangles.AsSpan(frame * FrameRecordSize, FrameRecordSize);
            texture.Frames.Add(new FrameRecord
            {
                TextureIndex = BinaryPrimitives.ReadUInt32LittleEndian(record),
                U0 = BinaryPrimitives.ReadSingleLittleEndian(record[4..]),
                V0 = BinaryPrimitives.ReadSingleLittleEndian(record[8..]),
                U1 = BinaryPrimitives.ReadSingleLittleEndian(record[12..]),
                V1 = BinaryPrimitives.ReadSingleLittleEndian(record[16..]),
            });
        }
        texture.FramesPerSecond = framesPerSecond;
        for (int index = 0; index < count; index++)
        {
            if (_textures.TryGetValue(children[index], out TextureObject? child))
            {
                texture.SetFrameTexture(index, child);
                ReleaseTexture(child, remove: false);
            }
            else
            {
                texture.FrameTextures.Add(null);
            }
        }
        InsertName(name, id);
        if (addReference)
        {
            texture.AddReference();
        }
        return GraphicsResult.Ok;
    }

    private GraphicsResult LoadDds(UtfEntry directory, string name, out uint pipelineTexture)
    {
        pipelineTexture = NoTexture;
        if (File(directory, "MIPS") is not UtfEntry mips)
        {
            return GraphicsResult.NotFound;
        }
        byte[]? file = Rent(mips, out int size);
        if (file == null)
        {
            return GraphicsResult.FileError;
        }
        try
        {
            return LoadDdsLevels(name, file, size, out pipelineTexture);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(file);
        }
    }

    private GraphicsResult LoadDdsLevels(string name, byte[] file, int size, out uint pipelineTexture)
    {
        pipelineTexture = NoTexture;
        ReadOnlySpan<byte> bytes = file.AsSpan(0, size);
        if (_pipeline is not RenderPipeline renderPipeline || !renderPipeline.IsStarted ||
            RenderPipeline.GetDdsInfo(bytes, out DdsInfo info) != GraphicsResult.Ok || info.ImageFileFormat != DdsImageFileFormat)
        {
            Log.Warning($"LoadDdsLevels: {name}: couldnt load dds info!");
            return GraphicsResult.Failed;
        }

        uint flags = BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]);
        uint fileHeight = BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]);
        uint fileWidth = BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..]);
        uint pitch = BinaryPrimitives.ReadUInt32LittleEndian(bytes[20..]);
        uint fourCC = BinaryPrimitives.ReadUInt32LittleEndian(bytes[84..]);
        uint bitCount = BinaryPrimitives.ReadUInt32LittleEndian(bytes[88..]);
        PixelFormat source = PixelFormatOf((SurfaceFormat)info.Format);

        bool compressed = (flags & DdsFlagsPitch) == 0;
        uint levelSize = compressed ? pitch : fileHeight * pitch;
        uint minimumSize = 1;
        if (compressed)
        {
            minimumSize = (uint)SurfaceFormats.BlockSize((SurfaceFormat)fourCC);
            if (minimumSize == 0)
            {
                Log.Warning($"LoadDdsLevels: {name}: unknown dds format!");
                return GraphicsResult.Failed;
            }
        }

        uint width = info.Width;
        uint height = info.Height;
        uint skip = 0;
        uint levels = 1;
        if (_states[(int)TextureLibraryState.LodLoad] != 0)
        {
            skip = LodLoadSkip(ref width, ref height);
            if (info.MipLevels <= skip)
            {
                return GraphicsResult.Failed;
            }
            levels = info.MipLevels - skip;
        }
        MassageDimensions(width, height, out uint textureWidth, out uint textureHeight);
        _formatMaps.Choose(source, out PixelFormat format);
        if (renderPipeline.CreateTexture((int)textureWidth, (int)textureHeight, format, (int)levels, out uint texture) != GraphicsResult.Ok)
        {
            Log.Warning($"LoadDdsLevels: {name}: failed to create texture!");
            return GraphicsResult.Failed;
        }

        long offset = DdsHeaderSize;
        uint levelWidth = fileWidth;
        uint levelHeight = fileHeight;
        void Next()
        {
            offset += levelSize;
            levelSize = Math.Max(levelSize >> 2, minimumSize);
            levelWidth = Math.Max(levelWidth >> 1, 1u);
            levelHeight = Math.Max(levelHeight >> 1, 1u);
        }

        for (uint level = 0; level < skip; level++)
        {
            Next();
        }
        for (uint level = 0; level < levels; level++)
        {
            uint stride = compressed ? ((levelWidth + 3) >> 2 == 0 ? 0 : levelSize / ((levelWidth + 3) >> 2)) : levelWidth * (bitCount >> 3);
            long needed = compressed ? Math.Max(levelSize, SurfaceFormats.LevelSize((SurfaceFormat)fourCC, (int)levelWidth, (int)levelHeight)) :
                (long)stride * levelHeight;
            ReadOnlySpan<byte> levelBytes = offset <= size ? bytes[(int)offset..] : [];
            byte[]? padded = null;
            if (levelBytes.Length < needed)
            {
                Log.Once(LogSeverity.Warning, $"TextureLibrary short {name}", $"TextureLibrary: '{name}' has fewer bytes than its levels need");
                padded = new byte[needed];
                levelBytes.CopyTo(padded);
                levelBytes = padded;
            }
            GraphicsResult result = renderPipeline.SetTextureLevel(texture, level, (int)levelWidth, (int)levelHeight, (int)stride, source, levelBytes, default,
                default);
            if (result != GraphicsResult.Ok)
            {
                Log.Warning($"LoadDdsLevels: {name}: dx couldnt load mip {skip + level} !");
                renderPipeline.DestroyTexture(texture);
                return GraphicsResult.Failed;
            }
            Next();
        }
        pipelineTexture = texture;
        return GraphicsResult.Ok;
    }

    private GraphicsResult LoadTarga(UtfEntry directory, string name, uint levelCount, ref uint id, bool addReference)
    {
        RenderPipeline? renderPipeline = _pipeline;
        uint pipelineTexture = NoTexture;
        uint width = 0;
        uint height = 0;
        uint set = 0;
        for (uint read = 0; set == 0 || read < levelCount; read++)
        {
            if (File(directory, $"MIP{set}") is not UtfEntry level)
            {
                if (set == 0)
                {
                    return GraphicsResult.Failed;
                }
                continue;
            }
            byte[]? file = Rent(level, out int size);
            if (file == null)
            {
                return GraphicsResult.Failed;
            }
            try
            {
                ReadOnlySpan<byte> bytes = file.AsSpan(0, size);
                Targa.Header header = new(bytes);
                if (!header.IsValid)
                {
                    if (set == 0)
                    {
                        return GraphicsResult.Failed;
                    }
                }
                else
                {
                    if (set == 0)
                    {
                        width = (uint)header.Width;
                        height = (uint)header.Height;
                        uint smallest = _states[(int)TextureLibraryState.LodLoadMin];
                        if (width > smallest && height > smallest)
                        {
                            float bias = BitConverter.UInt32BitsToSingle(_states[(int)TextureLibraryState.LodLoadBias]);
                            float scale = BitConverter.UInt32BitsToSingle(_states[(int)TextureLibraryState.LodLoadScale]);
                            uint start = levelCount - Math.Min((uint)(scale * levelCount + bias + 0.5f), levelCount);
                            read = Math.Min(levelCount - 1, start);
                            width >>= (int)read;
                            height >>= (int)read;
                        }
                    }
                    if (width <= MaxTextureSize && height <= MaxTextureSize)
                    {
                        Targa.Image image = Targa.Decode(bytes, header, (int)width, (int)height);
                        if (set == 0)
                        {
                            _formatMaps.Choose(image.Format, out PixelFormat format);
                            MassageDimensions(width, height, out uint textureWidth, out uint textureHeight);
                            if (renderPipeline == null ||
                                renderPipeline.CreateTexture((int)textureWidth, (int)textureHeight, format, (int)(levelCount - read), out pipelineTexture) != GraphicsResult.Ok)
                            {
                                return GraphicsResult.Failed;
                            }
                        }
                        renderPipeline!.SetTextureLevel(pipelineTexture, set, (int)width, (int)height, image.Stride, image.Format, image.Pixels, default,
                            image.Palette);
                        set++;
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(file);
            }
            width >>= 1;
            height >>= 1;
        }

        if (!BuildNormalTexture(pipelineTexture, name, out id, addReference))
        {
            renderPipeline?.DestroyTexture(pipelineTexture);
        }
        return GraphicsResult.Ok;
    }

    private GraphicsResult LoadCube(UtfEntry directory, out uint pipelineTexture)
    {
        pipelineTexture = NoTexture;
        if (_pipeline is not RenderPipeline renderPipeline || !renderPipeline.IsStarted)
        {
            return GraphicsResult.Failed;
        }
        if (File(directory, "CUBE") is not UtfEntry cube)
        {
            return GraphicsResult.NotFound;
        }
        byte[]? file = Rent(cube, out int size);
        if (file == null)
        {
            Log.Warning("LoadCube: could not read the CUBE");
            return GraphicsResult.FileError;
        }
        GraphicsResult result;
        try
        {
            result = renderPipeline.LoadDds(file.AsSpan(0, size), cube: true, null, out pipelineTexture);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(file);
        }
        if (result != GraphicsResult.Ok)
        {
            Log.Warning("LoadCube: CUBE could not be loaded");
        }
        return result == GraphicsResult.NotImplemented ? GraphicsResult.NotFound : result;
    }

    private uint TargaLevelCount(UtfEntry directory)
    {
        uint count = 0;
        foreach (UtfEntry entry in directory.Archive.Children(directory))
        {
            string name = entry.Name;
            if (name.Length >= 3 && name.AsSpan(0, 3).Equals("MIP", StringComparison.OrdinalIgnoreCase))
            {
                count++;
            }
        }
        return count != 0 && _states[(int)TextureLibraryState.LodLoad] == 0 ? 1 : count;
    }

    private uint LodLoadSkip(ref uint width, ref uint height)
    {
        uint skip = 0;
        uint largest = _states[(int)TextureLibraryState.LodLoadMin];
        if (largest != 0)
        {
            while (width > largest || height > largest)
            {
                width >>= 1;
                height >>= 1;
                skip++;
            }
        }
        return skip;
    }

    private void MassageDimensions(uint width, uint height, out uint textureWidth, out uint textureHeight)
    {
        textureWidth = width;
        textureHeight = height;
        if (width == 0 || height == 0)
        {
            return;
        }
        if (_states[(int)TextureLibraryState.PowerOfTwoDimensions] is 1 or 2)
        {
            textureWidth = BitOperations.RoundUpToPowerOf2(textureWidth);
            textureHeight = BitOperations.RoundUpToPowerOf2(textureHeight);
        }
        uint square = _states[(int)TextureLibraryState.SquareDimensions];
        if (square == 2 || (square == 1 && textureWidth != textureHeight && PipelineNeedsSquare))
        {
            textureWidth = textureHeight = Math.Max(textureWidth, textureHeight);
        }
    }

    private static PixelFormat PixelFormatOf(SurfaceFormat format)
    {
        for (PixelFormat pixelFormat = PixelFormat.Unknown; pixelFormat <= PixelFormat.DaA8; pixelFormat++)
        {
            if (pixelFormat != PixelFormat.MaxUncompressed && SurfaceFormats.FromPixelFormat(pixelFormat) == format)
            {
                return pixelFormat;
            }
        }
        return PixelFormat.Unknown;
    }

    private static string FileNamePart(string path)
    {
        string withoutDrive = path.Length >= 2 && path[1] == ':' ? path[2..] : path;
        return withoutDrive[(withoutDrive.LastIndexOfAny(['\\', '/']) + 1)..];
    }

    private static UtfEntry? Directory(UtfEntry directory, string name) =>
        directory.Archive.Find(name, directory) is UtfEntry entry && entry.IsDirectory ? entry : null;

    private static UtfEntry? File(UtfEntry directory, string name) =>
        directory.Archive.Find(name, directory) is UtfEntry entry && !entry.IsDirectory ? entry : null;

    private static bool ReadUInt32(UtfEntry directory, string name, out uint value)
    {
        byte[] bytes = new byte[4];
        value = 0;
        if (File(directory, name) is not UtfEntry file || file.Size < 4 || file.Archive.Read(file, bytes, 0) != 4)
        {
            return false;
        }
        value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        return true;
    }

    private static bool ReadSingle(UtfEntry directory, string name, out float value)
    {
        bool read = ReadUInt32(directory, name, out uint bits);
        value = BitConverter.UInt32BitsToSingle(bits);
        return read;
    }

    private static byte[]? Rent(UtfEntry file, out int size)
    {
        size = (int)file.Size;
        byte[] buffer = ArrayPool<byte>.Shared.Rent(Math.Max(size, 1));
        if (file.Archive.Read(file, buffer.AsSpan(0, size), 0) != size)
        {
            ArrayPool<byte>.Shared.Return(buffer);
            return null;
        }
        return buffer;
    }
}
