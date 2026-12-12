using Liberty.Client.Bases;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class EngineCharacter
{
    public const int MaxAccessories = 4;

    public const int MaxScripts = 4;

    public EngineCharacter()
    {
        Deformable = null;
        TimeScale = 1.0f;
        for (int scriptSlot = 0; scriptSlot < MaxScripts; scriptSlot++)
            Scripts[scriptSlot] = -1;
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public bool IsValid()
    {
        return Deformable != null;
    }

    public void Stop()
    {
        if (Deformable != null)
        {
            Deformable.StopMotion();
            for (int scriptSlot = 0; scriptSlot < MaxScripts; scriptSlot++)
            {
                if (Scripts[scriptSlot] != -1)
                {
                    ScriptNames[scriptSlot] = "";
                    Scripts[scriptSlot] = -1;
                }
            }
        }
    }

    public void Destroy()
    {
        Stop();
        for (int accessoryIndex = 0; accessoryIndex < MaxAccessories; accessoryIndex++)
            Accessories[accessoryIndex].Unload();
        if (Deformable != null)
        {
            RenderHost.Deformables.Destroy(Deformable);
            Deformable = null;
        }
    }

    public int GetRoot()
    {
        int root = -1;
        if (Deformable != null)
            root = Deformable.Root;
        return root;
    }

    public bool IsIdle()
    {
        uint count = 0;
        count = Deformable != null ? (uint)Deformable.GetActiveScriptCount() : count;
        return count == 0;
    }

    public bool Create(in Costume costume)
    {
        Destroy();

        BodyDescription body = new(costume);
        Deformable = body.Create();

        CostumeDescriptions? costumes = CostumeDescriptions.Get();
        for (int accessoryIndex = 0; accessoryIndex < costume.AccessoryCount; accessoryIndex++)
        {
            if (accessoryIndex >= MaxAccessories)
                break;
            AccessoryDescription? found = costumes!.FindAccessory(costume.Accessories[accessoryIndex]);
            if (found != null)
            {
                Accessory attachment = new();
                attachment.Set(found);
                Accessories[accessoryIndex].Instance = attachment.Attach(GetRoot());
                System.Collections.Generic.List<string> materials = found.GetMaterials();
                if (materials.Count != 0)
                    Accessories[accessoryIndex].LoadMaterials(materials[0], null);
            }
        }
        return Deformable != null;
    }

    public void SetFloorHeight(float height)
    {
        if (Deformable != null)
            Deformable.SetFloorHeight(height);
    }

    public void SetPosition(in Vector position)
    {
        Deformable?.SetPosition(position);
    }

    public void SetOrientation(in Matrix3 orientation)
    {
        Deformable?.SetOrientation(orientation);
    }

    public void Update(float deltaTime)
    {
        if (Deformable != null)
        {
            deltaTime *= TimeScale;
            EngineHost.Animation.UpdateInstance(GetRoot(), deltaTime);
            EngineHost.Engine.UpdateInstance(GetRoot(), global::Liberty.Engine.Scene.EngineFlags.None, deltaTime);
            if (IsIdle())
            {
                for (int scriptSlot = 0; scriptSlot < MaxScripts; scriptSlot++)
                {
                    ScriptNames[scriptSlot] = "";
                    Scripts[scriptSlot] = -1;
                }
            }
        }
    }

    public void Play(string? name, float start, float transition, float scale, global::Liberty.Engine.Scene.Animation.AnimationFlags flags)
    {
        int result = -1;
        if (name != null && name.Length != 0)
        {
            int slot = -1;
            for (int scriptSlot = 0; scriptSlot < MaxScripts; scriptSlot++)
            {
                if (Scripts[scriptSlot] == -1)
                {
                    slot = scriptSlot;
                    break;
                }
            }
            if (slot == -1)
                return;
            ScriptNames[slot] = name;
            global::Liberty.Engine.Scene.Animation.ScriptSet? set = CharacterScripts.Get()!.LoadScripts(ScriptNames[slot]);
            Scripts[slot] = Deformable?.StartMotion(set, name, start, transition, scale, 1.0f, flags, -1.0f) ?? -1;
            result = Scripts[slot] != -1 ? 0 : -1;
            if (result != 0)
            {
                GameLog.Warning(
                    $"failed to play character animation '{name}'");
            }
        }
    }

    public void Advance(float time)
    {
        while (time > 0.0f)
        {
            float step = time < 0.2f ? time : 0.2f;
            Update(step);
            time -= step;
        }
    }

    public global::Liberty.Rendering.Characters.DeformableObject? Deformable;

    public ObjectHandle[] Accessories = Arrays.New<ObjectHandle>(4);

    public string[] ScriptNames = Arrays.Text(4);

    public int[] Scripts = new int[4];

    public float TimeScale;
}
