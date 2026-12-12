using System.Collections.Generic;

namespace Liberty.Client.Flight;

public static class AsteroidFields
{
    public static void Create(string? file, string? zoneName)
    {
        Universe.Zone? zone = Universe.GetWritableZone(zoneName);
        if (zone == null)
        {
            GameLog.Error($"AsteroidField ({file}) linked to missing Zone ({zoneName})");
            return;
        }
        ZoneShape shape = zone.GetShape();
        if (shape != ZoneShape.Sphere && shape != ZoneShape.Ellipsoid)
        {
            GameLog.Warning(
                $"Asteroid field ({file}) hooked up to zone ({zoneName}) which is not a valid shape");
        }
        AsteroidField asteroidField = new AsteroidField();
        s_fields.Add(asteroidField);
        asteroidField.SetZone(zone);
        asteroidField.SetDetail(s_detail);
        asteroidField.Load(file);
    }

    public static void DestroyAll()
    {
        foreach (AsteroidField? asteroidField in s_fields)
        {
            asteroidField.Delete();
        }
        s_fields.Clear();
    }

    public static void Update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float deltaTime)
    {
        if (ClientConfig.IsOptionOn(ConfigOption.Asteroids))
        {
            foreach (AsteroidField? asteroidField in s_fields)
            {
                asteroidField.Update(camera, deltaTime);
            }
        }
    }

    public static void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (ClientConfig.IsOptionOn(ConfigOption.Asteroids))
        {
            foreach (AsteroidField? asteroidField in s_fields)
            {
                asteroidField.Draw(camera);
            }
        }
    }

    public static int GetCount()
    {
        return s_fields.Count;
    }

    public static List<AsteroidField> GetAll()
    {
        return s_fields;
    }

    internal static List<AsteroidField> s_fields = [];
    internal static float s_detail = 1.0f;

    internal static void SetDetail(float detail)
    {
        s_detail = detail;
        Space.SetCameraCut();
        foreach (AsteroidField? asteroidField in s_fields)
        {
            asteroidField.SetDetail(detail);
        }
    }
}
