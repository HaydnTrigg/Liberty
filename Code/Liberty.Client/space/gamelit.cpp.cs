
namespace Liberty.Client;
using static Liberty.Client.gamelit_cpp;

public static partial class Light
{
    public partial class AnimFrame : IClone<AnimFrame>
    {
        public float time;
        public global::Liberty.Client.RGB color;
        public float range;
        public int last;

        public AnimFrame Clone()
        {
            AnimFrame copy = new AnimFrame();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(AnimFrame other)
        {
            time = other.time;
            color = other.color;
            range = other.range;
            last = other.last;
        }
    }

    public partial class AnimationArch
    {
        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public Light.AnimFrame[]? get_buffer()
        {
            if (!buffers.empty())
            {
                Light.AnimFrame[]? buffer = buffers.front();
                buffers.erase(buffers.begin());
                return buffer;
            }
            return Arrays.New<Light.AnimFrame>(frames.size());
        }

        public void give_back(Light.AnimFrame[]? buffer)
        {
            buffers.push_back(buffer);
        }

        public string name { get; set => field = Text.Fit(value, 31); } = "";
        public StdVector<Light.AnimFrame> frames = new(() => new Light.AnimFrame());
        public StdVector<Light.AnimFrame[]?> buffers = new();
    }
}

public partial class LightTree
{
    public partial class Entry : IClone<Entry>
    {
        public LightTree.Entry? next;
        public GameLight? light;
        public int x;
        public int z;
        public int radius;

        public Entry Clone()
        {
            Entry copy = new Entry();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Entry other)
        {
            next = other.next;
            light = other.light;
            x = other.x;
            z = other.z;
            radius = other.radius;
        }
    }

    public partial class Node
    {
        public LightTree.Node?[] child = new LightTree.Node?[4];
        public LightTree.Entry? entries;
        public int x;
        public int z;
        public int half;
    }

    public LightTree()
    {
        size = 36000;
        clear();
    }

    public void clear()
    {
        root.child[0] = null;
        root.child[1] = null;
        root.child[2] = null;
        root.child[3] = null;
        root.entries = null;
        root.x = 0;
        root.z = 0;
        root.half = size / 2;

        freeEntries = null;
        for (int i = 0; i < 256; i++)
        {
            entries[i].next = freeEntries;
            freeEntries = entries[i];
        }

        freeNodes = null;
        for (int i = 0; i < 256; i++)
        {
            nodes[i].child[0] = freeNodes;
            freeNodes = nodes[i];
        }
    }

    public LightTree.Node? new_node()
    {
        LightTree.Node? node = freeNodes;
        if (node != null)
        {
            freeNodes = node.child[0];
            node.child[0] = null;
            node.child[1] = null;
            node.child[2] = null;
            node.child[3] = null;
            node.entries = null;
        }
        return node;
    }

    public LightTree.Node? get_child(LightTree.Node? node, int index, int dx, int dz)
    {
        LightTree.Node? child = node!.child[index];
        if (child == null)
        {
            child = new_node();
            if (child == null)
            {
                return null;
            }
            node.child[index] = child;
            child.half = node.half / 2;
            child.x = node.x + dx * child.half;
            child.z = node.z + dz * child.half;
        }
        return child;
    }

    public void insert(LightTree.Node? node, LightTree.Entry entry)
    {
        if (node!.half >= entry.radius)
        {
            int radius = entry.radius;
            int dx = entry.x - node.x;
            int dz = entry.z - node.z;
            if (dx < radius)
            {
                if (dz < radius)
                {
                    LightTree.Node? child = get_child(node, 1, -1, -1);
                    if (child != null)
                    {
                        insert(child, entry);
                    }
                }
                if (-dz < radius)
                {
                    LightTree.Node? child = get_child(node, 3, -1, 1);
                    if (child != null)
                    {
                        insert(child, entry);
                    }
                }
            }
            if (-dx < radius)
            {
                if (dz < radius)
                {
                    LightTree.Node? child = get_child(node, 0, 1, -1);
                    if (child != null)
                    {
                        insert(child, entry);
                    }
                }
                if (-dz < radius)
                {
                    LightTree.Node? child = get_child(node, 2, 1, 1);
                    if (child != null)
                    {
                        insert(child, entry);
                    }
                }
            }
        }
        else
        {
            LightTree.Entry? e = freeEntries;
            if (e != null)
            {
                freeEntries = e.next;
                e.CopyFrom(entry);
                e.next = node.entries;
                node.entries = e;
            }
        }
    }

