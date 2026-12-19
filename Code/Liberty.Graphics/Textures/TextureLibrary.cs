using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Liberty.Files.Profile;
using Liberty.Files.Text;
using Liberty.Files.Utf;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics.Textures;

public sealed class TextureLibrary
{
    private const uint UseLast = 1;

    private readonly RenderPipeline _pipeline;
    private readonly FormatMaps _formatMaps;
    private readonly bool _lodLoad;
    private readonly float _lodLoadBias;
    private readonly float _lodLoadScale;
    private readonly bool _powerOfTwo;
    private readonly bool _alwaysSquare;
    private readonly bool _useLast;
    private readonly List<TextureObject> _textures = [];
    private readonly Dictionary<string, TextureObject> _names = new(AsciiLowerCaseComparer.Instance);
    private readonly Dictionary<uint, TextureObject> _crcs = [];
    private readonly HashSet<TextureReference> _references = [];
    private readonly HashSet<TextureReference> _animatedReferences = [];
    private readonly HashSet<TextureSet> _libraries = [];

    public TextureLibrary(ProfileSection profile, ProfileSection formatMaps, RenderPipeline pipeline)
    {
        _pipeline = pipeline;
        _formatMaps = new FormatMaps(formatMaps);
        _lodLoad = profile.GetBool("TEXTURE_LOD_LOAD", true);
        _lodLoadBias = profile.GetFloat("TEXTURE_LOD_LOAD_BIAS", 0);
        _lodLoadScale = profile.GetFloat("TEXTURE_LOD_LOAD_SCALE", 1);
        LodLoadMin = profile.GetUnsigned("TEXTURE_LOD_LOAD_MIN", 0);
        _alwaysSquare = profile.GetUnsigned("TEXTURE_DIM_SQUARE", SquareWhenNeeded) == AlwaysSquare;
        _powerOfTwo = profile.GetUnsigned("TEXTURE_DIM_POW2", 1) is 1 or 2;
        _useLast = profile.GetUnsigned("TEXTURE_LOAD_MODE", 0) == UseLast;
    }

    public uint LodLoadMin { get; set; }

    internal void Release(TextureSet library)
    {
        if (_libraries.Remove(library))
        {
            foreach (TextureReference reference in library.References)
            {
                Release(reference);
            }
        }
        foreach (TextureObject texture in _textures.Where(texture => texture.ReferenceCount <= 0))
        {
            texture.PipelineTexture.Dispose();
            _crcs.Remove(DacomCrc.Compute(texture.Name));
            _names.Remove(texture.Name);
            texture.Loaded = false;
        }
        _textures.RemoveAll(texture => !texture.Loaded);
    }

    public void Update(float milliseconds)
    {
        foreach (TextureReference reference in _animatedReferences)
        {
            reference.Update(milliseconds);
        }
    }

    public TextureLease Acquire(uint crc) => _crcs.TryGetValue(crc, out TextureObject? found) ? Acquire(found) : TextureLease.None;

    public TextureLease Acquire(TextureObject texture)
    {
        if (!texture.Loaded)
        {
            return new TextureLease(null, texture);
        }
        texture.AddReference();
        return new TextureLease(this, texture);
    }

    public TextureReference CreateReference(uint crc) => _crcs.TryGetValue(crc, out TextureObject? found) ? CreateReference(found) : TextureReference.None;

    private TextureReference CreateReference(TextureObject texture)
    {
        if (!texture.Loaded)
        {
            return TextureReference.None;
        }
        texture.AddReference();
        TextureReference reference = new(this, texture);
        _references.Add(reference);
        if (texture.Frames.Count > 1)
        {
            _animatedReferences.Add(reference);
        }
        return reference;
    }

    internal void Release(TextureObject texture)
    {
        if (texture.Loaded)
        {
            ReleaseTexture(texture, remove: true);
        }
    }

    internal void Release(TextureReference reference)
    {
        if (_references.Remove(reference))
        {
            ReleaseTexture(reference.Texture, remove: true);
            _animatedReferences.Remove(reference);
        }
    }

    public bool ChooseFormat(PixelFormat source, out PixelFormat format) => _formatMaps.Choose(source, out format);

    private TextureObject Add(string name)
    {
        TextureObject texture = new(name) { Loaded = true };
        _textures.Add(texture);
        return texture;
    }

