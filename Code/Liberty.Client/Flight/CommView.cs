using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class CommView
{
    public CommView()
    {
        Reset();
    }

    protected virtual void Destruct()
    {
        if (CornerModel.IsValid())
        {
            CornerModel.Release();
        }
        CornerModel.Delete();
    }

    public void Delete() => Destruct();

    public void Reset()
    {
        Shown = false;
        ButtonPosition = new Vector(0.0f, 0.0f, -2.0f);
        WindowPosition = new Vector(0.3f, 0.3f, -1.0f);
        Opening = false;
        Closing = false;
        Progress = 0.0f;
        StaticRect.Left = 0;
        StaticRect.Top = 0;
        ShowStatic = true;
        WindowWidth = 0.2f;
        WindowHeight = 0.2f;
        StaticRect.Right = 1;
        StaticRect.Bottom = 1;
    }

    public void Finish()
    {
        if (Opening)
        {
            Progress = 1.0f;
            Opening = false;
            Shown = true;
        }
        else if (Closing)
        {
            Progress = 0.0f;
            Closing = false;
            Shown = false;
        }
    }

    public void Open()
    {
        Opening = true;
        Closing = false;
        Shown = true;
    }

    public bool Close()
    {
        if (!Shown || Closing)
        {
            return false;
        }
        Opening = false;
        Closing = true;
        return true;
    }

    public bool IsOpen()
    {
        return Shown && !Closing;
    }

    public bool Shown;
    public global::Liberty.Platform.Interop.Rect StaticRect;
    public Vector WindowPosition;
    public Vector ButtonPosition;
    public float WindowWidth;
    public float WindowHeight;
    public float Progress;
    public bool Opening;
    public bool Closing;
    public bool ShowStatic;
    public Object3D CornerModel = new();
    public Transform[] Corners = Arrays.Filled(4, Transform.Identity);

    public bool Read(IniFileReader ini)
    {
        if (ini.IsValue("corner"))
        {
            CornerModel.Load(ini.GetValueString(), null, false);
            CornerModel.SetColor(InterfaceColors.LightBlue);
            return true;
        }
        if (ini.IsValue("btn_pos"))
        {
            float z = ini.GetValueFloat(2);
            float y = ini.GetValueFloat(1);
            float x = ini.GetValueFloat(0);
            ButtonPosition = new Vector(x, y, z);
            return true;
        }
        if (ini.IsValue("win_pos"))
        {
            float z = ini.GetValueFloat(2);
            float y = ini.GetValueFloat(1);
            float x = ini.GetValueFloat(0);
            WindowPosition = new Vector(x, y, z);
            return true;
        }
        if (ini.IsValue("win_size"))
        {
            WindowWidth = ini.GetValueFloat(0);
            WindowHeight = ini.GetValueFloat(1);
            return true;
        }
        if (ini.IsValue("fly_time"))
        {
            return true;
        }
        if (ini.IsValue("static"))
        {
            ShowStatic = ini.GetValueFloat(0) != 0.0f;
            return true;
        }
        return false;
    }

    public void Layout(EngineCamera? camera)
    {
        float along = Progress * 2.5f;
        if (along < 0.0f)
        {
            along = 0.0f;
        }
        else if (along > 1.0f)
        {
            along = 1.0f;
        }
        float size = Progress;
        if (size < 0.0f)
        {
            size = 0.0f;
        }
        else if (size > 1.0f)
        {
            size = 1.0f;
        }
        Vector position = ButtonPosition + (WindowPosition - ButtonPosition) * along;
        float width = size * WindowWidth * 0.5f;
        float height = size * WindowHeight * 0.5f;

        Transform transform = Transform.Identity;
        transform.Translation = position + new Vector(-width, height, 0.0f);
        Corners[0] = transform;
        transform.Orientation = OrientationMatrices.FromEulerAngles(new Vector(0.0f, 180.0f, 0.0f));
        transform.Translation = position + new Vector(width, height, 0.0f);
        Corners[1] = transform;
        transform.Orientation = OrientationMatrices.FromEulerAngles(new Vector(180.0f, 0.0f, 0.0f));
        transform.Translation = position + new Vector(-width, -height, 0.0f);
        Corners[2] = transform;
        transform.Orientation = OrientationMatrices.FromEulerAngles(new Vector(180.0f, 180.0f, 0.0f));
        transform.Translation = position + new Vector(width, -height, 0.0f);
        Corners[3] = transform;

        Vector topLeft = default;
        Vector bottomRight = default;
        camera!.VectorToScreen(ref topLeft, Corners[0].Translation);
        camera.VectorToScreen(ref bottomRight, Corners[3].Translation);
        StaticRect.Left = FloatToInt(topLeft.X);
        StaticRect.Top = FloatToInt(topLeft.Y);
        StaticRect.Right = FloatToInt(bottomRight.X);
        StaticRect.Bottom = FloatToInt(bottomRight.Y);
    }

    public void Draw()
    {
        EngineLight.DisableAll();
        Rgb white = new Rgb { R = 255, G = 255, B = 255 };
        EngineLight.SetAmbient(white);
        if (CornerModel.IsValid())
        {
            OpenGl.SetCamera(WindowManager.Camera);
            for (int cornerIndex = 0; cornerIndex < 4; cornerIndex++)
            {
                CornerModel.SetTransform(Corners[cornerIndex]);
                ((ObjectHandle)CornerModel).DrawInstance(WindowManager.Camera, global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum);
            }
        }
    }
}
