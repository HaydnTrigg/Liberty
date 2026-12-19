using Liberty.Client.Common;
using Liberty.Client.Images;
using Liberty.Files.FileSystems;
using Liberty.Graphics;
using Liberty.Platform.Interop;
using Liberty.Rendering.Materials;
using Liberty.Video;

namespace Liberty.Client.Interface;

public class MoviePicture
{
    public UpdatableBigImageBase? Image;

    public int Width;

    public int Height;

    public virtual void Delete() => Image = null;

    public static Rect Place(int width, int height)
    {
        float scale = 1.0f;
        float scaleWidth = (float)DisplayManager.ScreenWidth / width;
        if (scaleWidth < scale)
        {
            scale = scaleWidth;
        }
        float scaleHeight = (float)DisplayManager.ScreenHeight / height;
        if (scaleHeight < scale)
        {
            scale = scaleHeight;
        }
        int drawnWidth = FloatToInt(width * scale);
        int drawnHeight = FloatToInt(height * scale);
        Rect destination = default;
        destination.Left = (DisplayManager.ScreenWidth - drawnWidth) / 2;
        destination.Top = (DisplayManager.ScreenHeight - drawnHeight) / 2;
        destination.Right = destination.Left + drawnWidth;
        destination.Bottom = destination.Top + drawnHeight;
        return destination;
    }

    public void Show(MovieFrame frame)
    {
        PixelFormat format = PixelFormat.X8R8G8B8;
        byte[]? pixels = frame.Pixels;
        if (Image != null && (frame.Width != Width || frame.Height != Height))
        {
            Image = null;
        }
        if (Image == null)
        {
            BigImageDescription imageDescription = new(RenderHost.Pipeline, RenderHost.Textures, ref format, pixels, ref format, frame.Width, frame.Height, frame.Stride,
                QuadCache.DrawImage);
            BigImage? instance = BigImage.Create(imageDescription);
            if (instance == null || (Image = instance) == null)
            {
                Log.Error("Failed to create a BigImage for a movie!");
                return;
            }
            Width = frame.Width;
            Height = frame.Height;
        }
        else if (Image.UpdateTextures(pixels, format, (uint)Width, (uint)Height, frame.Stride) != GeneralResult.Ok)
        {
            return;
        }

        if (!DisplayManager.BeginScene())
        {
            return;
        }
        OpenGl.SetViewportToCamera(null);
        OpenGl.ClearColor(0.0f, 0.0f, 0.0f, 1.0f);
        OpenGl.Clear(color: true, depth: true);
        OpenGl.OrthoScreen();

        using ScopedState<CullMode> cull = new(ref RenderHost.Pipeline.States.CullMode, CullMode.None);
        using ScopedState<CompareFunction> zFunction = new(ref RenderHost.Pipeline.States.ZFunction, CompareFunction.Always);
        using ScopedState<bool> zWrite = new(ref RenderHost.Pipeline.States.ZWriteEnable, false);
        using ScopedState<bool> zEnable = new(ref RenderHost.Pipeline.States.ZEnable, false);
        using ScopedState<bool> blend = new(ref RenderHost.Pipeline.States.AlphaBlendEnable, false);
        MaterialStates.Modulate(ref RenderHost.Pipeline.Stage(0));
        MaterialStates.Disable(ref RenderHost.Pipeline.Stage(1));

        Rect destination = Place(Width, Height);
        Vector color = new(1.0f, 1.0f, 1.0f);
        Image.SetAlpha(1.0f);
        Image.SetColor(ref color);
        Image.RenderRects(null, destination);

        DisplayManager.EndScene();
        DisplayManager.SwapBuffers();
    }
}