    private bool BuildNormalTexture(PipelineTexture pipelineTexture, string name, out TextureObject texture, bool addReference)
    {
        bool built = false;
        if (_names.TryGetValue(name, out TextureObject? named) && named.Loaded)
        {
            texture = named;
            if (_useLast)
            {
                MakeNormal(texture, pipelineTexture, name);
                built = true;
            }
        }
        else
        {
            texture = Add(name);
            MakeNormal(texture, pipelineTexture, name);
            InsertName(name, texture);
            built = true;
        }
        if (addReference)
        {
            texture.AddReference();
        }
        if (built && pipelineTexture != PipelineTexture.None)
        {
            _pipeline.SetTextureName(pipelineTexture, name);
        }
        return built;
    }

    private static void MakeNormal(TextureObject texture, PipelineTexture pipelineTexture, string name)
    {
        texture.PipelineTexture = pipelineTexture;
        texture.Name = name;
        texture.SetFrameIndex(0, 0);
        texture.SetFrameRectangle(0);
        texture.FramesPerSecond = 0;
        texture.SetFrameTexture(0, texture);
    }

    private void InsertName(string name, TextureObject texture)
    {
        _names.TryAdd(name, texture);
        _crcs[DacomCrc.Compute(name)] = texture;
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
        if (texture.ReferenceCount > 0 || !remove || !_names.TryGetValue(texture.Name, out TextureObject? named) || !named.Loaded)
        {
            return;
        }
        named.PipelineTexture.Dispose();
        named.Loaded = false;
        _textures.Remove(named);
        _crcs.Remove(DacomCrc.Compute(texture.Name));
        _names.Remove(texture.Name);
    }

    private const string TextureDirectory = "Texture library";
    private const string AnimationDirectory = "Animation library";

    private static readonly string?[] s_searchDirectories = [null, TextureDirectory, AnimationDirectory];

    private const int MaxTextureSize = 2048;

    private const uint SquareWhenNeeded = 1;

    private const uint AlwaysSquare = 2;

    private const int FrameRecordSize = 20;

    public TextureSet LoadLibrary(UtfEntry? directory) => Required(directory, nameof(LoadLibrary)) is UtfEntry found ? LoadLibrary(found) : TextureSet.None;

    public bool LoadTexture(UtfEntry? directory, string? name) =>
        Required(directory, nameof(LoadTexture)) is UtfEntry found && name != null && LoadTexture(found, name, out _, false);

    private static UtfEntry? Required(UtfEntry? directory, string call)
    {
        if (directory == null)
        {
            Log.Warning($"TextureLibrary: no UTF file passed to {call}");
        }
        return directory;
    }

    private TextureSet LoadLibrary(UtfEntry directory)
    {
        if (directory.Directory(TextureDirectory) is not UtfEntry library)
        {
            return TextureSet.None;
        }
        List<TextureReference> references = [];
        foreach (UtfEntry entry in library.Children)
        {
            string name = entry.Name;
            if (name.StartsWith('.'))
            {
                continue;
            }
            if (!LoadTexture(library, name, out TextureObject texture, false))
            {
                Log.Warning($"failed to load '{name}'");
            }
            else if (CreateReference(texture) is { } reference && reference != TextureReference.None)
            {
                references.Add(reference);
            }
        }
        TextureSet loaded = new(this, references);
        _libraries.Add(loaded);
        return loaded;
    }

    private bool LoadTexture(UtfEntry directory, string path, out TextureObject texture, bool addReference)
    {
        string name = FileNamePart(path);
        texture = TextureObject.None;
        if (_names.TryGetValue(name, out TextureObject? existing))
        {
            texture = existing;
            if (addReference && existing.Loaded)
            {
                existing.AddReference();
            }
            if (!_useLast)
            {
                return true;
            }
        }

        foreach (string? subdirectory in s_searchDirectories)
        {
            UtfEntry? search = subdirectory == null ? directory : directory.Directory(subdirectory);
            if (search is not UtfEntry from || from.Child(path) is not UtfEntry entry)
            {
                continue;
            }
            if (!entry.IsDirectory)
            {
                Log.Warning($"load texture: file contains an old or unknown format, ignoring\n{name}");
                return false;
            }
            if (ReadUInt32(entry, "Texture count", out _))
            {
                return LoadAnimated(directory, entry, name, ref texture, addReference);
            }
            if (ReadUInt32(entry, "Filename", out _))
            {
                Log.Once(LogSeverity.Warning, "TextureLibrary external reference", "TextureLibrary: textures of external files are not supported");
                return false;
            }
            return LoadNormal(entry, name, ref texture, addReference);
        }
        return false;
    }

