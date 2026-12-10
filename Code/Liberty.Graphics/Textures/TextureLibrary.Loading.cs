using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using Liberty.Files.Utf;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics.Textures;

public sealed partial class TextureLibrary
{
    private const string TextureDirectory = "Texture library";
    private const string AnimationDirectory = "Animation library";

    private static readonly string?[] SearchDirectories = [null, TextureDirectory, AnimationDirectory];

    private const int MaxTextureSize = 2048;
    private const bool PipelineNeedsSquare = false;

    private const uint DdsImageFileFormat = 4;
    private const int DdsHeaderSize = 128;
    private const uint DdsFlagsPitch = 0x8;

    private const int FrameRecordSize = 20;

    public GraphicsResult LoadLibrary(UtfEntry directory, out uint libraryId) => LoadLibrary(directory, true, out libraryId);

    public GraphicsResult LoadLibrary(UtfEntry directory) => LoadLibrary(directory, false, out _);

    public GraphicsResult LoadTexture(UtfEntry directory, string name) => LoadTexture(directory, name, out _, false);

    public GraphicsResult LoadLibrary(Liberty.Files.FileSystems.FileSystem? files, out uint libraryId)
    {
        libraryId = InvalidId;
        return DirectoryOf(files, "load_library") is UtfEntry directory ? LoadLibrary(directory, out libraryId) : GraphicsResult.Failed;
    }

    public GraphicsResult LoadTexture(Liberty.Files.FileSystems.FileSystem? files, string? name) =>
        DirectoryOf(files, "load_texture") is UtfEntry directory && name != null ? LoadTexture(directory, name) : GraphicsResult.Failed;

