using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class StarSphereModel : ObjectHandle
{
    public void Load()
    {
        if (!IsValid())
        {
            if (base.LoadModel(File, null))
            {
                Vector center;
                EngineHost.Engine.GetInstanceBoundingSphere(Instance, global::Liberty.Engine.Scene.EngineFlags.None, out _, out center);
                SetPosition(center);
                UpdateInstance();
            }

            if (!IsValid())
            {
                GameLog.Error($"couldnt create starsphere {File.GetString()}");
            }
        }
    }

    public CacheString File = new();
}
