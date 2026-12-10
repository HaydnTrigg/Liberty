
namespace Liberty.Client;

public interface ISoundSource : IRefCounted
{
    new void AddRef();
    new void Release();

    void Start();

    uint GetStartTime();

    bool IsOn();

    bool Is3D();

    bool IsLooping();

    int GetArchetype();

    bool GetAttenuation(out float attenuation);

    bool GetFrequency(out float frequency);

    bool GetPan(out int pan);

    bool GetPosition(out Vector position);

    bool GetMinDistance(out float distance);

    bool GetMaxDistance(out float distance);

    bool GetConeAngles(out uint inside, out uint outside);

    bool GetConeOrientation(out Vector orientation);

    bool GetConeOutsideAttenuation(out float attenuation);

    bool GetVelocity(out Vector velocity);

    bool GetReverbMix(out float mix);

    bool GetSoundMode(out int mode);

    bool GetApplyMode(out int mode);
}
