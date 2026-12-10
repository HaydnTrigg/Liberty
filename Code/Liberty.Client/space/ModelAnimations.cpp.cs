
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
        if (scripts != null)
        {
            DALib.Anim.ReleaseScriptSetArchetype(scripts);
            scripts = null;
        }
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

    public int set_scripts(Liberty.Engine.Scene.Animation.ScriptSet? scriptSet)
    {
        scripts = scriptSet;
        loading = scriptSet;
        if (scriptSet != null)
        {
            count = 0;
            DALib.Anim.EnumerateScripts(name => CountScript(name, this), scriptSet);
            names = new string?[count];
            durations = new float[count];
            index = 0;
            DALib.Anim.EnumerateScripts(name => AddScript(name, this), loading);
        }
        loading = null;
        index = 0;
        return count;
    }

    public int create(int root, int index)
    {
        return DALib.Anim.CreateScriptInstance(scripts, root, names![index]);
    }

    public void release_script(ref int script)
    {
        if (script != -1)
        {
            DALib.Anim.ScriptStop(script);
            DALib.Anim.ReleaseScriptInstance(script);
            script = -1;
        }
    }
}

internal static partial class ModelAnimations_cpp
{
    internal static void CountScript(string? name, object? misc)
    {
        ((ModelAnimations)misc!).count++;
    }

    internal static void AddScript(string? name, object? misc)
    {
        ModelAnimations? animations = (ModelAnimations?)misc;
        malloc_strcpy(ref animations!.names![animations.index], name);
        animations.durations![animations.index] = DALib.Anim.GetDuration(animations.loading, name);
        animations.index++;
    }
}
