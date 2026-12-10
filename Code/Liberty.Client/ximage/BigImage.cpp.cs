
namespace Liberty.Client.Ximage;
using static Liberty.Client.Ximage.Globals;
using static Liberty.Client.Ximage.BigImage_cpp;

public partial class BigImage
{
    public BigImage()
    {
        num_columns = 0;
        num_rows = 0;
        width = 0;
        height = 0;
        color = 0xFFFFFF;
        alpha = 0xFF;
        texture_format = global::Liberty.Graphics.PixelFormat.Unknown;
        render_proc = null;
        square_only = 0;
        max_width = 0;
        max_height = 0;
    }

    protected virtual void Destruct()
    {
        foreach (uint texture in textures)
        {
            if (texture != 0)
            {
                render_pipeline.ptr!.DestroyTexture(texture);
            }
        }

        texture_library.Dispose();
        render_pipeline.Dispose();
    }

    public void Delete() => Destruct();

    public global::Liberty.Files.FileSystems.GenResult init(BIGIMAGEDESC? desc)
    {
        render_proc = desc.RenderProc;

        if (desc.PIPE == null || desc.TEXLIB == null)
        {
            return global::Liberty.Files.FileSystems.GenResult.Generic;
        }

        render_pipeline.Assign(desc.PIPE);
        render_pipeline.ptr!.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureSquareOnly, out square_only);
        render_pipeline.ptr!.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureMaxWidth, out max_width);
        render_pipeline.ptr!.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureMaxHeight, out max_height);

        texture_library.Assign(desc.TEXLIB);

        bool created;
        if (desc.SrcImage != null)
        {
            created = create_textures(desc.SrcImage, ref desc.DstFmt);
        }
        else
        {
            created = create_textures(ref desc.DstFmt, ref desc.SrcFmt, desc.pBits, desc.Width, desc.Height, desc.Stride);
        }

        return created ? global::Liberty.Files.FileSystems.GenResult.Ok : global::Liberty.Files.FileSystems.GenResult.Generic;
    }

    protected uint get_column_width(uint column)
    {
        uint remainder = (uint)width % max_width;
        return (column + 1 < num_columns || remainder == 0) ? max_width : remainder;
    }

    protected uint get_row_height(uint row)
    {
        uint remainder = (uint)height % max_height;
        return (row + 1 < num_rows || remainder == 0) ? max_height : remainder;
    }

    protected BigImage.Tile get_tile(uint column, uint row, uint byte_depth, int stride)
    {
        BigImage.Tile tile = default;

        tile.full_width = column < (uint)width / max_width;
        tile.full_height = row < (uint)height / max_height;
        tile.width = tile.full_width ? max_width : (uint)width % max_width;
        tile.height = tile.full_height ? max_height : (uint)height % max_height;
        tile.offset = (int)(column * max_width * byte_depth + row * max_height * (uint)stride);

        return tile;
    }

    protected bool create_textures(IImageSource? source, ref global::Liberty.Graphics.PixelFormat dst_format)
    {
        global::Liberty.Graphics.PixelFormat preferred_format = global::Liberty.Graphics.PixelFormat.Unknown;
        if (source.GetPreferredFormat(ref preferred_format) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            return false;
        }

        uint image_width = 0;
        uint image_height = 0;
        if (source.GetDimensions(ref image_width, ref image_height) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            return false;
        }

        uint dst_byte_depth = (PixelFormatBits(dst_format) + 7) >> 3;
        uint src_byte_depth = (PixelFormatBits(preferred_format) + 7) >> 3;

        StdVector<byte> bits = new((int)(image_width * image_height * dst_byte_depth));
        if (source.GetImage(dst_format, bits.data(), (int)(image_width * dst_byte_depth), null) == global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            return create_textures(ref dst_format, ref dst_format, bits.data(), (int)image_width, (int)image_height, (int)(image_width * dst_byte_depth));
        }

        bits.resize((int)(image_width * image_height * src_byte_depth));
        if (source.GetImage(preferred_format, bits.data(), (int)(image_width * src_byte_depth), null) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            return false;
        }

        return create_textures(ref dst_format, ref preferred_format, bits.data(), (int)image_width, (int)image_height, (int)(image_width * src_byte_depth));
    }

    protected bool create_textures(ref global::Liberty.Graphics.PixelFormat dst_format, ref global::Liberty.Graphics.PixelFormat src_format, global::System.Span<byte> bits, int image_width, int image_height, int stride)
    {
        if (texture_library.ptr!.ChooseFormat(dst_format, out global::Liberty.Graphics.PixelFormat chosen_format) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            return false;
        }
        texture_format = chosen_format;

        width = image_width;
        height = image_height;

        uint columns = (uint)width / max_width + (((uint)width % max_width) != 0 ? 1u : 0u);
        uint rows = (uint)height / max_height + (((uint)height % max_height) != 0 ? 1u : 0u);
        if (columns * rows == 0)
        {
            return true;
        }

        textures.assign((int)(columns * rows), 0);
        uvs.assign((int)(columns * rows * 4), default);

        uint byte_depth = (PixelFormatBits(src_format) + 7) >> 3;

        for (uint row = 0; row < rows; row++)
        {
            for (uint column = 0; column < columns; column++)
            {
                BigImage.Tile tile = get_tile(column, row, byte_depth, stride);
                ref uint texture = ref textures[(int)(column + row * columns)];

                uint texture_width = tile.full_width ? max_width : (uint)NextPowerOfTwo((int)tile.width);
                uint texture_height = tile.full_height ? max_height : (uint)NextPowerOfTwo((int)tile.height);
                if (square_only != 0)
                {
                    if (tile.full_width || tile.full_height)
                    {
                        texture_width = max_width;
                        texture_height = max_height;
                    }
                    else
                    {
                        texture_width = texture_height = texture_width < texture_height ? texture_height : texture_width;
                    }
                }

                if (render_pipeline.ptr!.CreateTexture((int)texture_width, (int)texture_height, texture_format, 1, out texture) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "ximage/BigImage.cpp", 261,
                        CFormat.Sprintf("Failed to allocate %d by %d, %d bpp texture.", image_width, image_height, 16));
                    return false;
                }

                if (render_pipeline.ptr!.SetTextureLevel(texture, 0, (int)tile.width, (int)tile.height, stride, src_format, bits[tile.offset..], default, default) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "ximage/BigImage.cpp", 267,
                        " failed to set texture level data ");
                    render_pipeline.ptr!.DestroyTexture(texture);
                    texture = 0;
                    return false;
                }
            }
        }

        num_columns = columns;
        num_rows = rows;
        return true;
    }

    protected void calc_uv_extents(global::Liberty.Platform.Interop.Rect src_rect)
    {
        uint left_column = (uint)src_rect.Left / max_width;
        uint right_column = (uint)src_rect.Right / max_width;
        uint top_row = (uint)src_rect.Top / max_height;
        uint bottom_row = (uint)src_rect.Bottom / max_height;

        for (uint column = 0; column < num_columns; column++)
        {
            bool in_column = (left_column <= column && right_column >= column);

            float left_u = 0.0f;
            float right_u = 0.0f;
            if (in_column)
            {
                float column_width = (float)get_column_width(column);

                left_u = (left_column == column) ? (float)((uint)src_rect.Left % max_width) / column_width : 0.0f;
                right_u = (right_column == column) ? (float)((uint)src_rect.Right % max_width) / column_width : 1.0f;
            }

            for (uint row = 0; row < num_rows; row++)
            {
                global::System.Span<BIGIMAGEUV> uv = uvs.data().Slice((int)(4 * (column + row * num_columns)), 4);

                float top_v = 0.0f;
                float bottom_v = 0.0f;
                if (in_column && top_row <= row && bottom_row >= row)
                {
                    float row_height = (float)get_row_height(row);

                    top_v = (top_row == row) ? (float)((uint)src_rect.Top % max_height) / row_height : 0.0f;
                    bottom_v = (bottom_row == row) ? (float)((uint)src_rect.Bottom % max_height) / row_height : 1.0f;
                }

                uv[0].u = left_u;
                uv[0].v = top_v;
                uv[1].u = right_u;
                uv[1].v = top_v;
                uv[2].u = left_u;
                uv[2].v = bottom_v;
                uv[3].u = right_u;
                uv[3].v = bottom_v;
            }
        }
    }

    public override void RenderSquare(global::Liberty.Platform.Interop.Rect? src, ref Vector pnts)
    {
    }

    public override void RenderRects(global::Liberty.Platform.Interop.Rect? src, global::Liberty.Platform.Interop.Rect? dst)
    {
        global::Liberty.Platform.Interop.Rect src_rect = new global::Liberty.Platform.Interop.Rect();
        if (src != null)
        {
            src_rect = src.Value;
        }
        if (src == null || !NormalizeRect(ref src_rect))
        {
            src_rect = new global::Liberty.Platform.Interop.Rect { Left = 0, Top = 0, Right = width, Bottom = height };
        }

        calc_uv_extents(src_rect);

        if (src_rect.Right == src_rect.Left || src_rect.Bottom == src_rect.Top)
        {
            return;
        }

        float x_scale = (float)(dst!.Value.Right - dst!.Value.Left) / (float)(src_rect.Right - src_rect.Left);
        float y_scale = (float)(dst!.Value.Bottom - dst!.Value.Top) / (float)(src_rect.Bottom - src_rect.Top);

        float x = (float)dst!.Value.Left;

        for (uint column = 0; column < num_columns; column++)
        {
            float u_range = uvs[(int)(4 * column + 1)].u - uvs[(int)(4 * column)].u;
            float tile_width = (float)get_column_width(column) * x_scale * u_range;

            float y = (float)dst!.Value.Top;

            for (uint row = 0; row < num_rows; row++)
            {
                uint index = column + row * num_columns;
                global::System.Span<BIGIMAGEUV> uv = uvs.data().Slice((int)(4 * index), 4);

                float v_range = uv[2].v - uv[0].v;
                float tile_height = (float)get_row_height(row) * y_scale * v_range;

                if (u_range != 0.0f)
                {
                    if (render_proc != null && v_range != 0.0f)
                    {
                        BIGIMAGERECT rect = new BIGIMAGERECT();
                        rect.left = x - 0.5f;
                        rect.bottom = y + tile_height - 0.5f;
                        rect.right = x + tile_width - 0.5f;
                        rect.top = y - 0.5f;

                        render_proc(textures[(int)index], color | (uint)(alpha << 24), rect, uv);
                    }

                    y += tile_height;
                }
            }

            x += tile_width;
        }
    }

    public override void GetDimensions(ref uint out_width, ref uint out_height)
    {
        out_width = (uint)width;
        out_height = (uint)height;
    }

    public override void SetAlpha(float new_alpha)
    {
        alpha = (byte)FloatToInt(new_alpha * 255.0f);
    }

    public override void SetColor(ref Vector new_color)
    {
        color = (((uint)FloatToLong(1.0f * 255.0f) & 0xff) << 24) | (((uint)FloatToLong(new_color.X * 255.0f) & 0xff) << 16) |
            (((uint)FloatToLong(new_color.Y * 255.0f) & 0xff) << 8) | ((uint)FloatToLong(new_color.Z * 255.0f) & 0xff);
    }

    public override uint GetNumTextures()
    {
        return (uint)textures.size();
    }

    public override global::Liberty.Files.FileSystems.GenResult GetTexture(int index, ref uint out_htexture, ref global::Liberty.Platform.Interop.Rect out_rect)
    {
        if (index < 0 || index >= textures.size())
        {
            return global::Liberty.Files.FileSystems.GenResult.Generic;
        }

        out_htexture = textures[index];
        out_rect = new global::Liberty.Platform.Interop.Rect { Left = 0, Top = 0, Right = width, Bottom = height };
        return global::Liberty.Files.FileSystems.GenResult.Ok;
    }

    public override global::Liberty.Files.FileSystems.GenResult UpdateTextures(global::System.Span<byte> bits, ref global::Liberty.Graphics.PixelFormat format, uint image_width, uint image_height, int stride)
    {
        if (image_width != (uint)width || image_height != (uint)height)
        {
            return global::Liberty.Files.FileSystems.GenResult.InvalidParameters;
        }

        if (bits.IsEmpty || global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref format))
        {
            return global::Liberty.Files.FileSystems.GenResult.InvalidParameters;
        }

        uint byte_depth = (PixelFormatBits(format) + 7) >> 3;

        for (uint row = 0; row < num_rows; row++)
        {
            for (uint column = 0; column < num_columns; column++)
            {
                BigImage.Tile tile = get_tile(column, row, byte_depth, stride);

                if (render_pipeline.ptr!.SetTextureLevel(textures[(int)(column + row * num_columns)], 0, (int)tile.width, (int)tile.height, stride, format, bits[tile.offset..], default, default) != global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "ximage/BigImage.cpp", 478,
                        " failed to set texture level data ");
                    return global::Liberty.Files.FileSystems.GenResult.Generic;
                }
            }
        }

        return global::Liberty.Files.FileSystems.GenResult.Ok;
    }

    public override global::Liberty.Files.FileSystems.GenResult Reserved(object? arg)
    {
        return (global::Liberty.Files.FileSystems.GenResult)(-7);
    }
}

