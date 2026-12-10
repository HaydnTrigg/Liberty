using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Graphics.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Resources;

internal sealed unsafe class Texture : IDisposable
{
    private readonly GraphicsDevice device;
    private ComPtr<ID3D11Texture2D> texture;
    private ComPtr<ID3D11ShaderResourceView> view;
    private readonly Dictionary<int, byte[]> lockCopies = [];

    private Texture(GraphicsDevice device, SurfaceFormat format, int width, int height, int levels, bool cube, DxgiFormat gpuFormat, bool decoded)
    {
        this.device = device;
        Format = format;
        Width = width;
        Height = height;
        Levels = levels;
        IsCube = cube;
        GpuFormat = gpuFormat;
        IsDecoded = decoded;
    }

    public SurfaceFormat Format { get; }

    public int Width { get; }

    public int Height { get; }

    public int Levels { get; }

    public bool IsCube { get; }

    public DxgiFormat GpuFormat { get; }

    public bool IsDecoded { get; }

    public ID3D11ShaderResourceView* View => view.Pointer;

    public string? Name { get; set; }

    public static Texture? Create(GraphicsDevice device, SurfaceFormat format, int width, int height, int levels, bool cube)
    {
        if (width <= 0 || height <= 0 || format == SurfaceFormat.Unknown)
        {
            return null;
        }
        int fullChain = 1 + (int)Math.Log2(Math.Max(width, height));
        levels = levels <= 0 ? fullChain : Math.Min(levels, fullChain);

        DxgiFormat gpuFormat = SurfaceFormats.GpuFormat(format, device);
        bool decoded = false;
        if (SurfaceFormats.IsCompressed(format) && (width % 4 != 0 || height % 4 != 0))
        {
            Log.Once(LogSeverity.Notice, $"Texture decoded {width}x{height}",
                $"Liberty.Graphics: a {format} texture of {width} x {height} is held decoded (Direct3D 11's blocks need multiples of 4)");
            gpuFormat = DxgiFormat.B8G8R8A8Unorm;
            decoded = true;
        }

        Texture2DDescription description = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = (uint)levels,
            ArraySize = cube ? 6u : 1u,
            Format = gpuFormat,
            SampleDesc = new SampleDescription { Count = 1 },
            Usage = Usage.Default,
            BindFlags = BindFlags.ShaderResource,
            MiscFlags = cube ? Texture2DDescription.MiscTextureCube : 0,
        };
        ID3D11Texture2D* created = null;
        if (!HResult.Check(device.Device->CreateTexture2D(&description, null, &created), $"CreateTexture2D({width} x {height} {format})"))
        {
            return null;
        }
        Texture result = new(device, format, width, height, levels, cube, gpuFormat, decoded) { texture = new(created) };

