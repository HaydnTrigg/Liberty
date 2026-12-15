using System;
using System.Collections.Generic;
using Liberty.Graphics.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Resources;

internal sealed class Texture : IDisposable
{
    private readonly GraphicsDevice _device;
    private ID3D11Texture2D? _texture;
    private ID3D11ShaderResourceView? _view;
    private readonly Dictionary<int, byte[]> _lockCopies = [];

    private Texture(GraphicsDevice device, SurfaceFormat format, int width, int height, int levels, bool cube, DxgiFormat gpuFormat, bool decoded)
    {
        _device = device;
        Format = format;
        Width = width;
        Height = height;
        Levels = levels;
        IsCube = cube;
        GpuFormat = gpuFormat;
        IsDecoded = decoded;
    }

    private ID3D11Texture2D GpuTexture => _texture ?? throw new InvalidOperationException("The texture is disposed.");

    public SurfaceFormat Format { get; }

    public int Width { get; }

    public int Height { get; }

    public int Levels { get; }

    public bool IsCube { get; }

    public DxgiFormat GpuFormat { get; }

    public bool IsDecoded { get; }

    public ID3D11ShaderResourceView? View => _view;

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
        if (!HResult.Check(device.Device.CreateTexture2D(description, out ID3D11Texture2D? created), $"CreateTexture2D({width} x {height} {format})") || created == null)
        {
            return null;
        }
        Texture result = new(device, format, width, height, levels, cube, gpuFormat, decoded) { _texture = created };

        ShaderResourceViewDescription viewDescription = new()
        {
            Format = gpuFormat,
            ViewDimension = cube ? ShaderResourceViewDescription.TextureCube : ShaderResourceViewDescription.Texture2D,
            MostDetailedMip = 0,
            MipLevels = (uint)levels,
        };
        if (!HResult.Check(device.Device.CreateShaderResourceView(created, viewDescription, out result._view), "CreateShaderResourceView(texture)"))
        {
            result.Dispose();
            return null;
        }
        return result;
    }

    public int LevelWidth(int level) => Math.Max(1, Width >> level);

    public int LevelHeight(int level) => Math.Max(1, Height >> level);

    private int Subresource(int face, int level) => face * Levels + level;

    public void Upload(int face, int level, ReadOnlySpan<byte> pixels, int pitch)
    {
        _lockCopies.Remove(Subresource(face, level));
        WriteGpu(face, level, pixels, pitch);
    }

    private void WriteGpu(int face, int level, ReadOnlySpan<byte> pixels, int pitch)
    {
        int width = LevelWidth(level);
        int height = LevelHeight(level);
        uint subresource = (uint)Subresource(face, level);
        if (SurfaceFormats.SameBytes(Format, GpuFormat) && !IsDecoded)
        {
            _device.Context.UpdateSubresource(GpuTexture, subresource, pixels, (uint)pitch);
            return;
        }

        byte[] expanded = new byte[width * height * 4];
        if (IsDecoded)
        {
            BlockDecoder.Decode(Format, pixels, width, height, expanded);
        }
        else
        {
            PixelConversion.Convert(expanded, width, height, width * 4, SurfaceFormats.Layout(SurfaceFormat.A8R8G8B8),
                pixels, width, height, pitch, SurfaceFormats.Layout(Format), default, default);
        }
        _device.Context.UpdateSubresource<byte>(GpuTexture, subresource, expanded, (uint)width * 4);
    }

    public byte[]? Lock(int face, int level, out int pitch)
    {
        pitch = SurfaceFormats.RowBytes(Format, LevelWidth(level));
        if (IsDecoded || Format == SurfaceFormat.P8)
        {
            Log.Once(LogSeverity.Warning, $"Texture lock {Format}", $"Liberty.Graphics: a {Format} texture cannot be locked");
            return null;
        }
        int subresource = Subresource(face, level);
        if (!_lockCopies.TryGetValue(subresource, out byte[]? copy))
        {
            copy = new byte[SurfaceFormats.LevelSize(Format, LevelWidth(level), LevelHeight(level))];
            ReadGpu(face, level, copy, pitch);
            _lockCopies[subresource] = copy;
        }
        return copy;
    }

    public void Unlock(int face, int level)
    {
        if (_lockCopies.TryGetValue(Subresource(face, level), out byte[]? copy))
        {
            WriteGpu(face, level, copy, SurfaceFormats.RowBytes(Format, LevelWidth(level)));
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
        if (!HResult.Check(_device.Device.CreateTexture2D(description, out ID3D11Texture2D? created), "CreateTexture2D(texture read back)") || created == null)
        {
            return;
        }
        using ID3D11Texture2D staging = created;
        _device.Context.CopySubresourceRegion(staging, 0, GpuTexture, (uint)Subresource(face, level));
        int rows = SurfaceFormats.Rows(Format, height);
        if (SurfaceFormats.SameBytes(Format, GpuFormat))
        {
            HResult.Check(_device.Context.Read(staging, 0, pitch, rows, copy), "Map(texture read back)");
            return;
        }
        byte[] pixels = new byte[width * 4 * height];
        if (HResult.Check(_device.Context.Read(staging, 0, width * 4, height, pixels), "Map(texture read back)"))
        {
            PixelConversion.Convert(copy, width, height, pitch, SurfaceFormats.Layout(Format),
                pixels, width, height, width * 4, SurfaceFormats.Layout(SurfaceFormat.A8R8G8B8), default, default);
        }
    }

    public void Dispose()
    {
        _view?.Dispose();
        _view = null;
        _texture?.Dispose();
        _texture = null;
        _lockCopies.Clear();
    }
}
