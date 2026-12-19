using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;

namespace Liberty.Client.Flight;

public class ModelAnimations
{
    public int Count;
    public string?[] Names = [];
    public float[] Durations = [];
    public Liberty.Engine.Scene.Animation.ScriptSet? Scripts;

    public ModelAnimations() => Initialize();

    public virtual void Delete() => Release();

    public void Initialize()
    {
        Count = 0;
        Names = [];
        Durations = [];
        Scripts = null;
    }

    public void Release()
    {
        for (int scriptIndex = 0; scriptIndex < Count; scriptIndex++)
        {
            Names[scriptIndex] = null;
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
        if (scriptSet != null)
        {
            Count = scriptSet.Scripts.Count;
            Names = new string?[Count];
            Durations = new float[Count];
            int index = 0;
            foreach (string name in scriptSet.Names)
            {
                Names[index] = name;
                Durations[index++] = scriptSet.Duration(name);
            }
        }
    }

    public ScriptInstance? CreateScriptInstance(EngineInstance? rootInstance, int scriptIndex) =>
        Scripts?.CreateInstance(rootInstance, Names[scriptIndex]);

    public void ReleaseScript(ref ScriptInstance? script)
    {
        if (script != null)
        {
            script.Stop();
            script.Dispose();
            script = null;
        }
    }
}