        ShaderResourceViewDescription viewDescription = new()
        {
            Format = gpuFormat,
            ViewDimension = cube ? ShaderResourceViewDescription.TextureCube : ShaderResourceViewDescription.Texture2D,
            MostDetailedMip = 0,
            MipLevels = (uint)levels,
        };
        ID3D11ShaderResourceView* createdView = null;
        if (!HResult.Check(device.Device->CreateShaderResourceView(created, &viewDescription, &createdView), "CreateShaderResourceView(texture)"))
        {
            result.Dispose();
            return null;
        }
        result.view = new(createdView);
        return result;
    }

    public int LevelWidth(int level) => Math.Max(1, Width >> level);

    public int LevelHeight(int level) => Math.Max(1, Height >> level);

    private int Subresource(int face, int level) => face * Levels + level;

    public void Upload(int face, int level, byte* data, int pitch)
    {
        lockCopies.Remove(Subresource(face, level));
        WriteGpu(face, level, data, pitch);
    }

    private void WriteGpu(int face, int level, byte* data, int pitch)
    {
        int width = LevelWidth(level);
        int height = LevelHeight(level);
        uint subresource = (uint)Subresource(face, level);
        if (SurfaceFormats.SameBytes(Format, GpuFormat) && !IsDecoded)
        {
            device.Context->UpdateSubresource(texture.Pointer, subresource, null, data, (uint)pitch, 0);
            return;
        }

        byte[] pixels = new byte[width * height * 4];
        fixed (byte* expanded = pixels)
        {
            if (IsDecoded)
            {
                BlockDecoder.Decode(Format, data, width, height, expanded);
            }
            else
            {
                PixelConversion.Convert(expanded, width, height, width * 4, SurfaceFormats.Layout(SurfaceFormat.A8R8G8B8),
                    data, width, height, pitch, SurfaceFormats.Layout(Format), null, null);
            }
            device.Context->UpdateSubresource(texture.Pointer, subresource, null, expanded, (uint)width * 4, 0);
        }
    }

    public byte* Lock(int face, int level, out int pitch)
    {
        pitch = SurfaceFormats.RowBytes(Format, LevelWidth(level));
        if (IsDecoded || Format == SurfaceFormat.P8)
        {
            Log.Once(LogSeverity.Warning, $"Texture lock {Format}", $"Liberty.Graphics: a {Format} texture cannot be locked");
            return null;
        }
        int subresource = Subresource(face, level);
        if (!lockCopies.TryGetValue(subresource, out byte[]? copy))
        {
            copy = GC.AllocateArray<byte>(SurfaceFormats.LevelSize(Format, LevelWidth(level), LevelHeight(level)), pinned: true);
            ReadGpu(face, level, copy, pitch);
            lockCopies[subresource] = copy;
        }
        return (byte*)Marshal.UnsafeAddrOfPinnedArrayElement(copy, 0);
    }

    public void Unlock(int face, int level)
    {
        if (lockCopies.TryGetValue(Subresource(face, level), out byte[]? copy))
        {
            fixed (byte* data = copy)
            {
                WriteGpu(face, level, data, SurfaceFormats.RowBytes(Format, LevelWidth(level)));
            }
        }
    }

    private void ReadGpu(int face, int level, byte[] copy, int pitch)
    {
        int width = LevelWidth(level);
        int height = LevelHeight(level);
        Texture2DDescription description = new()
        {
            Width = (uint)width,
            Height = (uint)height,
            MipLevels = 1,
            ArraySize = 1,
            Format = GpuFormat,
            SampleDesc = new SampleDescription { Count = 1 },
            Usage = Usage.Staging,
            CpuAccessFlags = CpuAccessFlags.Read,
        };
        ID3D11Texture2D* staging = null;
        if (!HResult.Check(device.Device->CreateTexture2D(&description, null, &staging), "CreateTexture2D(texture read back)"))
        {
            return;
        }
        using ComPtr<ID3D11Texture2D> stagingPointer = new(staging);
        device.Context->CopySubresourceRegion(staging, 0, 0, 0, 0, texture.Pointer, (uint)Subresource(face, level), null);
        MappedSubresource mapped;
        if (!HResult.Check(device.Context->Map(staging, 0, MapType.Read, 0, &mapped), "Map(texture read back)"))
        {
            return;
        }
        fixed (byte* destination = copy)
        {
            int rows = SurfaceFormats.Rows(Format, height);
            if (SurfaceFormats.SameBytes(Format, GpuFormat))
            {
                for (int row = 0; row < rows; row++)
                {
                    Buffer.MemoryCopy((byte*)mapped.Data + row * mapped.RowPitch, destination + row * pitch, pitch, pitch);
                }
            }
            else
            {
                PixelConversion.Convert(destination, width, height, pitch, SurfaceFormats.Layout(Format),
                    (byte*)mapped.Data, width, height, (int)mapped.RowPitch, SurfaceFormats.Layout(SurfaceFormat.A8R8G8B8), null, null);
            }
        }
        device.Context->Unmap(staging, 0);
    }

    public void Dispose()
    {
        view.Dispose();
        texture.Dispose();
        lockCopies.Clear();
    }
}