    public int collect(global::System.Span<LightTree.Node?> found, LightTree.Node? node, LightTree.Entry area)
    {
        if (node == null)
        {
            return 0;
        }

        int count = 0;
        if (node.entries != null)
        {
            found[count++] = node;
        }

        int dx = area.x - node.x;
        int dz = area.z - node.z;
        int radius = area.radius;
        if (dx < radius)
        {
            if (dz < radius)
            {
                count += collect(found.Slice(count), node.child[1], area);
            }
            if (-dz < radius)
            {
                count += collect(found.Slice(count), node.child[3], area);
            }
        }
        if (-dx < radius)
        {
            if (dz < radius)
            {
                count += collect(found.Slice(count), node.child[0], area);
            }
            if (-dz < radius)
            {
                count += collect(found.Slice(count), node.child[2], area);
            }
        }
        return count;
    }

    public LightTree.Entry[] entries = Arrays.New<LightTree.Entry>(256);
    public LightTree.Entry? freeEntries;
    public LightTree.Node[] nodes = Arrays.New<LightTree.Node>(256);
    public LightTree.Node? freeNodes;
    public LightTree.Node root = new();
    public int size;
}

public partial class GameLightList
{
    public GameLightList()
    {
        count = 0;
        head = null;
        tail = null;
    }

    public void add(GameLight? light)
    {
        light!.prev = tail;
        if (tail != null)
        {
            tail.next = light;
        }
        else
        {
            head = light;
        }
        tail = light;
        light.next = null;
        count++;
    }

    public void remove(GameLight? light)
    {
        if (light!.prev == null)
        {
            head = light.next;
            if (head != null)
            {
                head.prev = null;
            }
            else
            {
                tail = null;
            }
        }
        else if (light.next == null)
        {
            tail = light.prev;
            if (tail != null)
            {
                tail.next = null;
            }
        }
        else
        {
            light.prev.next = light.next;
            light.next.prev = light.prev;
        }
        light.next = null;
        light.prev = null;
        count--;
    }

    public bool traverse(ref GameLight? light)
    {
        light = light != null ? light.next : head;
        return light != null;
    }
}

public partial class GameLightAnimation
{
    public void start(Light.AnimationArch? animation, float lightRange, float rangeScale, float timeScale, float startTime)
    {
        stop();

        arch = animation;
        frames = arch!.get_buffer();
        count = arch.frames.size();
        for (int i = 0; i < count; i++)
        {
            frames![i].CopyFrom(arch.frames[i]);
            frames[i].time *= timeScale;
            frames[i].range *= rangeScale;
        }

        time = startTime;
        range = lightRange;
        frame = 0;
        if (frames![count - 1].time <= time)
        {
            frame = -1;
            return;
        }
        for (int i = 0; i < count; i++)
        {
            if (frames[i].time < time)
            {
                frame = i;
            }
        }
    }

    public void update(float seconds, GameLight? light)
    {
        if (frames == null || frame < 0)
        {
            return;
        }

        time += seconds;
        if (time >= frames[count - 1].time)
        {
            frame = -1;
        }
        else
        {
            for (int i = frame; i < count; i++)
            {
                if (time > frames[i].time)
                {
                    frame = i;
                }
            }
        }

        if (frame != -1)
        {
            if (frame + 1 >= count)
            {
                return;
            }
            Light.AnimFrame from = frames[frame];
            Light.AnimFrame to = frames[frame + 1];
            float t = (time - from.time) / (to.time - from.time);
            RGB color = from.color;
            color.r = (byte)FloatToInt(color.r + (to.color.r - from.color.r) * t);
            color.g = (byte)FloatToInt(color.g + (to.color.g - from.color.g) * t);
            color.b = (byte)FloatToInt(color.b + (to.color.b - from.color.b) * t);
            light!.set_color(color);
            light.set_falloff((from.range + (to.range - from.range) * t) * range);
        }
        else if (frames[count - 1].last == -1)
        {
            light!.stop_animation();
        }
        else
        {
            light!.set_color(frames[count - 1].color);
            light.set_falloff(frames[count - 1].range * range);
        }
    }

