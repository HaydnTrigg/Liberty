
namespace Liberty.Client;
using static Liberty.Client.ModelAnimations_cpp;

public partial class ModelAnimations
{
    public ModelAnimations()
    {
        init();
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public void init()
    {
        count = 0;
        names = null;
        durations = null;
        scripts = null;
        loading = null;
        index = 0;
    }

    public void release()
    {
        for (int i = 0; i < count; i++)
        {
            malloc_strfree(ref names![i]);
        }
        names = null;
        durations = null;
        count = 0;
        scripts = null;
        init();
    }

    public int find(string? name)
    {
        for (int i = 0; i < count; i++)
        {
            if (string.CompareOrdinal(name, names![i]) == 0)
            {
                return i;
            }
        }
        return -1;
    }

    public void set_scripts(Liberty.Engine.Scene.Animation.ScriptSet? scriptSet)
    {
        scripts = scriptSet;
        loading = scriptSet;
        if (scriptSet != null)
        {
            count = 0;
            EngineHost.Anim.EnumerateScripts(name => CountScript(this), scriptSet);
            names = new string?[count];
            durations = new float[count];
            index = 0;
            EngineHost.Anim.EnumerateScripts(name => AddScript(name, this), loading);
        }
        loading = null;
        index = 0;
    }

    public int create(int root, int index)
    {
        return EngineHost.Anim.CreateScriptInstance(scripts, root, names![index]);
    }

    public void release_script(ref int script)
    {
        if (script != -1)
        {
            EngineHost.Anim.ScriptStop(script);
            EngineHost.Anim.ReleaseScriptInstance(script);
            script = -1;
        }
    }
}

internal static partial class ModelAnimations_cpp
{
    internal static void CountScript(object? context)
    {
        ((ModelAnimations)context!).count++;
    }

    internal static void AddScript(string? name, object? context)
    {
        ModelAnimations? animations = (ModelAnimations?)context;
        malloc_strcpy(ref animations!.names![animations.index], name);
        animations.durations![animations.index] = EngineHost.Anim.GetDuration(animations.loading, name);
        animations.index++;
    }
}
