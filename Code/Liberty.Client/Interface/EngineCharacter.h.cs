
namespace Liberty.Client;

public partial class BodyPartDesc : global::Liberty.Rendering.Characters.DeformPartDesc, IClone<BodyPartDesc>
{
    public BodyPartDesc()
    {
        NumMeshes = 0;
        Meshes = [];
        FileName = null;
        Flags = 0;
        NumDynamicLods = uint.MaxValue;
    }

    public BodyPartDesc Clone()
    {
        BodyPartDesc copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BodyPartDesc other)
    {
        NumMeshes = other.NumMeshes;
        Meshes = other.Meshes;
        FileName = other.FileName;
        Flags = other.Flags;
        NumDynamicLods = other.NumDynamicLods;
    }
}

public partial class BodyPartMesh
{
    public string name { get; set => field = Text.Fit(value, 127); } = "";
    public global::Liberty.Rendering.Characters.DeformPartMeshDesc desc = new();
    public int type;
}

public partial class Accessory
{
    public void set(accessory? source)
    {
        mesh = source!.get_mesh() ?? "";
        characterHardpoint = source.get_character_hardpoint() ?? "";
        accessoryHardpoint = source.get_accessory_hardpoint() ?? "";
    }

    public int attach(int root)
    {
        int instance = LoadModelInstance(mesh, DALib.Data, null, 0, materials, null, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>());
        int part = -1;
        int result = -1;
        if (FindHardpoint(root, characterHardpoint, ref part))
        {
            result = DALib.Hardpoint.Connect(part, global::Liberty.Engine.Scene.PartName.Of(characterHardpoint), instance,
                global::Liberty.Engine.Scene.PartName.Of(accessoryHardpoint));
        }
        if (result != 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                "%s(%d) : *** WARNING: Accessory - connection failed! (%s)  acc_hp='%s'  obj_hp='%s'\n", "Lancer/Interface/EngineCharacter.h",
                90, mesh, accessoryHardpoint, characterHardpoint);
        }
        return instance;
    }

    public string mesh { get; set => field = Text.Fit(value, 127); } = "";
    public string accessoryHardpoint { get; set => field = Text.Fit(value, 63); } = "";
    public string characterHardpoint { get; set => field = Text.Fit(value, 63); } = "";
    public StdVector<Archetype_Client.MaterialLibRef> materials = new();
}

public partial class BodyDesc : global::Liberty.Rendering.Characters.DeformDesc
{
    public const int MAX_PARTS = 8;

    public BodyDesc(in Costume costume)
    {
        NumParts = 0;
        Parts = partDescs;
        add_part(0, costume.body);
        add_part(1, costume.head);
        add_part(2, costume.leftHand);
        add_part(3, costume.rightHand);
    }

    public void add_part(int type, uint id)
    {
        CostumeDescriptions? costumes = GetCostumeDescriptions();
        if (id != 0)
            add(type, costumes!.get_part_mesh(type, id));
    }

    public void add(int type, string? mesh)
    {
        if (NumParts < MAX_PARTS)
        {
            int index = NumParts;
            NumParts++;
            if (type == 0 && index != 0)
            {
                shift();
                index = 0;
            }
            set(index, type, mesh);
        }
    }

    public void set(int index, int type, string? mesh)
    {
        meshes[index].name = mesh ?? "";
        meshes[index].desc.MeshParent = DALib.Data;
        meshes[index].desc.MeshName = meshes[index].name;
        partDescs[index].Meshes = [meshes[index].desc];
        partDescs[index].NumMeshes = 1;
        partDescs[index].FileName = null;
        partDescs[index].Flags = global::Liberty.Rendering.Characters.DeformPartDesc.SkipHighLods;
        meshes[index].type = type;
    }

    public void shift()
    {
        for (int i = MAX_PARTS - 1; i > 0; i--)
        {
            meshes[i].name = meshes[i - 1].name;
            meshes[i].type = meshes[i - 1].type;
            meshes[i].desc.MeshParent = meshes[i - 1].desc.MeshParent;
            meshes[i].desc.MeshName = meshes[i - 1].desc.MeshName;
            meshes[i].desc.LodFraction = meshes[i - 1].desc.LodFraction;
            partDescs[i].CopyFrom(partDescs[i - 1]);
            partDescs[i].Meshes = [meshes[i].desc];
            meshes[i].desc.MeshName = meshes[i].name;
        }
    }

    public global::Liberty.Rendering.Characters.DeformableObject? create()
    {
        global::Liberty.Rendering.Characters.DeformableObject? handle = null;
        if (NumParts != 0)
        {
            MaterialLibEntry?[] libs = new MaterialLibEntry?[MAX_PARTS];
            for (int i = 0; i < NumParts; i++)
                libs[i] = MaterialLib_Load(Parts[i].Meshes[0].MeshName, true, -1);
            handle = ClientDALib.Deform!.Create(Parts[..NumParts]);
            if (handle == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                    "%s(%d) : *** WARNING: BodyDesc - failed to create deformable with %d parts\n", "Lancer/Interface/EngineCharacter.h",
                    188, NumParts);
                handle = null;
            }
            for (int i = 0; i < NumParts; i++)
                MaterialLib_Release(ref libs[i]);
        }
        return handle;
    }

    public BodyPartDesc[] partDescs = Arrays.New<BodyPartDesc>(8);
    public BodyPartMesh[] meshes = Arrays.New<BodyPartMesh>(8);
}

