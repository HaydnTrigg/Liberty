using System;
using Liberty.Graphics.Interop;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Resources;

internal sealed class Texture : IDisposable
{
    private readonly GraphicsDevice _device;
    private ID3D11Texture2D? _texture;
    private ID3D11ShaderResourceView? _view;

    private Texture(GraphicsDevice device, PixelFormat format, int width, int height, int levels, bool cube, DxgiFormat gpuFormat, bool decoded)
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

    public PixelFormat Format { get; }

    public int Width { get; }

    public int Height { get; }

    public int Levels { get; }

    public bool IsCube { get; }

    public DxgiFormat GpuFormat { get; }

    public bool IsDecoded { get; }

    public ID3D11ShaderResourceView? View => _view;

    public static Texture? Create(GraphicsDevice device, PixelFormat format, int width, int height, int levels, bool cube)
    {
        if (width <= 0 || height <= 0 || format == PixelFormat.Unknown)
        {
            return null;
        }
        int fullChain = 1 + (int)Math.Log2(Math.Max(width, height));
        levels = levels <= 0 ? fullChain : Math.Min(levels, fullChain);

        DxgiFormat gpuFormat = format.GpuFormat(device);
        bool decoded = false;
        if (format.IsCompressed() && (width % 4 != 0 || height % 4 != 0))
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

    public bool TrySubsurface(uint subsurface, out int face, out int level)
    {
        face = IsCube ? (int)subsurface : 0;
        level = IsCube ? 0 : (int)subsurface;
        return subsurface < (IsCube ? 6u : (uint)Levels);
    }

    public void Upload(int face, int level, ReadOnlySpan<byte> pixels, int pitch) =>
        Upload(face, level, LevelWidth(level), LevelHeight(level), null, pixels, pitch);

    public bool Upload(int level, PixelRectangle area, ReadOnlySpan<byte> pixels, int pitch)
    {
        if (IsDecoded || Format == PixelFormat.P8 || Format.IsCompressed())
        {
            Log.Once(LogSeverity.Warning, $"Texture region {Format}", $"Liberty.Graphics: a region of a {Format} texture cannot be written");
            return false;
        }
        Box box = new() { Left = (uint)area.Left, Top = (uint)area.Top, Right = (uint)area.Right, Bottom = (uint)area.Bottom, Back = 1 };
        Upload(0, level, area.Right - area.Left, area.Bottom - area.Top, box, pixels, pitch);
        return true;
    }

    private void Upload(int face, int level, int width, int height, Box? region, ReadOnlySpan<byte> pixels, int pitch)
    {
        uint subresource = (uint)(face * Levels + level);
        if (Format.SameBytes(GpuFormat) && !IsDecoded)
        {
            _device.Context.UpdateSubresource(GpuTexture, subresource, pixels, (uint)pitch, region);
            return;
        }

        byte[] expanded = new byte[width * height * 4];
        if (IsDecoded)
        {
            BlockDecoder.Decode(Format, pixels, width, height, expanded);
        }
        else
        {
            PixelConversion.Convert(expanded, width, height, width * 4, PixelFormat.A8R8G8B8.Layout(),
                pixels, width, height, pitch, Format.Layout(), default, default);
        }
        _device.Context.UpdateSubresource<byte>(GpuTexture, subresource, expanded, (uint)width * 4, region);
    }

    public void Dispose()
    {
        _view?.Dispose();
        _view = null;
        _texture?.Dispose();
        _texture = null;
    }
}
