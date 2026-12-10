
namespace Liberty.Client;

public partial class SphereObject : ObjectHandle
{
    public bool load()
    {
        if (!is_valid())
        {
            if (base.load(file, null))
            {
                float radius;
                Vector center;
                DALib.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
                set_position(center);
                update();
            }

            if (!is_valid())
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: couldnt create starsphere %s",
                    "Lancer/space/StarSphere.h", 48, file.get_string());
            }
        }

        return is_valid();
    }

    public CacheString file = new();
}

public partial class StarSphere
{
    public StarSphere()
    {
        current = 0;
        detail = 3;
    }

    public void update()
    {
        if (detail != current)
        {
            switch (detail)
            {
                case 1:
                    nebulae.load();
                    basicStars.release();
                    complexStars.release();
                    break;

                case 2:
                    nebulae.load();
                    basicStars.load();
                    complexStars.release();
                    break;

                case 3:
                    nebulae.load();
                    basicStars.release();
                    complexStars.load();
                    break;

                default:
                    nebulae.release();
                    basicStars.release();
                    complexStars.release();
                    break;
            }

            current = detail;
        }
    }

    public void read(INI_Reader ini)
    {
        basicStars.file = "";
        complexStars.file = "";
        nebulae.file = "";

        while (ini.read_value())
        {
            if (ini.is_value("basic_stars"))
            {
                basicStars.file = ini.get_value_string();
            }
            else if (ini.is_value("complex_stars"))
            {
                complexStars.file = ini.get_value_string();
            }
            else if (ini.is_value("nebulae"))
            {
                nebulae.file = ini.get_value_string();
            }
            else if (ini.is_value("file"))
            {
                complexStars.file = ini.get_value_string();
            }
        }
    }

    public void release()
    {
        nebulae.release();
        basicStars.release();
        complexStars.release();
        current = 0;
    }

    public SphereObject nebulae = new();
    public SphereObject basicStars = new();
    public SphereObject complexStars = new();
    public int current;
    public int detail;

    protected virtual void Destruct()
    {
        complexStars.Delete();
        basicStars.Delete();
        nebulae.Delete();
    }

    public void Delete() => Destruct();
}
