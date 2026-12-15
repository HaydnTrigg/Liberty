namespace Liberty.Client.Flight;

public class ModelAnimations
{
    public int Count;
    public string?[] Names = [];
    public float[] Durations = [];
    public Liberty.Engine.Scene.Animation.ScriptSet? Scripts;
    public Liberty.Engine.Scene.Animation.ScriptSet? EnumeratedScriptSet;
    public int NextScriptIndex;

    public ModelAnimations()
    {
        Initialize();
    }

    protected virtual void Destruct()
    {
        Release();
    }

    public void Delete() => Destruct();

    public void Initialize()
    {
        Count = 0;
        Names = [];
        Durations = [];
        Scripts = null;
        EnumeratedScriptSet = null;
        NextScriptIndex = 0;
    }

    public void Release()
    {
        for (int scriptIndex = 0; scriptIndex < Count; scriptIndex++)
        {
            HeapStrings.Free(ref Names[scriptIndex]);
        }
        Names = [];
        Durations = [];
        Count = 0;
        Scripts = null;
        Initialize();
    }

    public int Find(string? name)
    {
        for (int scriptIndex = 0; scriptIndex < Count; scriptIndex++)
        {
            if (string.CompareOrdinal(name, Names[scriptIndex]) == 0)
            {
                return scriptIndex;
            }
        }
        return -1;
    }

    public void SetScripts(Liberty.Engine.Scene.Animation.ScriptSet? scriptSet)
    {
        Scripts = scriptSet;
        EnumeratedScriptSet = scriptSet;
        if (scriptSet != null)
        {
            Count = 0;
            EngineHost.Animation.EnumerateScripts(_ => Count++, scriptSet);
            Names = new string?[Count];
            Durations = new float[Count];
            NextScriptIndex = 0;
            EngineHost.Animation.EnumerateScripts(AddScript, EnumeratedScriptSet);
        }
        EnumeratedScriptSet = null;
        NextScriptIndex = 0;
    }

    public int CreateScriptInstance(int rootInstance, int scriptIndex)
    {
        return EngineHost.Animation.CreateScriptInstance(Scripts, rootInstance, Names[scriptIndex]);
    }

    public void ReleaseScript(ref int script)
    {
        if (script != -1)
        {
            EngineHost.Animation.ScriptStop(script);
            EngineHost.Animation.ReleaseScriptInstance(script);
            script = -1;
        }
    }

    private void AddScript(string name)
    {
        HeapStrings.Copy(ref Names[NextScriptIndex], name);
        Durations[NextScriptIndex] = EngineHost.Animation.GetDuration(EnumeratedScriptSet, name);
        NextScriptIndex++;
    }
}
