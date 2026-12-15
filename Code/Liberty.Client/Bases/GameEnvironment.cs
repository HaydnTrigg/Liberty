namespace Liberty.Client.Bases;

public abstract class GameEnvironment
{
    public abstract GameEnvironmentKind GetKind();

    public abstract void Init();

    public abstract void Shutdown();

    public abstract void RefreshView(uint width, uint height);

    public abstract bool Enter(bool skipArrival);

    public abstract void Leave();

    public abstract GameState Update(float deltaTime);
}
