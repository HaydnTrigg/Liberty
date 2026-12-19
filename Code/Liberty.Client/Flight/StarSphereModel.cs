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
                Vector center = default;
                Instance?.GetBoundingSphere(out _, out center);
                SetPosition(center);
                UpdateInstance();
            }

            if (!IsValid())
            {
                Log.Error($"couldnt create starsphere {File.GetString()}");
            }
        }
    }

    public CacheString File = new();
}
