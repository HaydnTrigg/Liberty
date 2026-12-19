using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Rendering.Characters;

namespace Liberty.Client.Interface;

public class EngineCharacter
{
    public const int MaxAccessories = 4;

    public const int MaxScripts = 4;

    public EngineCharacter()
    {
        TimeScale = 1.0f;
        for (int scriptSlot = 0; scriptSlot < MaxScripts; scriptSlot++)
            Scripts[scriptSlot] = null;
    }

    public virtual void Delete() => Destroy();

    public bool IsValid() => Deformable != null;

    public void Stop()
    {
        if (Deformable != null)
        {
            Deformable.StopMotion();
            for (int scriptSlot = 0; scriptSlot < MaxScripts; scriptSlot++)
            {
                if (Scripts[scriptSlot] != null)
                {
                    ScriptNames[scriptSlot] = "";
                    Scripts[scriptSlot] = null;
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

    public EngineInstance? GetRoot() => Deformable?.Root;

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

        for (int accessoryIndex = 0; accessoryIndex < costume.AccessoryCount; accessoryIndex++)
        {
            if (accessoryIndex >= MaxAccessories)
                break;
            if (CostumeDescriptions.Required.FindAccessory(costume.Accessories[accessoryIndex]) is { } found)
            {
                Accessory attachment = new();
                attachment.Set(found);
                Accessories[accessoryIndex].Instance = attachment.Attach(GetRoot());
                System.Collections.Generic.List<string> materials = found.Materials;
                if (materials.Count != 0)
                    Accessories[accessoryIndex].LoadMaterials(materials[0], null);
            }
        }
        return Deformable != null;
    }

    public void SetFloorHeight(float height) => Deformable?.SetFloorHeight(height);

    public void SetPosition(in Vector position) => Deformable?.SetPosition(position);

    public void SetOrientation(in Matrix3 orientation) => Deformable?.SetOrientation(orientation);

    public void Update(float deltaTime)
    {
        if (Deformable != null)
        {
            deltaTime *= TimeScale;
            EngineHost.Engine.Animation.UpdateInstance(GetRoot(), deltaTime);
            GetRoot()?.UpdateJoints();
            if (IsIdle())
            {
                for (int scriptSlot = 0; scriptSlot < MaxScripts; scriptSlot++)
                {
                    ScriptNames[scriptSlot] = "";
                    Scripts[scriptSlot] = null;
                }
            }
        }
    }

    public void Play(string? name, float start, float transition, float scale, AnimationOptions options)
    {
        int result = -1;
        if (name != null && name.Length != 0)
        {
            int slot = -1;
            for (int scriptSlot = 0; scriptSlot < MaxScripts; scriptSlot++)
            {
                if (Scripts[scriptSlot] == null)
                {
                    slot = scriptSlot;
                    break;
                }
            }
            if (slot == -1)
                return;
            ScriptNames[slot] = name;
            ScriptSet? set = CharacterScripts.Get().LoadScripts(ScriptNames[slot]);
            Scripts[slot] = Deformable?.StartMotion(set, name, start, transition, scale, 1.0f, options, -1.0f);
            result = Scripts[slot] != null ? 0 : -1;
            if (result != 0)
            {
                Log.Warning(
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

    public DeformableObject? Deformable;

    public readonly ObjectHandle[] Accessories = Arrays.New<ObjectHandle>(MaxAccessories);

    public readonly string[] ScriptNames = Arrays.Text(MaxScripts);

    public readonly ScriptInstance?[] Scripts = new ScriptInstance?[MaxScripts];

    public float TimeScale;
}
