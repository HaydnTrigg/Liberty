using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class StarSphere
{
    public StarSphere()
    {
        LoadedDetail = 0;
        WantedDetail = 3;
    }

    public void Update()
    {
        if (WantedDetail != LoadedDetail)
        {
            switch (WantedDetail)
            {
                case 1:
                    Nebulae.Load();
                    BasicStars.Unload();
                    ComplexStars.Unload();
                    break;

                case 2:
                    Nebulae.Load();
                    BasicStars.Load();
                    ComplexStars.Unload();
                    break;

                case 3:
                    Nebulae.Load();
                    BasicStars.Unload();
                    ComplexStars.Load();
                    break;

                default:
                    Nebulae.Unload();
                    BasicStars.Unload();
                    ComplexStars.Unload();
                    break;
            }

            LoadedDetail = WantedDetail;
        }
    }

    public void Read(IniFileReader ini)
    {
        BasicStars.File = "";
        ComplexStars.File = "";
        Nebulae.File = "";

        while (ini.ReadValue())
        {
            if (ini.IsValue("basic_stars"))
            {
                BasicStars.File = ini.GetValueString();
            }
            else if (ini.IsValue("complex_stars"))
            {
                ComplexStars.File = ini.GetValueString();
            }
            else if (ini.IsValue("nebulae"))
            {
                Nebulae.File = ini.GetValueString();
            }
            else if (ini.IsValue("file"))
            {
                ComplexStars.File = ini.GetValueString();
            }
        }
    }

    public void Release()
    {
        Nebulae.Unload();
        BasicStars.Unload();
        ComplexStars.Unload();
        LoadedDetail = 0;
    }

    public StarSphereModel Nebulae = new();

    public StarSphereModel BasicStars = new();

    public StarSphereModel ComplexStars = new();

    public int LoadedDetail;

    public int WantedDetail;

    public void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Background))
        {
            return;
        }

        Update();

        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer? appearance = RenderHost.Appearance;
        if (appearance == null)
        {
            return;
        }
        if (BasicStars.IsValid())
        {
            appearance.RenderStarsphere(Require(camera), BasicStars.Instance);
        }
        if (ComplexStars.IsValid())
        {
            appearance.RenderStarsphere(Require(camera), ComplexStars.Instance);
        }
        if (Nebulae.IsValid())
        {
            appearance.RenderStarsphere(Require(camera), Nebulae.Instance);
        }
    }
}