public partial class BigImage
{
    public static BigImage? Create(BIGIMAGEDESC desc)
    {
        BigImage image = new BigImage();
        if (image.init(desc) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            image.Delete();
            return null;
        }
        return image;
    }
}

public static partial class Globals
{
    public static void Register_BigImage()
    {
    }

    public static void Shutdown_BigImage()
    {
    }
}

internal static partial class BigImage_cpp
{

    internal static uint PixelFormatBits(global::Liberty.Graphics.PixelFormat format)
    {
        if (format <= global::Liberty.Graphics.PixelFormat.Unknown || format >= global::Liberty.Graphics.PixelFormat.MaxUncompressed)
        {
            return 0;
        }

        return global::Liberty.Graphics.PixelFormatExtensions.BitsPerPixel(format);
    }

    internal static int NextPowerOfTwo(int num)
    {
        bool is_power_of_two = (num & (num - 1)) == 0;

        int power = 1;
        while (num != 0)
        {
            num >>= 1;
            power <<= 1;
        }

        return is_power_of_two ? (power >> 1) : power;
    }

    internal static bool NormalizeRect(ref global::Liberty.Platform.Interop.Rect rect)
    {
        if (rect.Right == rect.Left || rect.Bottom == rect.Top)
        {
            return false;
        }

        if (rect.Right < rect.Left)
        {
            int left = rect.Left;
            rect.Left = rect.Right;
            rect.Right = left;
        }

        if (rect.Bottom < rect.Top)
        {
            int top = rect.Top;
            rect.Top = rect.Bottom;
            rect.Bottom = top;
        }

        return true;
    }
}
