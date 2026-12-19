using Liberty.Platform.Interop;

namespace Liberty.Client.Interface;

public class RichTextDeviceContext
{
    public RichTextDeviceContext() => Width = Height = -1;

    public virtual void Delete() => Release();

    public void Create(int width, int height)
    {
        if (width != Width || height != Height)
        {
            Release();
            Width = width;
            Height = height;
            nint screen = Gdi.GetDC(0);
            DeviceContext = Gdi.CreateCompatibleDC(screen);
            if (DeviceContext != 0)
            {
                Bitmap = Gdi.CreateCompatibleBitmap(screen, Width, Height);
                if (Bitmap != 0)
                {
                    PreviousObject = Gdi.SelectObject(DeviceContext, Bitmap);
                }
            }
            Gdi.ReleaseDC(0, screen);
        }
    }

    public nint DeviceContext;

    public nint Bitmap;

    public nint PreviousObject;

    public int Width;

    public int Height;

    public void Release()
    {
        if (DeviceContext != 0)
        {
            if (PreviousObject != 0)
            {
                Gdi.SelectObject(DeviceContext, PreviousObject);
            }
            if (Bitmap != 0)
            {
                Gdi.DeleteObject(Bitmap);
            }
            Gdi.DeleteDC(DeviceContext);
        }
        Width = Height = -1;
        PreviousObject = 0;
        Bitmap = 0;
        DeviceContext = 0;
    }
}