    private bool LoadNormal(UtfEntry directory, string name, ref TextureObject texture, bool addReference)
    {
        PipelineTexture pipelineTexture;
        if (directory.File("MIPS") is UtfEntry mips)
        {
            pipelineTexture = LoadDds(mips, name);
        }
        else if (directory.Directory("MIP0") != null || ReadUInt32(directory, "Image X size", out _))
        {
            Log.Warning($"TextureLibrary: '{name}' is in a format older than Freelancer's, which is not supported");
            return false;
        }
        else if (TargaLevelCount(directory) is uint levels and not 0)
        {
            return LoadTarga(directory, name, levels, ref texture, addReference);
        }
        else if (directory.File("CUBE") is UtfEntry cube)
        {
            pipelineTexture = LoadCube(cube);
        }
        else
        {
            Log.Warning($"load texture: file contains an old or unknown format, ignoring\n{name}");
            return false;
        }
        if (pipelineTexture == PipelineTexture.None)
        {
            return false;
        }
        if (!BuildNormalTexture(pipelineTexture, name, out texture, addReference))
        {
            pipelineTexture.Dispose();
        }
        return true;
    }

    private bool LoadAnimated(UtfEntry parent, UtfEntry animation, string name, ref TextureObject animated, bool addReference)
    {
        if (!ReadUInt32(animation, "Texture count", out uint count))
        {
            return false;
        }
        TextureObject[] children = new TextureObject[count];
        for (uint index = 0; index < count; index++)
        {
            if (!LoadTexture(parent, $"{name}_{index}", out children[index], true))
            {
                for (uint loaded = 0; loaded < index; loaded++)
                {
                    if (children[loaded].Loaded)
                    {
                        ReleaseTexture(children[loaded], remove: true);
                    }
                }
                return false;
            }
        }

        float framesPerSecond = ReadSingle(animation, "FPS", out float rate) ? rate : 24;
        if (!ReadUInt32(animation, "Frame count", out uint frameCount))
        {
            return false;
        }
        long rectanglesSize = (long)frameCount * FrameRecordSize;
        if (animation.File("Frame rects") is not UtfEntry rectanglesFile || rectanglesFile.Size < rectanglesSize)
        {
            return false;
        }
        byte[] rectangles = new byte[rectanglesSize];
        if (rectanglesFile.Read(rectangles) != rectangles.Length)
        {
            return false;
        }

        TextureObject texture = Add(name);
        animated = texture;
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
            if (children[index].Loaded)
            {
                texture.SetFrameTexture(index, children[index]);
                ReleaseTexture(children[index], remove: false);
            }
            else
            {
                texture.FrameTextures.Add(null);
            }
        }
        InsertName(name, texture);
        if (addReference)
        {
            texture.AddReference();
        }
        return true;
    }

    private PipelineTexture LoadDds(UtfEntry mips, string name)
    {
        byte[]? file = Rent(mips, out int size);
        if (file == null)
        {
            return PipelineTexture.None;
        }
        try
        {
            return LoadDdsLevels(name, file, size);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(file);
        }
    }

    private PipelineTexture LoadDdsLevels(string name, byte[] file, int size)
    {
        ReadOnlySpan<byte> bytes = file.AsSpan(0, size);
        if (!Dds.TryReadHeader(bytes, out Dds.Header header))
        {
            Log.Warning($"LoadDdsLevels: {name}: couldnt load dds info!");
            return PipelineTexture.None;
        }

        PixelFormat fourCC = Dds.DxtFormat(header.FourCC);
        PixelFormat source = header.Format;
        bool compressed = header.Compressed;
        uint levelSize = compressed ? header.Pitch : header.Height * header.Pitch;
        uint minimumSize = 1;
        if (compressed)
        {
            minimumSize = (uint)fourCC.BlockSize();
            if (minimumSize == 0)
            {
                Log.Warning($"LoadDdsLevels: {name}: unknown dds format!");
                return PipelineTexture.None;
            }
        }

        uint width = header.Width;
        uint height = header.Height;
        uint skip = 0;
        uint levels = 1;
        if (_lodLoad)
        {
            skip = LodLoadSkip(ref width, ref height);
            if (header.FileLevels <= skip)
            {
                return PipelineTexture.None;
            }
            levels = header.FileLevels - skip;
        }
        MassageDimensions(width, height, out uint textureWidth, out uint textureHeight);
        _formatMaps.Choose(source, out PixelFormat format);
        PipelineTexture texture = _pipeline.CreateTexture((int)textureWidth, (int)textureHeight, format, (int)levels);
        if (texture == PipelineTexture.None)
        {
            Log.Warning($"LoadDdsLevels: {name}: failed to create texture!");
            return PipelineTexture.None;
        }

        long offset = Dds.HeaderSize;
        uint levelWidth = header.Width;
        uint levelHeight = header.Height;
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
            uint stride = compressed ? ((levelWidth + 3) >> 2 == 0 ? 0 : levelSize / ((levelWidth + 3) >> 2)) : levelWidth * (header.BitCount >> 3);
            long needed = compressed ? Math.Max(levelSize, fourCC.LevelSize((int)levelWidth, (int)levelHeight)) :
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
            if (!_pipeline.SetTextureLevel(texture, level, (int)levelWidth, (int)levelHeight, (int)stride, source, levelBytes, default, default))
            {
                Log.Warning($"LoadDdsLevels: {name}: dx couldnt load mip {skip + level} !");
                texture.Dispose();
                return PipelineTexture.None;
            }
            Next();
        }
        return texture;
    }

    private bool LoadTarga(UtfEntry directory, string name, uint levelCount, ref TextureObject texture, bool addReference)
    {
        PipelineTexture pipelineTexture = PipelineTexture.None;
        uint width = 0;
        uint height = 0;
        uint set = 0;
        for (uint read = 0; set == 0 || read < levelCount; read++)
        {
            if (directory.File($"MIP{set}") is not UtfEntry level)
            {
                if (set == 0)
                {
                    return false;
                }
                continue;
            }
            byte[]? file = Rent(level, out int size);
            if (file == null)
            {
                return false;
            }
            try
            {
                ReadOnlySpan<byte> bytes = file.AsSpan(0, size);
                Targa.Header header = new(bytes);
                if (!header.IsValid)
                {
                    if (set == 0)
                    {
                        return false;
                    }
                }
                else
                {
                    if (set == 0)
                    {
                        width = (uint)header.Width;
                        height = (uint)header.Height;
                        if (width > LodLoadMin && height > LodLoadMin)
                        {
                            uint start = levelCount - Math.Min((uint)(_lodLoadScale * levelCount + _lodLoadBias + 0.5f), levelCount);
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
                            pipelineTexture = _pipeline.CreateTexture((int)textureWidth, (int)textureHeight, format, (int)(levelCount - read));
                            if (pipelineTexture == PipelineTexture.None)
                            {
                                return false;
                            }
                        }
                        _pipeline.SetTextureLevel(pipelineTexture, set, (int)width, (int)height, image.Stride, image.Format, image.Pixels, default,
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

        if (!BuildNormalTexture(pipelineTexture, name, out texture, addReference))
        {
            pipelineTexture.Dispose();
        }
        return true;
    }

    private PipelineTexture LoadCube(UtfEntry cube)
    {
        byte[]? file = Rent(cube, out int size);
        if (file == null)
        {
            Log.Warning("LoadCube: could not read the CUBE");
            return PipelineTexture.None;
        }
        PipelineTexture loaded;
        try
        {
            loaded = _pipeline.LoadDds(file.AsSpan(0, size), cube: true, null);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(file);
        }
        if (loaded == PipelineTexture.None)
        {
            Log.Warning("LoadCube: CUBE could not be loaded");
        }
        return loaded;
    }

    private uint TargaLevelCount(UtfEntry directory)
    {
        uint count = 0;
        foreach (UtfEntry entry in directory.Children)
        {
            string name = entry.Name;
            if (name.Length >= 3 && name.AsSpan(0, 3).Equals("MIP", StringComparison.OrdinalIgnoreCase))
            {
                count++;
            }
        }
        return count != 0 && !_lodLoad ? 1 : count;
    }

    private uint LodLoadSkip(ref uint width, ref uint height)
    {
        uint skip = 0;
        if (LodLoadMin != 0)
        {
            while (width > LodLoadMin || height > LodLoadMin)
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
        if (_powerOfTwo)
        {
            textureWidth = BitOperations.RoundUpToPowerOf2(textureWidth);
            textureHeight = BitOperations.RoundUpToPowerOf2(textureHeight);
        }
        if (_alwaysSquare)
        {
            textureWidth = textureHeight = Math.Max(textureWidth, textureHeight);
        }
    }

    private static string FileNamePart(string path)
    {
        string withoutDrive = path.Length >= 2 && path[1] == ':' ? path[2..] : path;
        return withoutDrive[(withoutDrive.LastIndexOfAny(['\\', '/']) + 1)..];
    }

    private static bool ReadUInt32(UtfEntry directory, string name, out uint value)
    {
        byte[] bytes = new byte[4];
        value = 0;
        if (directory.File(name) is not UtfEntry file || file.Size < 4 || file.Read(bytes) != 4)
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
        if (file.Read(buffer.AsSpan(0, size)) != size)
        {
            ArrayPool<byte>.Shared.Return(buffer);
            return null;
        }
        return buffer;
    }
}
