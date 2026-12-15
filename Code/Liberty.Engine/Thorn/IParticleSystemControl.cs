namespace Liberty.Engine.Thorn;

public interface IParticleSystemControl : IThornComponent
{
    bool StartParticleSystem();

    void StopParticleSystem();

    void UpdateParticleSystem(uint deltaTime);

    void SetParticleSystemParameter(float parameter);

    void GetParticleSystemParameter(ref float parameter);
}
