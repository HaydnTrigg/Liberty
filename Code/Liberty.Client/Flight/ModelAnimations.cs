namespace Liberty.Client.Flight;

public class ModelAnimations
{
    public int Count;
    public string?[]? Names;
    public float[]? Durations;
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
        Names = null;
        Durations = null;
        Scripts = null;
        EnumeratedScriptSet = null;
        NextScriptIndex = 0;
    }

    public void Release()
    {
        for (int scriptIndex = 0; scriptIndex < Count; scriptIndex++)
        {
            HeapStrings.Free(ref Names![scriptIndex]);
        }
        Names = null;
        Durations = null;
        Count = 0;
        Scripts = null;
        Initialize();
    }

    public int Find(string? name)
    {
        for (int scriptIndex = 0; scriptIndex < Count; scriptIndex++)
        {
            if (string.CompareOrdinal(name, Names![scriptIndex]) == 0)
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
            EngineHost.Animation.EnumerateScripts(name => CountScript(this), scriptSet);
            Names = new string?[Count];
            Durations = new float[Count];
            NextScriptIndex = 0;
            EngineHost.Animation.EnumerateScripts(name => AddScript(name, this), EnumeratedScriptSet);
        }
        EnumeratedScriptSet = null;
        NextScriptIndex = 0;
    }

    public int CreateScriptInstance(int rootInstance, int scriptIndex)
    {
        return EngineHost.Animation.CreateScriptInstance(Scripts, rootInstance, Names![scriptIndex]);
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

    internal static void CountScript(object? context)
    {
        ((ModelAnimations)context!).Count++;
    }

    internal static void AddScript(string? name, object? context)
    {
        ModelAnimations? animations = (ModelAnimations?)context;
        HeapStrings.Copy(ref animations!.Names![animations.NextScriptIndex], name);
        animations.Durations![animations.NextScriptIndex] = EngineHost.Animation.GetDuration(animations.EnumeratedScriptSet, name);
        animations.NextScriptIndex++;
    }
}
