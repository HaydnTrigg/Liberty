namespace Liberty.Client.Flight;

public enum LodLevel : short
{
    NotDrawn = -1,
    Near,
    BeyondRenderDistance,
    BeyondLodRange,
}
