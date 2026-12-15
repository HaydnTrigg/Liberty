namespace Liberty.Engine.Thorn;

public interface IScriptControl : IThornComponent
{
    bool StartScript(uint startTime);

    void UpdateScript(int deltaTime);

    void StopScript();
}
