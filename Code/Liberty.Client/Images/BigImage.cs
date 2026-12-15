using System;
using System.Diagnostics.CodeAnalysis;
namespace Liberty.Client.Images;

public class BigImage : UpdatableBigImageBase
{
    private const float HalfPixel = 0.5f;

    public struct Tile
    {
        public uint Width;
        public uint Height;
        public int Offset;
        public bool FullWidth;
        public bool FullHeight;
    }

    [AllowNull]
    protected global::Liberty.Graphics.RenderPipeline RenderPipeline
    {
        get => field ?? throw new InvalidOperationException("The image has no pipeline.");
        set;
    }
    [AllowNull]
    protected global::Liberty.Graphics.Textures.TextureLibrary TextureLibrary
    {
        get => field ?? throw new InvalidOperationException("The image has no texture library.");
        set;
    }
    protected uint[] Textures = [];
    protected BigImageUv[] Uvs = [];
    protected uint ColumnCount;
    protected uint RowCount;
    protected int Width;
    protected int Height;
    protected uint Color;
    protected byte Alpha;
    protected global::Liberty.Graphics.PixelFormat TextureFormat;
    protected BigImageRenderCallback? RenderCallback;
    protected uint SquareTexturesOnly;
    protected uint MaxWidth;
    protected uint MaxHeight;

    public BigImage()
    {
        ColumnCount = 0;
        RowCount = 0;
        Width = 0;
        Height = 0;
        Color = 0xFFFFFF;
        Alpha = 0xFF;
        TextureFormat = global::Liberty.Graphics.PixelFormat.Unknown;
        RenderCallback = null;
        SquareTexturesOnly = 0;
        MaxWidth = 0;
        MaxHeight = 0;
    }

    protected virtual void Destruct()
    {
        foreach (uint texture in Textures)
        {
            if (texture != 0)
            {
                RenderPipeline.DestroyTexture(texture);
            }
        }

        TextureLibrary = null;
        RenderPipeline = null;
    }

    public void Delete() => Destruct();

