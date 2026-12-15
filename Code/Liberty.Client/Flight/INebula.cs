using Liberty.Game.Common;

namespace Liberty.Client.Flight;

public interface INebula
{
    void Load(string file, string zone);

    void Unload();

    void Update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float seconds);

    void DrawFog(global::Liberty.Engine.Cameras.IRenderCamera camera);

    void DrawExterior(global::Liberty.Engine.Cameras.IRenderCamera camera);

    void DrawInterior(global::Liberty.Engine.Cameras.IRenderCamera camera);

    void DrawZoneShell(global::Liberty.Engine.Cameras.IRenderCamera camera);

    void DrawClouds(global::Liberty.Engine.Cameras.IRenderCamera camera);

    float GetImmersion(in Vector position);

    float GetFogAmount();

    float GetSunBurnthroughIntensity();

    float GetSunBurnthroughScaler();

    Vector GetColor();

    Vector GetFlashingFogColor();

    float GetFogStart();

    float GetFogEnd(in Vector position);

    float GetFadeDistance();

    float GetFarClip();

    global::Liberty.Client.Common.Rgb? GetAmbient();

    Universe.Zone? GetZone();

    void SetDetail(float detail);


    void Delete();

    Universe.Zone RequiredZone { get; }
}