    public void stop()
    {
        if (arch != null)
        {
            arch.give_back(frames);
            frames = null;
            arch = null;
        }
    }
}

public partial class GameLight
{
    public GameLight() : base(INVALID)
    {
        refs = 1;
        instance = -1;
        velocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    protected override void Destruct()
    {
        anim.stop();
        base.Destruct();
    }

    public override bool enable()
    {
        bool enabled = on;
        if (!enabled)
        {
            enabled = base.enable();
            if (enabled)
            {
                lights.add(this);
                refs++;
            }
        }
        return enabled;
    }

    public override void disable()
    {
        if (on)
        {
            base.disable();
            lights.remove(this);
            release();
        }
    }

    public void set_velocity(in Vector v)
    {
        velocity = v;
    }

    public void attach(int index, in Transform t)
    {
        instance = index;
        offset = t;
        set_transform(DALib.Engine.GetTransform(instance) * offset);
        velocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    public virtual void update(float seconds)
    {
        if (on)
        {
            if (instance != -1)
            {
                set_transform(DALib.Engine.GetTransform(instance) * offset);
            }
            else
            {
                set_position(transform.Translation + velocity * seconds);
            }
            if (anim.frames != null)
            {
                anim.update(seconds, this);
            }
        }
    }

    public bool play(Light.AnimationArch? arch, float rangeScale, float timeScale, float time)
    {
        if (arch == null || arch.frames.empty())
        {
            return false;
        }
        anim.start(arch, get_range(), rangeScale, timeScale, time);
        bool playing = anim.frames != null;
        if (playing)
        {
            refs++;
        }
        return playing;
    }

    public void stop_animation()
    {
        if (anim.frames != null)
        {
            anim.stop();
            disable();
            release();
        }
    }

    public void read(INI_Reader ini)
    {
        while (ini.read_value())
        {
            string? value = ini.get_value_string();
            string? name = ini.get_name_ptr();
            base.read(name, value);
        }
        enable();
    }

    public int addref()
    {
        return ++refs;
    }

    public int release()
    {
        int result = --refs;
        if (result <= 0)
        {
            Delete();
        }
        return result;
    }
}

public static partial class Light
{
    public static void LoadAnimations(string? file)
    {
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("LightAnim"))
            {
                continue;
            }

            AnimationArch arch = new AnimationArch();
            while (ini.read_value())
            {
                if (ini.is_value("name"))
                {
                    arch.name = ini.get_value_string() ?? "";
                }
                else if (ini.is_value("frame"))
                {
                    AnimFrame frame = new AnimFrame();
                    frame.time = (float)ini.value_num(0);
                    frame.color.r = (byte)DoubleToInt(ini.value_num(1));
                    frame.color.g = (byte)DoubleToInt(ini.value_num(2));
                    frame.color.b = (byte)DoubleToInt(ini.value_num(3));
                    frame.range = (float)ini.value_num(4);
                    if (frame.range <= 0.0f)
                    {
                        frame.range = 0.01f;
                    }
                    frame.last = 0;
                    arch.frames.push_back(frame);
                }
            }
            if (!arch.frames.empty())
            {
                arch.frames.back().last = -1;
            }
            animations.push_back(arch);
        }
    }

    public static void FreeAnimations()
    {
        animations.clear();
    }

    public static Light.AnimationArch? FindAnimation(string? name)
    {
        foreach (AnimationArch arch in animations)
        {
            if (CRuntime.StrICmp(arch.name, name) == 0)
            {
                return arch;
            }
        }
        return null;
    }
}

public static partial class Globals
{
    public static GameLight? GameLight_Create(in Vector position, global::Liberty.Client.RGB color, float range)
    {
        GameLight? light = new GameLight();
        light.set_type(EngineLight.POINT, true);
        light.set_position(position);
        light.set_color(color);
        light.set_falloff(range);
        if (!light.enable())
        {
            light.release();
            light = null;
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Could not load light of range %g", "Lancer/space/gamelit.cpp", 563,
                (double)range);
        }
        return light;
    }

    public static void GameLight_ShrinkHeap()
    {
    }

    public static void GameLight_UpdateAll(float seconds)
    {
        GameLight? next;
        for (GameLight? light = GameLight.lights.head; light != null; light = next)
        {
            next = light.next;
            light.update(seconds);
        }
    }

    public static void GameLight_ReleaseAll()
    {
        GameLight? next;
        for (GameLight? light = GameLight.lights.head; light != null; light = next)
        {
            next = light.next;
            light.disable();
        }
    }