    public global::Liberty.Files.FileSystems.GeneralResult Initialize(BigImageDescription description)
    {
        RenderCallback = description.RenderCallback;

        if (description.RenderPipeline == null || description.TextureLibrary == null)
        {
            return global::Liberty.Files.FileSystems.GeneralResult.Generic;
        }

        RenderPipeline = description.RenderPipeline;
        RenderPipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureSquareOnly, out SquareTexturesOnly);
        RenderPipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureMaxWidth, out MaxWidth);
        RenderPipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureMaxHeight, out MaxHeight);

        TextureLibrary = description.TextureLibrary;

        bool created = CreateTextures(ref description.DestinationFormat, ref description.SourceFormat, description.Bits, description.Width, description.Height, description.Stride);

        return created ? global::Liberty.Files.FileSystems.GeneralResult.Ok : global::Liberty.Files.FileSystems.GeneralResult.Generic;
    }

    protected uint GetColumnWidth(uint column)
    {
        uint remainder = (uint)Width % MaxWidth;
        return (column + 1 < ColumnCount || remainder == 0) ? MaxWidth : remainder;
    }

    protected uint GetRowHeight(uint row)
    {
        uint remainder = (uint)Height % MaxHeight;
        return (row + 1 < RowCount || remainder == 0) ? MaxHeight : remainder;
    }

    protected BigImage.Tile GetTile(uint column, uint row, uint byteDepth, int stride)
    {
        BigImage.Tile tile = default;

        tile.FullWidth = column < (uint)Width / MaxWidth;
        tile.FullHeight = row < (uint)Height / MaxHeight;
        tile.Width = tile.FullWidth ? MaxWidth : (uint)Width % MaxWidth;
        tile.Height = tile.FullHeight ? MaxHeight : (uint)Height % MaxHeight;
        tile.Offset = (int)(column * MaxWidth * byteDepth + row * MaxHeight * (uint)stride);

        return tile;
    }

    protected bool CreateTextures(ref global::Liberty.Graphics.PixelFormat destinationFormat, ref global::Liberty.Graphics.PixelFormat sourceFormat, global::System.Span<byte> bits, int imageWidth, int imageHeight, int stride)
    {
        if (TextureLibrary.ChooseFormat(destinationFormat, out global::Liberty.Graphics.PixelFormat chosenFormat) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        TextureFormat = chosenFormat;

        Width = imageWidth;
        Height = imageHeight;

        uint columns = (uint)Width / MaxWidth + (((uint)Width % MaxWidth) != 0 ? 1u : 0u);
        uint rows = (uint)Height / MaxHeight + (((uint)Height % MaxHeight) != 0 ? 1u : 0u);
        if (columns * rows == 0)
        {
            return true;
        }

        Textures = new uint[columns * rows];
        Uvs = new BigImageUv[columns * rows * 4];

        uint byteDepth = (PixelFormatBits(sourceFormat) + 7) >> 3;

        for (uint row = 0; row < rows; row++)
        {
            for (uint column = 0; column < columns; column++)
            {
                BigImage.Tile tile = GetTile(column, row, byteDepth, stride);
                ref uint texture = ref Textures[(int)(column + row * columns)];

                uint textureWidth = tile.FullWidth ? MaxWidth : (uint)NextPowerOfTwo((int)tile.Width);
                uint textureHeight = tile.FullHeight ? MaxHeight : (uint)NextPowerOfTwo((int)tile.Height);
                if (SquareTexturesOnly != 0)
                {
                    if (tile.FullWidth || tile.FullHeight)
                    {
                        textureWidth = MaxWidth;
                        textureHeight = MaxHeight;
                    }
                    else
                    {
                        textureWidth = textureHeight = textureWidth < textureHeight ? textureHeight : textureWidth;
                    }
                }

                if (RenderPipeline.CreateTexture((int)textureWidth, (int)textureHeight, TextureFormat, 1, out texture) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    GameLog.Warning($"Failed to allocate {imageWidth} by {imageHeight}, 16 bpp texture.");
                    return false;
                }

                if (RenderPipeline.SetTextureLevel(texture, 0, (int)tile.Width, (int)tile.Height, stride, sourceFormat, bits[tile.Offset..], default, default) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    GameLog.Warning(" failed to set texture level data ");
                    RenderPipeline.DestroyTexture(texture);
                    texture = 0;
                    return false;
                }
            }
        }

        ColumnCount = columns;
        RowCount = rows;
        return true;
    }

    protected void CalculateTextureCoordinates(global::Liberty.Platform.Interop.Rect sourceRectangle)
    {
        uint leftColumn = (uint)sourceRectangle.Left / MaxWidth;
        uint rightColumn = (uint)sourceRectangle.Right / MaxWidth;
        uint topRow = (uint)sourceRectangle.Top / MaxHeight;
        uint bottomRow = (uint)sourceRectangle.Bottom / MaxHeight;

        for (uint column = 0; column < ColumnCount; column++)
        {
            bool inColumn = (leftColumn <= column && rightColumn >= column);

            float leftTextureU = 0.0f;
            float rightTextureU = 0.0f;
            if (inColumn)
            {
                float columnWidth = (float)GetColumnWidth(column);

                leftTextureU = (leftColumn == column) ? (float)((uint)sourceRectangle.Left % MaxWidth) / columnWidth : 0.0f;
                rightTextureU = (rightColumn == column) ? (float)((uint)sourceRectangle.Right % MaxWidth) / columnWidth : 1.0f;
            }

            for (uint row = 0; row < RowCount; row++)
            {
                global::System.Span<BigImageUv> tileCoordinates = new global::System.Span<BigImageUv>(Uvs, (int)(4 * (column + row * ColumnCount)), 4);

                float topTextureV = 0.0f;
                float bottomTextureV = 0.0f;
                if (inColumn && topRow <= row && bottomRow >= row)
                {
                    float rowHeight = (float)GetRowHeight(row);

                    topTextureV = (topRow == row) ? (float)((uint)sourceRectangle.Top % MaxHeight) / rowHeight : 0.0f;
                    bottomTextureV = (bottomRow == row) ? (float)((uint)sourceRectangle.Bottom % MaxHeight) / rowHeight : 1.0f;
                }

                tileCoordinates[0].U = leftTextureU;
                tileCoordinates[0].V = topTextureV;
                tileCoordinates[1].U = rightTextureU;
                tileCoordinates[1].V = topTextureV;
                tileCoordinates[2].U = leftTextureU;
                tileCoordinates[2].V = bottomTextureV;
                tileCoordinates[3].U = rightTextureU;
                tileCoordinates[3].V = bottomTextureV;
            }
        }
    }

    public override void RenderRects(global::Liberty.Platform.Interop.Rect? source, global::Liberty.Platform.Interop.Rect destination)
    {
        global::Liberty.Platform.Interop.Rect sourceRectangle = new global::Liberty.Platform.Interop.Rect();
        if (source != null)
        {
            sourceRectangle = source.Value;
        }
        if (source == null || !NormalizeRectangle(ref sourceRectangle))
        {
            sourceRectangle = new global::Liberty.Platform.Interop.Rect { Left = 0, Top = 0, Right = Width, Bottom = Height };
        }

        CalculateTextureCoordinates(sourceRectangle);

        if (sourceRectangle.Right == sourceRectangle.Left || sourceRectangle.Bottom == sourceRectangle.Top)
        {
            return;
        }

        float xScale = (float)(destination.Right - destination.Left) / (float)(sourceRectangle.Right - sourceRectangle.Left);
        float yScale = (float)(destination.Bottom - destination.Top) / (float)(sourceRectangle.Bottom - sourceRectangle.Top);

        float tileLeft = (float)destination.Left;

        for (uint column = 0; column < ColumnCount; column++)
        {
            float textureURange = Uvs[(int)(4 * column + 1)].U - Uvs[(int)(4 * column)].U;
            float tileWidth = (float)GetColumnWidth(column) * xScale * textureURange;

            float tileTop = (float)destination.Top;

            for (uint row = 0; row < RowCount; row++)
            {
                uint index = column + row * ColumnCount;
                global::System.Span<BigImageUv> tileCoordinates = new global::System.Span<BigImageUv>(Uvs, (int)(4 * index), 4);

                float textureVRange = tileCoordinates[2].V - tileCoordinates[0].V;
                float tileHeight = (float)GetRowHeight(row) * yScale * textureVRange;

                if (textureURange != 0.0f)
                {
                    if (RenderCallback != null && textureVRange != 0.0f)
                    {
                        BigImageRectangle tileRectangle = new BigImageRectangle();
                        tileRectangle.Left = tileLeft - HalfPixel;
                        tileRectangle.Bottom = tileTop + tileHeight - HalfPixel;
                        tileRectangle.Right = tileLeft + tileWidth - HalfPixel;
                        tileRectangle.Top = tileTop - HalfPixel;

                        RenderCallback(Textures[(int)index], Color | (uint)(Alpha << 24), tileRectangle, tileCoordinates);
                    }

                    tileTop += tileHeight;
                }
            }

            tileLeft += tileWidth;
        }
    }

    public override void SetAlpha(float newAlpha)
    {
        Alpha = (byte)FloatToInt(newAlpha * 255.0f);
    }

    public override void SetColor(ref Vector newColor)
    {
        Color = (((uint)FloatToLong(1.0f * 255.0f) & 0xff) << 24) | (((uint)FloatToLong(newColor.X * 255.0f) & 0xff) << 16) |
            (((uint)FloatToLong(newColor.Y * 255.0f) & 0xff) << 8) | ((uint)FloatToLong(newColor.Z * 255.0f) & 0xff);
    }

    public override global::Liberty.Files.FileSystems.GeneralResult UpdateTextures(global::System.Span<byte> bits, global::Liberty.Graphics.PixelFormat format, uint imageWidth, uint imageHeight, int stride)
    {
        if (imageWidth != (uint)Width || imageHeight != (uint)Height)
        {
            return global::Liberty.Files.FileSystems.GeneralResult.InvalidParameters;
        }

        if (bits.IsEmpty)
        {
            return global::Liberty.Files.FileSystems.GeneralResult.InvalidParameters;
        }

        uint byteDepth = (PixelFormatBits(format) + 7) >> 3;

        for (uint row = 0; row < RowCount; row++)
        {
            for (uint column = 0; column < ColumnCount; column++)
            {
                BigImage.Tile tile = GetTile(column, row, byteDepth, stride);

                if (RenderPipeline.SetTextureLevel(Textures[(int)(column + row * ColumnCount)], 0, (int)tile.Width, (int)tile.Height, stride, format, bits[tile.Offset..], default, default) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    GameLog.Notice(" failed to set texture level data ");
                    return global::Liberty.Files.FileSystems.GeneralResult.Generic;
                }
            }
        }

        return global::Liberty.Files.FileSystems.GeneralResult.Ok;
    }

    public static BigImage? Create(BigImageDescription description)
    {
        BigImage image = new BigImage();
        if (image.Initialize(description) != global::Liberty.Files.FileSystems.GeneralResult.Ok)
        {
            image.Delete();
            return null;
        }
        return image;
    }

    internal static uint PixelFormatBits(global::Liberty.Graphics.PixelFormat format)
    {
        if (format <= global::Liberty.Graphics.PixelFormat.Unknown || format >= global::Liberty.Graphics.PixelFormat.MaxUncompressed)
        {
            return 0;
        }

        return global::Liberty.Graphics.PixelFormatExtensions.BitsPerPixel(format);
    }

    internal static int NextPowerOfTwo(int size)
    {
        bool isPowerOfTwo = (size & (size - 1)) == 0;

        int power = 1;
        while (size != 0)
        {
            size >>= 1;
            power <<= 1;
        }

        return isPowerOfTwo ? (power >> 1) : power;
    }

    internal static bool NormalizeRectangle(ref global::Liberty.Platform.Interop.Rect rectangle)
    {
        if (rectangle.Right == rectangle.Left || rectangle.Bottom == rectangle.Top)
        {
            return false;
        }

        if (rectangle.Right < rectangle.Left)
        {
            int left = rectangle.Left;
            rectangle.Left = rectangle.Right;
            rectangle.Right = left;
        }

        if (rectangle.Bottom < rectangle.Top)
        {
            int top = rectangle.Top;
            rectangle.Top = rectangle.Bottom;
            rectangle.Bottom = top;
        }

        return true;
    }
}
