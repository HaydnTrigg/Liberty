using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Client.Common;
using Liberty.Client.Images;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform.Interop;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Interface;

public class Image : ImageBase
{
    public BigImageBase? Picture;

    public override void Delete()
    {
        Release();
        base.Delete();
    }

    public void Release() => Picture = null;

    public bool LoadBmp(string? file)
    {
        if (Picture != null)
        {
            return true;
        }

        string path = ClientConfig.Current.DataPath;
        if (path.Length != 0 && path[path.Length - 1] != '\\')
        {
            path += "\\";
        }
        path += s_tgaPath;
        path += file;

        bool result = false;
        nint bitmap = Gdi.LoadBitmapFile(path);
        if (bitmap == 0)
        {
            return false;
        }

        if (Gdi.GetObject(bitmap, out Gdi.DibSection dib) == Unsafe.SizeOf<Gdi.DibSection>() &&
            dib.dsBmih.biCompression is Gdi.BitmapCompression.Rgb or Gdi.BitmapCompression.BitFields &&
            (dib.dsBmih.biBitCount == 16 || dib.dsBmih.biBitCount == 24 || dib.dsBmih.biBitCount == 32))
        {
            int redBits = 8;
            int greenBits = 8;
            int blueBits = 8;
            if (dib.dsBmih.biCompression != Gdi.BitmapCompression.Rgb)
            {
                redBits = CountBits(dib.dsBitfields[0]);
                greenBits = CountBits(dib.dsBitfields[1]);
                blueBits = CountBits(dib.dsBitfields[2]);
            }

            PixelFormat sourceFormat = (dib.dsBmih.biBitCount, redBits, greenBits, blueBits) switch
            {
                (16, 5, 6, 5) => PixelFormat.R5G6B5,
                (16, 5, 5, 5) => PixelFormat.X1R5G5B5,
                (24, 8, 8, 8) => PixelFormat.R8G8B8,
                (32, 8, 8, 8) => PixelFormat.X8R8G8B8,
                _ => PixelFormat.Unknown,
            };
            PixelFormat destinationFormat = PixelFormat.X8R8G8B8;
            byte[] bits = new byte[dib.dsBm.bmWidthBytes * dib.dsBm.bmHeight];
            Marshal.Copy(dib.dsBm.bmBits, bits, 0, bits.Length);
            BigImageDescription imageDescription = new(RenderHost.Pipeline, RenderHost.Textures, ref destinationFormat, bits, ref sourceFormat, dib.dsBm.bmWidth,
                dib.dsBm.bmHeight, dib.dsBm.bmWidthBytes, QuadCache.DrawImage);
            if ((Picture = BigImage.Create(imageDescription)) != null)
            {
                result = true;
            }
            else
            {
                Log.Error("Failed to create a BigImage from an image source!");
            }
        }
        Gdi.DeleteObject(bitmap);
        return result;
    }

    public override bool Load(string file)
    {
        int dotIndex = file.LastIndexOf('.');
        if (dotIndex != -1 && string.Equals(file[(dotIndex + 1)..], "bmp", StringComparison.OrdinalIgnoreCase))
        {
            return LoadBmp(file);
        }
        return LoadTga(file);
    }

    public bool LoadTga(string? file)
    {
        if (Picture != null)
        {
            return true;
        }

        byte[]? view = DataFolder.ReadAllBytes(Path.Join(s_tgaPath, file));
        if (view == null || view.Length < TgaHeader.Size || TgaHeader.Read(view).Pixels() > view.Length)
        {
            return false;
        }
        TgaHeader header = TgaHeader.Read(view);
        PixelFormat sourceFormat = header.Format;
        if (PixelFormats.Bits(sourceFormat) < 32)
        {
            return false;
        }

        int stride = (PixelFormats.Bits(sourceFormat) + 7) / 8 * header.Width;
        PixelFormat destinationFormat = PixelFormat.A8R8G8B8;
        BigImageDescription imageDescription = new(RenderHost.Pipeline, RenderHost.Textures, ref destinationFormat, MemoryExtensions.AsSpan(view, header.Pixels()), ref sourceFormat, header.Width,
            header.Height, stride, QuadCache.DrawImage);
        if ((Picture = BigImage.Create(imageDescription)) == null)
        {
            Log.Error("Failed to create a BigImage from an image source!");
            return false;
        }
        return true;
    }

    public override void Draw()
    {
        if (Picture == null)
        {
            return;
        }

        OpenGl.OrthoScreen();

        using ScopedState<CullMode> cull = new(ref RenderHost.Pipeline.States.CullMode, CullMode.None);
        using ScopedState<CompareFunction> zFunction = new(ref RenderHost.Pipeline.States.ZFunction, CompareFunction.Always);
        using ScopedState<bool> zWrite = new(ref RenderHost.Pipeline.States.ZWriteEnable, false);
        using ScopedState<bool> zEnable = new(ref RenderHost.Pipeline.States.ZEnable, false);
        using ScopedState<BlendFactor> sourceBlend = new(ref RenderHost.Pipeline.States.SourceBlend, BlendFactor.SourceAlpha);
        using ScopedState<BlendFactor> destinationBlend = new(ref RenderHost.Pipeline.States.DestinationBlend, BlendFactor.InverseSourceAlpha);
        using ScopedState<bool> blend = new(ref RenderHost.Pipeline.States.AlphaBlendEnable, true);

        MaterialStates.Modulate(ref RenderHost.Pipeline.Stage(0));
        MaterialStates.Disable(ref RenderHost.Pipeline.Stage(1));

        Rect destination = default;
        destination.Left = 0;
        destination.Right = DisplayManager.ScreenWidth;
        destination.Top = DisplayManager.ScreenHeight;
        destination.Bottom = 0;
        Vector color = new(1.0f, 1.0f, 1.0f);
        Picture.SetAlpha(1.0f);
        Picture.SetColor(ref color);
        Picture.RenderRects(null, destination);
    }

    internal static int CountBits(uint mask)
    {
        int count = 0;
        for (int bitIndex = 0; bitIndex < 32; bitIndex++)
        {
            if ((mask & 1) != 0)
            {
                count++;
            }
            mask >>= 1;
        }
        return count;
    }

    internal static string s_tgaPath = "";
}