    public static void GameLight_Restart()
    {
        GameLightList held = new GameLightList();
        GameLight? next;
        for (GameLight? light = GameLight.lights.head; light != null; light = next)
        {
            next = light.next;
            light.addref();
            light.stop_animation();
            light.disable();
            if (light.release() != 0)
            {
                held.add(light);
            }
        }
        for (GameLight? light = held.head; light != null; light = next)
        {
            next = light.next;
            held.remove(light);
            light.enable();
        }
    }

    public static void GameLight_BuildTree()
    {
        tree.size = 200000;
        tree.clear();

        GameLight? light = null;
        while (GameLight.lights.traverse(ref light))
        {
            if (light!.on)
            {
                LightTree.Entry entry = new LightTree.Entry();
                entry.next = null;
                entry.light = light;
                entry.x = FloatToInt(light.transform.Translation.X);
                entry.z = FloatToInt(light.transform.Translation.Z);
                entry.radius = FloatToInt(light.light.Range);
                tree.insert(tree.root, entry);
            }
        }
    }

    public static void GameLight_ClearTree()
    {
        tree.clear();
    }

    public static int GameLight_Find(global::System.Span<EngineLight?> lights, int max, in Vector position, float radius, bool all)
    {
        LightTree.Entry?[] entries = new LightTree.Entry?[256];
        LightTree.Node?[] found = new LightTree.Node?[257];
        int count = 0;

        LightTree.Entry area = new LightTree.Entry();
        area.x = FloatToInt(position.X);
        area.z = FloatToInt(position.Z);
        area.radius = FloatToInt(radius);

        int nodes = tree.collect(found, tree.root, area);
        for (int i = 0; i < nodes; i++)
        {
            for (LightTree.Entry? entry = found[i]!.entries; entry != null; entry = entry.next)
            {
                if (FindEntry(entries, count, entry.light) != -1)
                {
                    continue;
                }

                int r = entry.radius;
                int lo = 0;
                int hi = count;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (r < entries[mid]!.radius)
                    {
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid;
                    }
                }
                if (count < 256)
                {
                    count++;
                }
                LightTree.Entry? e = entry;
                for (int k = hi; k < count; k++)
                {
                    LightTree.Entry? t = entries[k];
                    entries[k] = e;
                    e = t;
                }
            }
        }

        int n = 0;
        for (int m = 0; m < count && n < max; m++)
        {
            if (!all && entries[m]!.light!.flag)
            {
                continue;
            }
            float dx = position.X - entries[m]!.x;
            float dz = position.Z - entries[m]!.z;
            float r = entries[m]!.radius + radius;
            if (dx * dx + dz * dz < r * r)
            {
                lights[n++] = entries[m]!.light;
            }
        }

        int result = 0;
        for (int i = 0; i < n; i++)
        {
            EngineLight? light = lights[i];
            if (light!.reaches(position, radius))
            {
                lights[result++] = light;
            }
        }
        return result;
    }

    public static void CensusLightAnimations(CensusWriter census)
    {
        bool load = animations.empty();
        if (load)
        {
            string path = "";
            GetFileSysPath(ref path, "fx\\lightanim.ini", null);
            Light.LoadAnimations(path);
        }

        census.section("client.light_anim");
        for (int i = 0; i < animations.size(); i++)
        {
            Light.AnimationArch arch = animations[i];
            using CensusScope scope = new CensusScope(census, "light_anim[%u]", (uint)i);
            census.text("name", arch.name);
            census.integer("frame.count", (long)arch.frames.size());
            for (int j = 0; j < arch.frames.size(); j++)
            {
                Light.AnimFrame frame = arch.frames[j];
                using CensusScope element = new CensusScope(census, "frame[%u]", (uint)j);
                census.real("time", frame.time);
                census.integer("color.r", frame.color.r);
                census.integer("color.g", frame.color.g);
                census.integer("color.b", frame.color.b);
                census.real("range", frame.range);
                census.integer("last", frame.last);
            }
        }
        {
            using CensusScope scope = new CensusScope(census, "light_anim");
            census.integer("count", (long)animations.size());
        }

        if (load)
        {
            Light.FreeAnimations();
        }
    }
}

internal static partial class gamelit_cpp
{
    internal static LightTree tree = new();
    internal static StdVector<Light.AnimationArch> animations = new();

    internal static int FindEntry(global::System.Span<LightTree.Entry?> list, int count, GameLight? light)
    {
        for (int i = 0; i < count; i++)
        {
            if (list[i]!.light == light)
            {
                return i;
            }
        }
        return -1;
    }
}
