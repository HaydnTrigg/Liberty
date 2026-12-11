using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class OwnerVector<T> where T : class, new()
{
    public OwnerVector()
    {
        items.Clear();
    }

    public void clear()
    {
        items.Clear();
    }

    public int count()
    {
        return items.Count;
    }

    public T? this[int i] { get => items[i]; }

    public List<T?> items = [];
}

public partial class RoomData
{
    public RoomCameraInfo? get_camera_info()
    {
        return camera;
    }

    public uint baseID;
    public uint roomID;
    public bool loaded;
    public string? nickname;
    public string? iniFile;
    public string?[] scripts = new string?[32];
    public bool[] scriptLoops = new bool[32];
    public int numScripts;
    public string? goodscartScript;
    public uint goodscartID;
    public ID_String music = new();
    public ID_String ambientSound = new();
    public bool musicLooped;
    public bool ambientSoundLooped;
    public Vector ambientColor;
    public bool hasShadowSource;
    public bool hasGlareSource;
    public bool glareSourceDirectional;
    public Vector glareSourcePosition;
    public Vector glareSourceDirection;
    public OwnerVector<RoomCameraInfo> cameras = new();
    public OwnerVector<RoomLightInfo> lights = new();
    public OwnerVector<RoomPropInfo> props = new();
    public OwnerVector<SetpointInfo> setpoints = new();
    public OwnerVector<CharPlaceInfo> placements = new();
    public OwnerVector<ShipPlaceInfo> shipPlacements = new();
    public OwnerVector<RoomButtonInfo> hotspots = new();
    public OwnerVector<FlashLightSetInfo> flashlightSets = new();
    public OwnerVector<AmbientScriptInfo> ambientScripts = new();
    public string? cameraName;
    public RoomCameraInfo camera = new();
}

public partial class OwnerVector<T>
{
    public void destroy()
    {
        for (uint i = 0; i < (uint)items.Count; i++)
        {
            switch (items[(int)i])
            {
                case RoomLightInfo item:
                    item.Delete();
                    break;
                case RoomPropInfo item:
                    item.Delete();
                    break;
                case SetpointInfo item:
                    item.Delete();
                    break;
                case CharPlaceInfo item:
                    item.Delete();
                    break;
                case ShipPlaceInfo item:
                    item.Delete();
                    break;
                case RoomButtonInfo item:
                    item.Delete();
                    break;
                case FlashLightSetInfo item:
                    item.Delete();
                    break;
                case AmbientScriptInfo item:
                    item.Delete();
                    break;
            }
            items[(int)i] = null;
        }
        items.Clear();
    }

    public T? add()
    {
        T item = new T();
        items.Add(item);
        return item;
    }
}
