using Liberty.Game.Common;

namespace Liberty.Client.Flight;

public interface IPlanetRing
{
    void Load(string? file, string? zone);

    void Unload();

    void Update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float seconds);

    void DrawPiece(global::Liberty.Engine.Cameras.IRenderCamera camera, int piece);

    void DrawClouds(global::Liberty.Engine.Cameras.IRenderCamera camera);

    int GetPieceCount();

    Vector? GetPiecePosition(int piece);

    float GetPieceRadius(int piece);

    Universe.Zone? GetZone();

    void SetIntensity(float intensity);


    void Delete();

    Universe.Zone RequiredZone { get; }
}
