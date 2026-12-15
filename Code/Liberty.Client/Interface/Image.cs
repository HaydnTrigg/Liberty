using System;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class Image : ImageBase
{
    public Image()
    {
    }

    public global::Liberty.Client.Images.BigImageBase? Picture;

    protected override void Destruct()
    {
        Release();
        base.Destruct();
    }

    public void Release()
    {
        Picture = null;
    }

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
        nint bitmap = global::Liberty.Platform.Interop.Gdi.LoadImage(0, path, BitmapImageType, 0, 0, LoadFromFile | CreateDibSection);
        if (bitmap == 0)
        {
            return false;
        }

        if (global::Liberty.Platform.Interop.Gdi.GetObject(bitmap, out global::Liberty.Platform.Interop.Gdi.DibSection dib) == global::System.Runtime.CompilerServices.Unsafe.SizeOf<global::Liberty.Platform.Interop.Gdi.DibSection>() &&
            (dib.dsBmih.biCompression == UncompressedRgb || dib.dsBmih.biCompression == BitFields) &&
            (dib.dsBmih.biBitCount == 16 || dib.dsBmih.biBitCount == 24 || dib.dsBmih.biBitCount == 32))
        {
            int redBits = 8;
            int greenBits = 8;
            int blueBits = 8;
            if (dib.dsBmih.biCompression != UncompressedRgb)
            {
                redBits = CountBits(dib.dsBitfields[0]);
                greenBits = CountBits(dib.dsBitfields[1]);
                blueBits = CountBits(dib.dsBitfields[2]);
            }

            PixelFormatId sourceFormat = new(dib.dsBmih.biBitCount, (uint)redBits, (uint)greenBits, (uint)blueBits, 0);
            PixelFormatId destinationFormat = new(32, 8, 8, 8, 0);
            byte[] bits = new byte[dib.dsBm.bmWidthBytes * dib.dsBm.bmHeight];
            global::System.Runtime.InteropServices.Marshal.Copy(dib.dsBm.bmBits, bits, 0, bits.Length);
            global::Liberty.Client.Images.BigImageDescription imageDescription = new(RenderHost.Pipeline, RenderHost.FindTextures(), ref destinationFormat.Format, bits, ref sourceFormat.Format, dib.dsBm.bmWidth,
                dib.dsBm.bmHeight, dib.dsBm.bmWidthBytes, QuadCache.DrawImage);
            if ((Picture = global::Liberty.Client.Images.BigImage.Create(imageDescription)) != null)
            {
                result = true;
            }
            else
            {
                GameLog.Error("Failed to create a BigImage from an image source!");
            }
        }
        global::Liberty.Platform.Interop.Gdi.DeleteObject(bitmap);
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

        global::Liberty.Files.FileSystems.OpenDescription folderDescription = new(s_tgaPath);
        global::Liberty.Files.FileSystems.FileSystem? imagesFolder = null;
        try
        {
            if (global::Liberty.Files.FileSystems.DataFolder.RequiredFiles.CreateInstance(folderDescription, out imagesFolder) != global::Liberty.Files.FileSystems.GeneralResult.Ok)
            {
                return false;
            }

            using MappedFile map = new(Require(imagesFolder));
            if (map.Open(file) < 0)
            {
                return false;
            }

            if (map.RequiredView.Length < TgaHeader.Size || TgaHeader.Read(map.RequiredView).Pixels() > map.RequiredView.Length)
            {
                return false;
            }
            TgaHeader header = TgaHeader.Read(map.View);
            PixelFormatId sourceFormat = new();
            header.GetFormat(sourceFormat);
            if (sourceFormat.GetBits() < 32)
            {
                return false;
            }

            int stride = (int)(((sourceFormat.GetBits() + 7) >> 3) * (uint)header.Width);
            PixelFormatId destinationFormat = new(32, 8, 8, 8, 8);
            global::Liberty.Client.Images.BigImageDescription imageDescription = new(RenderHost.Pipeline, RenderHost.FindTextures(), ref destinationFormat.Format, global::System.MemoryExtensions.AsSpan(map.View, header.Pixels()), ref sourceFormat.Format, header.Width,
                header.Height, stride, QuadCache.DrawImage);
            if ((Picture = global::Liberty.Client.Images.BigImage.Create(imageDescription)) == null)
            {
                GameLog.Error("Failed to create a BigImage from an image source!");
                return false;
            }
            return true;
        }
        finally
        {
            imagesFolder?.Release();
        }
    }

    public override void Draw()
    {
        if (Picture == null)
        {
            return;
        }

        OpenGl.OrthoScreen();

        using global::Liberty.Graphics.ScopedRenderState cull = global::Liberty.Graphics.ScopedRenderState.SetCullMode(RenderHost.Pipeline, global::Liberty.Graphics.CullMode.None);
        using global::Liberty.Graphics.ScopedRenderState zFunction = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.Always);
        using global::Liberty.Graphics.ScopedRenderState zWrite = global::Liberty.Graphics.ScopedRenderState.SetZWriteEnable(RenderHost.Pipeline, false);
        using global::Liberty.Graphics.ScopedRenderState zEnable = global::Liberty.Graphics.ScopedRenderState.SetZEnable(RenderHost.Pipeline, false);
        using global::Liberty.Graphics.ScopedRenderState sourceBlend = global::Liberty.Graphics.ScopedRenderState.SetSourceBlend(RenderHost.Pipeline, global::Liberty.Graphics.BlendFactor.SourceAlpha);
        using global::Liberty.Graphics.ScopedRenderState destinationBlend = global::Liberty.Graphics.ScopedRenderState.SetDestinationBlend(RenderHost.Pipeline, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
        using global::Liberty.Graphics.ScopedRenderState blend = global::Liberty.Graphics.ScopedRenderState.SetAlphaBlendEnable(RenderHost.Pipeline, true);

        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);

        global::Liberty.Platform.Interop.Rect destination = default;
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

    private const uint BitmapImageType = 0;

    private const uint LoadFromFile = 0x0010;

    private const uint CreateDibSection = 0x2000;

    private const uint UncompressedRgb = 0;

    private const uint BitFields = 3;
}