    internal static UtfEntry? DirectoryOf(Liberty.Files.FileSystems.FileSystem? fileSystem, string call)
    {
        if (fileSystem is UtfFileSystem archive)
        {
            return archive.CurrentEntry;
        }
        Log.Warning(fileSystem == null ? $"IFileSystem argument is NULL in {call}" : $"TextureLibrary: {call}: {fileSystem.GetFileName()} is no UTF file");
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
            libraryId = nextLibraryId++;
            libraries[libraryId] = new Library(referenceIds);
        }
        return found ? GraphicsResult.Ok : GraphicsResult.Failed;
    }

    private GraphicsResult LoadTexture(UtfEntry directory, string path, out uint id, bool addReference)
    {
        string name = FileNamePart(path);
        id = InvalidId;
        if (names.TryGetValue(name, out uint existing))
        {
            id = existing;
            if (addReference && textures.TryGetValue(existing, out TextureObject? texture))
            {
                texture.AddReference();
            }
            if (states[(int)TextureLibraryState.LoadMode] != UseLast)
            {
                return GraphicsResult.Ok;
            }
        }

        foreach (string? subdirectory in SearchDirectories)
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
            pipeline.DestroyTexture(pipelineTexture);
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
                    if (textures.TryGetValue(children[loaded], out TextureObject? child))
                    {
                        ReleaseTexture(child, remove: true);
                    }
                }
                return GraphicsResult.Failed;
            }
        }

        float framesPerSecond = ReadSingle(animation, "FPS", out float fps) ? fps : 24;
        if (!ReadUInt32(animation, "Frame count", out uint frameCount))
        {
            return GraphicsResult.Failed;
        }
        long rectsSize = (long)frameCount * FrameRecordSize;
        if (File(animation, "Frame rects") is not UtfEntry rectsFile || rectsFile.Size < rectsSize)
        {
            return GraphicsResult.Failed;
        }
        byte[] rects = new byte[rectsSize];
        if (rectsFile.Archive.Read(rectsFile, rects, 0) != rects.Length)
        {
            return GraphicsResult.Failed;
        }

        id = nextTextureId++;
        TextureObject texture = new(id, name);
        textures[id] = texture;
        for (int frame = 0; frame < frameCount; frame++)
        {
            ReadOnlySpan<byte> record = rects.AsSpan(frame * FrameRecordSize, FrameRecordSize);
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
            if (textures.TryGetValue(children[index], out TextureObject? child))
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

    private unsafe GraphicsResult LoadDdsLevels(string name, byte[] file, int size, out uint pipelineTexture)
    {
        pipelineTexture = NoTexture;
        ReadOnlySpan<byte> bytes = file.AsSpan(0, size);
        if (pipeline is not RenderPipeline renderPipeline || !renderPipeline.IsStarted ||
            RenderPipeline.GetDdsInfo(bytes, out DdsInfo info) != GraphicsResult.Ok || info.ImageFileFormat != DdsImageFileFormat)
        {
            Log.Warning($"load_dds_mips: {name}: couldnt load dds info!");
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
                Log.Warning($"load_dds_mips: {name}: unknown dds format!");
                return GraphicsResult.Failed;
            }
        }

        uint width = info.Width;
        uint height = info.Height;
        uint skip = 0;
        uint levels = 1;
        if (states[(int)TextureLibraryState.LodLoad] != 0)
        {
            skip = LodLoadSkip(ref width, ref height);
            if (info.MipLevels <= skip)
            {
                return GraphicsResult.Failed;
            }
            levels = info.MipLevels - skip;
        }
        MassageDimensions(width, height, out uint textureWidth, out uint textureHeight);
        formatMaps.Choose(source, out PixelFormat format);
        if (renderPipeline.CreateTexture((int)textureWidth, (int)textureHeight, format, (int)levels, out uint texture) != GraphicsResult.Ok)
        {
            Log.Warning($"load_dds_mips: {name}: failed to create texture!");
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
            ReadOnlySpan<byte> data = offset <= size ? bytes[(int)offset..] : [];
            byte[]? padded = null;
            if (data.Length < needed)
            {
                Log.Once(LogSeverity.Warning, $"TextureLibrary short {name}", $"TextureLibrary: '{name}' has fewer bytes than its levels need");
                padded = new byte[needed];
                data.CopyTo(padded);
                data = padded;
            }
            GraphicsResult result;
            fixed (byte* pixels = data)
            {
                result = renderPipeline.SetTextureLevel(texture, level, (int)levelWidth, (int)levelHeight, (int)stride, source, pixels, null, null);
            }
            if (result != GraphicsResult.Ok)
            {
                Log.Warning($"load_dds_mips: {name}: dx couldnt load mip {skip + level} !");
                renderPipeline.DestroyTexture(texture);
                return GraphicsResult.Failed;
            }
            Next();
        }
        pipelineTexture = texture;
        return GraphicsResult.Ok;
    }

    private unsafe GraphicsResult LoadTarga(UtfEntry directory, string name, uint levelCount, ref uint id, bool addReference)
    {
        RenderPipeline? renderPipeline = pipeline;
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
                        uint smallest = states[(int)TextureLibraryState.LodLoadMin];
                        if (width > smallest && height > smallest)
                        {
                            float bias = BitConverter.UInt32BitsToSingle(states[(int)TextureLibraryState.LodLoadBias]);
                            float scale = BitConverter.UInt32BitsToSingle(states[(int)TextureLibraryState.LodLoadScale]);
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
                            formatMaps.Choose(image.Format, out PixelFormat format);
                            MassageDimensions(width, height, out uint textureWidth, out uint textureHeight);
                            if (renderPipeline == null ||
                                renderPipeline.CreateTexture((int)textureWidth, (int)textureHeight, format, (int)(levelCount - read), out pipelineTexture) != GraphicsResult.Ok)
                            {
                                return GraphicsResult.Failed;
                            }
                        }
                        fixed (byte* pixels = image.Pixels)
                        fixed (byte* palette = image.Palette)
                        {
                            renderPipeline!.SetTextureLevel(pipelineTexture, set, (int)width, (int)height, image.Stride, image.Format, pixels, null, palette);
                        }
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
        if (pipeline is not RenderPipeline renderPipeline || !renderPipeline.IsStarted)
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
            Log.Warning("load_dds: couldnt create file mapping CUBE");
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
            Log.Warning("load_dds: CUBE could not be loaded");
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
        return count != 0 && states[(int)TextureLibraryState.LodLoad] == 0 ? 1 : count;
    }

    private uint LodLoadSkip(ref uint width, ref uint height)
    {
        uint skip = 0;
        uint largest = states[(int)TextureLibraryState.LodLoadMin];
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
        if (states[(int)TextureLibraryState.DimPow2] is 1 or 2)
        {
            textureWidth = BitOperations.RoundUpToPowerOf2(textureWidth);
            textureHeight = BitOperations.RoundUpToPowerOf2(textureHeight);
        }
        uint square = states[(int)TextureLibraryState.DimSquare];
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
        string rest = path.Length >= 2 && path[1] == ':' ? path[2..] : path;
        return rest[(rest.LastIndexOfAny(['\\', '/']) + 1)..];
    }

    private static UtfEntry? Directory(UtfEntry directory, string name) =>
        directory.Archive.Find(name, directory) is UtfEntry entry && entry.IsDirectory ? entry : null;

    private static UtfEntry? File(UtfEntry directory, string name) =>
        directory.Archive.Find(name, directory) is UtfEntry entry && !entry.IsDirectory ? entry : null;

    private static bool ReadUInt32(UtfEntry directory, string name, out uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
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
