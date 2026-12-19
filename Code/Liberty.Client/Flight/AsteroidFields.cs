using System.Collections.Generic;
using Liberty.Engine.Cameras;

namespace Liberty.Client.Flight;

public static class AsteroidFields
{
    public static void Create(string? file, string? zoneName)
    {
        if (Universe.GetWritableZone(zoneName) is not { } zone)
        {
            Log.Error($"AsteroidField ({file}) linked to missing Zone ({zoneName})");
            return;
        }
        ZoneShape shape = zone.GetShape();
        if (shape != ZoneShape.Sphere && shape != ZoneShape.Ellipsoid)
        {
            Log.Warning(
                $"Asteroid field ({file}) hooked up to zone ({zoneName}) which is not a valid shape");
        }
        AsteroidField asteroidField = new AsteroidField();
        All.Add(asteroidField);
        asteroidField.SetZone(zone);
        asteroidField.SetDetail(s_detail);
        asteroidField.Load(file);
    }

    public static void DestroyAll()
    {
        foreach (AsteroidField? asteroidField in All)
        {
            asteroidField.Delete();
        }
        All.Clear();
    }

    public static void Update(IRenderCamera camera, float deltaTime)
    {
        if (ClientConfig.IsOptionOn(ConfigOption.Asteroids))
        {
            foreach (AsteroidField? asteroidField in All)
            {
                asteroidField.Update(camera, deltaTime);
            }
        }
    }

    public static void Draw(IRenderCamera camera)
    {
        if (ClientConfig.IsOptionOn(ConfigOption.Asteroids))
        {
            foreach (AsteroidField? asteroidField in All)
            {
                asteroidField.Draw(camera);
            }
        }
    }

    public static int GetCount() => All.Count;

    public static List<AsteroidField> All { get; internal set; } = [];
    internal static float s_detail = 1.0f;

    internal static void SetDetail(float detail)
    {
        s_detail = detail;
        Space.SetCameraCut();
        foreach (AsteroidField? asteroidField in All)
        {
            asteroidField.SetDetail(detail);
        }
    }
}
