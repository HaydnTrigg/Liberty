namespace Liberty.Engine.Thorn;

public interface IReverbControl
{
    void SetReverb(uint environment, float volume, float decay, float damping);

    void GetReverb(ref uint environment, ref float volume, ref float decay, ref float damping);
}