public partial class EngineCharacter
{
    public const int MAX_ACCESSORIES = 4;
    public const int MAX_SCRIPTS = 4;

    public EngineCharacter()
    {
        deformable = null;
        timeScale = 1.0f;
        for (int i = 0; i < MAX_SCRIPTS; i++)
            scripts[i] = -1;
    }

    protected virtual void Destruct()
    {
        destroy();
    }

    public void Delete() => Destruct();

    public bool is_valid()
    {
        return deformable != null;
    }

    public void stop()
    {
        if (deformable != null)
        {
            deformable.StopMotion();
            for (int i = 0; i < MAX_SCRIPTS; i++)
            {
                if (scripts[i] != -1)
                {
                    scriptNames[i] = "";
                    scripts[i] = -1;
                }
            }
        }
    }

    public void destroy()
    {
        stop();
        for (int i = 0; i < MAX_ACCESSORIES; i++)
            accessories[i].release();
        if (deformable != null)
        {
            ClientDALib.Deform!.Destroy(deformable);
            deformable = null;
        }
    }

    public int get_root()
    {
        int root = -1;
        if (deformable != null)
            root = deformable.Root;
        return root;
    }

    public Transform get_transform()
    {
        return DALib.Engine.GetTransform(get_root());
    }

    public bool is_idle()
    {
        uint count = 0;
        count = deformable != null ? (uint)deformable.GetNumActiveScripts() : count;
        return count == 0;
    }

    public bool create(in Costume costume)
    {
        destroy();

        BodyDesc body = new(costume);
        deformable = body.create();

        CostumeDescriptions? costumes = GetCostumeDescriptions();
        for (int i = 0; i < costume.accessories; i++)
        {
            if (i >= MAX_ACCESSORIES)
                break;
            accessory? found = costumes!.find_accessory(costume.accessory[i]);
            if (found != null)
            {
                Accessory desc = new();
                desc.set(found);
                accessories[i].instance = desc.attach(get_root());
                StdList<string> materials = found.get_materials();
                if (!materials.empty())
                    accessories[i].load_materials(materials.front(), null);
            }
        }
        return deformable != null;
    }

    public void set_floor_height(float height)
    {
        if (deformable != null)
            deformable.SetFloorHeight(height);
    }

    public void set_position(in Vector position)
    {
        deformable?.SetPosition(position);
    }

    public void set_orientation(in Matrix3 orientation)
    {
        deformable?.SetOrientation(orientation);
    }

    public void update(float dt)
    {
        if (deformable != null)
        {
            dt *= timeScale;
            DALib.Anim.UpdateInstance(get_root(), dt);
            DALib.Engine.UpdateInstance(get_root(), global::Liberty.Engine.Scene.EngineFlags.None, dt);
            if (is_idle())
            {
                for (int i = 0; i < MAX_SCRIPTS; i++)
                {
                    scriptNames[i] = "";
                    scripts[i] = -1;
                }
            }
        }
    }

    public bool play(string? name, float start, float transition, float scale, uint flags)
    {
        int result = -1;
        transform = get_transform();
        if (name != null && name.Length != 0)
        {
            int slot = -1;
            for (int i = 0; i < MAX_SCRIPTS; i++)
            {
                if (scripts[i] == -1)
                {
                    slot = i;
                    break;
                }
            }
            if (slot == -1)
                return false;
            scriptNames[slot] = Text.Fit(name, 127);
            global::Liberty.Engine.Scene.Animation.ScriptSet? set = CharacterInfo_GetManager()!.load_scripts(scriptNames[slot]);
            scripts[slot] = deformable?.StartMotion(set, name, start, transition, scale, 1.0f, flags, -1.0f) ?? -1;
            result = scripts[slot] != -1 ? 0 : -1;
            if (result != 0)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                    "%s(%d) : *** WARNING: failed to play character animation '%s'\n", "Lancer/Interface/EngineCharacter.h", 366, name);
            }
        }
        return result == 0;
    }

    public void advance(float time)
    {
        while (time > 0.0f)
        {
            float dt = time < 0.2f ? time : 0.2f;
            update(dt);
            time -= dt;
        }
    }

    public global::Liberty.Rendering.Characters.DeformableObject? deformable;
    public ObjectHandle[] accessories = Arrays.New<ObjectHandle>(4);
    public string[] scriptNames = Arrays.Text(4);
    public int[] scripts = new int[4];
    public float timeScale;
    public Transform transform = Transform.Identity;
}
