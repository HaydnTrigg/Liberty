using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class MoviePicture
{
    public global::Liberty.Client.Images.UpdatableBigImageBase? Image;

    public int Width = 0;

    public int Height = 0;

    protected virtual void Destruct()
    {
        Image = null;
    }

    public void Delete() => Destruct();

    public static global::Liberty.Platform.Interop.Rect Place(int width, int height)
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
        global::Liberty.Platform.Interop.Rect destination = default;
        destination.Left = (DisplayManager.ScreenWidth - drawnWidth) / 2;
        destination.Top = (DisplayManager.ScreenHeight - drawnHeight) / 2;
        destination.Right = destination.Left + drawnWidth;
        destination.Bottom = destination.Top + drawnHeight;
        return destination;
    }

    public void Show(in global::Liberty.Video.VideoFrame frame)
    {
        PixelFormatId format = new(32, 8, 8, 8, 0);
        byte[]? pixels = frame.Pixels;
        if (Image != null && (frame.Width != Width || frame.Height != Height))
        {
            Image = null;
        }
        if (Image == null)
        {
            global::Liberty.Client.Images.BigImageDescription imageDescription = new(RenderHost.Pipeline, RenderHost.FindTextures(), ref format.Format, pixels, ref format.Format, frame.Width, frame.Height, frame.Stride,
                QuadCache.DrawImage);
            global::Liberty.Client.Images.BigImage? instance = global::Liberty.Client.Images.BigImage.Create(imageDescription);
            if (instance == null || (Image = instance) == null)
            {
                GameLog.Error("Failed to create a BigImage for a movie!");
                return;
            }
            Width = frame.Width;
            Height = frame.Height;
        }
        else if (Image.UpdateTextures(pixels, format.Format, (uint)Width, (uint)Height, frame.Stride) != global::Liberty.Files.FileSystems.GeneralResult.Ok)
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

        using global::Liberty.Graphics.ScopedRenderState cull = global::Liberty.Graphics.ScopedRenderState.SetCullMode(RenderHost.Pipeline, global::Liberty.Graphics.CullMode.None);
        using global::Liberty.Graphics.ScopedRenderState zFunction = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.Always);
        using global::Liberty.Graphics.ScopedRenderState zWrite = global::Liberty.Graphics.ScopedRenderState.SetZWriteEnable(RenderHost.Pipeline, false);
        using global::Liberty.Graphics.ScopedRenderState zEnable = global::Liberty.Graphics.ScopedRenderState.SetZEnable(RenderHost.Pipeline, false);
        using global::Liberty.Graphics.ScopedRenderState blend = global::Liberty.Graphics.ScopedRenderState.SetAlphaBlendEnable(RenderHost.Pipeline, false);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
        RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);

        global::Liberty.Platform.Interop.Rect destination = Place(Width, Height);
        Vector color = new(1.0f, 1.0f, 1.0f);
        Image.SetAlpha(1.0f);
        Image.SetColor(ref color);
        Image.RenderRects(null, destination);

        DisplayManager.EndScene();
        DisplayManager.SwapBuffers();
    }
}
