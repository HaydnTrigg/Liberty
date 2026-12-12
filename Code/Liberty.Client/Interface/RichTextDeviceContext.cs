namespace Liberty.Client.Interface;

public class RichTextDeviceContext
{
    public RichTextDeviceContext()
    {
        Width = Height = -1;
        DeviceContext = 0;
        Bitmap = 0;
        PreviousObject = 0;
    }

    protected virtual void Destruct()
    {
        Release();
    }

    public void Delete() => Destruct();

    public void Create(int width, int height)
    {
        if (width != Width || height != Height)
        {
            Release();
            Width = width;
            Height = height;
            nint screen = global::Liberty.Platform.Interop.Gdi.GetDC(0);
            DeviceContext = global::Liberty.Platform.Interop.Gdi.CreateCompatibleDC(screen);
            if (DeviceContext != 0)
            {
                Bitmap = global::Liberty.Platform.Interop.Gdi.CreateCompatibleBitmap(screen, Width, Height);
                if (Bitmap != 0)
                {
                    PreviousObject = global::Liberty.Platform.Interop.Gdi.SelectObject(DeviceContext, Bitmap);
                }
            }
            global::Liberty.Platform.Interop.Gdi.ReleaseDC(0, screen);
        }
    }

    public nint GetDeviceContext()
    {
        return DeviceContext;
    }

    public int GetWidth()
    {
        return Width;
    }

    public int GetHeight()
    {
        return Height;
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
                global::Liberty.Platform.Interop.Gdi.SelectObject(DeviceContext, PreviousObject);
            }
            if (Bitmap != 0)
            {
                global::Liberty.Platform.Interop.Gdi.DeleteObject(Bitmap);
            }
            global::Liberty.Platform.Interop.Gdi.DeleteDC(DeviceContext);
        }
        Width = Height = -1;
        PreviousObject = 0;
        Bitmap = 0;
        DeviceContext = 0;
    }
}
