using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public interface IReverbControl : IThornComponent
{
    void SetReverb(EaxEnvironment environment, float volume, float decay, float damping);

    void GetReverb(ref EaxEnvironment environment, ref float volume, ref float decay, ref float damping);
}
