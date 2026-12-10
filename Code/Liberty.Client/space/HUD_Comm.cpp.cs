
namespace Liberty.Client;
using static Liberty.Client.HUD_Comm_cpp;

public partial class RadioMessage
{
    public bool from_player()
    {
        GameObject? player = Space_GetPlayer();
        return player != null && player.get_id() == sender;
    }

    public bool to_player()
    {
        GameObject? player = Space_GetPlayer();
        return player != null && player.get_id() == receiver;
    }
}

public partial class RadioInbox
{
    public bool pop(RadioMessage message)
    {
        if (count == 0)
        {
            return false;
        }
        message.CopyFrom(messages[0]);
        for (uint i = 1; i < count; i++)
        {
            messages[i - 1].CopyFrom(messages[i]);
        }
        count--;
        return true;
    }

    public bool peek(RadioMessage message)
    {
        if (count == 0)
        {
            return false;
        }
        message.CopyFrom(messages[0]);
        return true;
    }
}

public static partial class Globals
{
    public static bool HUD_Comm_IsSpeaker(uint id)
    {
        if (receiver == null)
        {
            return false;
        }
        CSimple? @object = receiver.speakerOther.@object.get();
        if (@object != null && @object.id == id)
        {
            return true;
        }
        @object = receiver.speakerPlayer.@object.get();
        return @object != null && @object.id == id;
    }

    public static bool HUD_Comm_IsSpeakerShown()
    {
        return receiver != null && receiver.speakerPlayer.view.shown && !Letterbox_IsOn();
    }

    public static void HUD_Comm_PreloadHead(in Costume costume)
    {
        if (receiver != null && HeadCache().add(costume) == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Failed to load costume %d/%d\n",
                "Lancer/space/HUD_Comm.cpp", 1591, costume.body, costume.head);
        }
    }
}

internal static partial class HUD_Comm_cpp
{
    internal const CommResult COMM_SAID = (CommResult)0;
    internal const CommResult COMM_CUT_OFF = (CommResult)2;
    internal const float BACKDROP_U = 1.0f;
    internal const float BACKDROP_V = 1.0f;
    internal const float BACKDROP_DEPTH = -30.0f;
    internal const byte STATIC_INTENSITY = 255;
    internal const float FRAME_SIZE = 0.207f;

    public partial class CommDucking
    {
        public void reset()
        {
            target = 0.0f;
            level = 0.0f;
            fadeTime = -1.0f;
            count = 0;
        }

        public void hold()
        {
            if (count == 0)
            {
                target = duckingCommDownBy;
                fadeTime = duckingCommDownTime;
            }
            count++;
        }

        public void release()
        {
            count--;
            if (count == 0)
            {
                target = 0.0f;
                fadeTime = duckingCommUpTime;
            }
        }

        public float fade(float dt)
        {
            Sound_Fade(level, target, dt, ref fadeTime, ref level);
            return level;
        }

        public float target = 0.0f;
        public float level = 0.0f;
        public float fadeTime = -1.0f;
        public int count = 0;
    }

    internal static CommDucking commDucking = new();

    public partial class CommHeadCache
    {
        public partial class Entry
        {
            public Costume costume = new();
            public EngineCharacter? head;
            public int refs;
        }

        public void clear()
        {
            foreach (CommHeadCache.Entry entry in heads)
            {
                entry.head?.Delete();
            }
            heads.clear();
        }

        internal StdList<CommHeadCache.Entry> heads = new(() => new CommHeadCache.Entry());
    }

    internal static CommHeadCache? HeadCache_cache;
    internal static bool HeadCache_cache_guard;

    internal static CommHeadCache HeadCache()
    {
        if (!HeadCache_cache_guard)
        {
            HeadCache_cache = new CommHeadCache();
            HeadCache_cache_guard = true;
        }
        return HeadCache_cache!;
    }

    public partial class CommView
    {
        public CommView()
        {
            reset();
        }

        protected virtual void Destruct()
        {
            if (@object.is_valid())
            {
                @object.release();
            }
            @object.Delete();
        }

        public void Delete() => Destruct();

        public void reset()
        {
            shown = false;
            btnPos = new Vector(0.0f, 0.0f, -2.0f);
            winPos = new Vector(0.3f, 0.3f, -1.0f);
            opening = false;
            closing = false;
            progress = 0.0f;
            rect.Left = 0;
            rect.Top = 0;
            showStatic = true;
            flyTime = 0.5f;
            winWidth = 0.2f;
            winHeight = 0.2f;
            rect.Right = 1;
            rect.Bottom = 1;
        }

        public void finish()
        {
            if (opening)
            {
                progress = 1.0f;
                opening = false;
                shown = true;
            }
            else if (closing)
            {
                progress = 0.0f;
                closing = false;
                shown = false;
            }
        }

        public void open()
        {
            opening = true;
            closing = false;
            shown = true;
        }

        public bool close()
        {
            if (!shown || closing)
            {
                return false;
            }
            opening = false;
            closing = true;
            return true;
        }

        public bool is_open()
        {
            return shown && !closing;
        }

        public bool shown;
        public global::Liberty.Platform.Interop.Rect rect;
        public Vector winPos;
        public Vector btnPos;
        public float winWidth;
        public float winHeight;
        public float progress;
        public float flyTime;
        public bool opening;
        public bool closing;
        public bool showStatic;
        public Object3D @object = new();
        public Transform[] corners = Arrays.Filled(4, Transform.Identity);
    }

    public partial class CommLine
    {
        public uint id;
        public Archetype_Client.ISound? sound;
        public bool loaded;
        public Sound.Source? instance;
    }

    internal static void ReleaseSource(ref Sound.Source? source)
    {
        if (source != null)
        {
            source.stop();
            source.Release();
            source = null;
        }
    }

    public partial class CommVoice
    {
        public CommVoice()
        {
            reset();
        }

        protected virtual void Destruct()
        {
            stop();
            @object.Delete();
        }

        public void Delete() => Destruct();

        public bool object_lost()
        {
            return waitsForObject && @object.get() == null;
        }

        public Watcher<CSimple> @object = new();
        public bool waitsForObject;
        public Sound.Source? staticSource;
        public float silentTime;
        public bool ducking;
        public bool streamed;
        public float volume;
        public float level;
        public bool panned;
        internal StdVector<CommLine> lines = new(() => new CommLine());
        public int current = 0;
    }

    public partial class CommSpeaker : CommVoice
    {
        public CommSpeaker()
        {
            head = null;
            noHead = false;
            nameIds = 0;
            silence = 0.0f;
            speaking = false;
            sender = 0;
            receiver = 0;
            lastLine = 0;
            window = null;
        }

        protected override void Destruct()
        {
            release();
            view.Delete();
            base.Destruct();
        }

        public void play_voice(RadioMessage message, bool pan)
        {
            release();
            speak(message, false, false, pan);
        }

        public void close_view()
        {
            if (view.close())
            {
                head = null;
                if (window != null)
                {
                    window.hide();
                }
            }
        }

        public void speak(RadioMessage message, bool playStatic, bool duck, bool pan)
        {
            play(message, playStatic, duck, pan, ref sender, ref receiver, ref lastLine);
            silence = message.radioSilence;
        }

        internal CommView view = new();
        public EngineCharacter? head;
        public bool noHead;
        public Matrix3 rotate;
        public Vector maleOffset;
        public Vector femaleOffset;
        public uint nameIds;
        public float silence;
        public Win3D? window;
        public bool speaking;
        public uint sender;
        public uint receiver;
        public uint lastLine;
    }

    public partial class CommChannel
    {
        public RadioInbox? inbox;
        internal CommSpeaker? speaker;
        public int priority = 0;
        public bool playing = false;
        public bool waiting = false;
    }

    public partial class HUD_Receiver : Win3D, HUDItem
    {
        public override void update_disabled()
        {
            update();
        }

        internal CommSpeaker speakerPlayer = new();
        internal CommSpeaker speakerOther = new();
        internal CommChannel player = new();
        internal CommChannel other = new();
        public TextureRef backdrop = new();
        public Matrix3 rotate;
        public Vector maleOffset;
        public Vector femaleOffset;
        public GameCamera camera = new();
        public EngineLight? light;
        public Win3D? lowEndButton;

        public HUDItem_State HUDItem_state { get; } = new();
    }

    internal static HUDFACTORY<HUD_Receiver> factory;
    internal static HUD_Receiver? receiver;

    internal static void LoadText(uint ids, ref string text)
    {
        if (LoadResourceString(ids, ref text, 256) == 0)
        {
            text = "";
        }
    }

    internal static bool IsEmpty(in Costume costume)
    {
        return costume.head == 0 && costume.body == 0 && costume.leftHand == 0 && costume.rightHand == 0 &&
            costume.accessories == 0;
    }

    internal static void DrawStatic(global::Liberty.Platform.Interop.Rect rect)
    {
        if (staticTexture.texture == 0)
        {
            staticTexture.load("static");
        }
        glOrthoScreen();
        glBindTexture(staticTexture.get_rp_handle(0));
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_CULL_FACE);
        glEnable(GL_BLEND);
        glColor3ub(STATIC_INTENSITY, STATIC_INTENSITY, STATIC_INTENSITY);
        switch (staticBlend)
        {
            case 1:
                glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceAlpha, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
                break;

            case 2:
                glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceAlpha, global::Liberty.Graphics.D3D8Values.BlendOne);
                break;

            case 3:
                glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceColor, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
                break;

            case 4:
                glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceColor, global::Liberty.Graphics.D3D8Values.BlendOne);
                break;

            case 5:
                glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendOne, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
                break;

            case 6:
                glColor3ub(0x80, 0x80, 0x80);
                glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendOne, global::Liberty.Graphics.D3D8Values.BlendOne);
                break;

            case 7:
                glDisable(GL_BLEND);
                glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendSourceColor, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
                break;

            default:
                return;
        }
        int r = CRuntime.rand();
        float u = (r & 0xFF) * (1.0f / 256.0f);
        float v = ((r >> 4) & 0xFC) * (1.0f / 256.0f);
        float left = (float)rect.Left;
        float top = (float)rect.Top;
        float right = (float)rect.Right;
        float bottom = (float)rect.Bottom;
        glBegin(GL_QUADS);
        glTexCoord2f(u, v);
        glVertex3f(left, top, 0.0f);
        glTexCoord2f(u + 1.0f, v);
        glVertex3f(right, top, 0.0f);
        glTexCoord2f(u + 1.0f, v + 1.0f);
        glVertex3f(right, bottom, 0.0f);
        glTexCoord2f(u, v + 1.0f);
        glVertex3f(left, bottom, 0.0f);
        glEnd();
    }

    public partial class CommHeadCache
    {
        public EngineCharacter? add(in Costume costume)
        {
            foreach (CommHeadCache.Entry cached in heads)
            {
                if (Costume_is_equal(cached.costume, costume))
                {
                    cached.refs++;
                    return cached.head;
                }
            }
            CommHeadCache.Entry entry = new CommHeadCache.Entry();
            entry.costume = costume;
            entry.head = new EngineCharacter();
            if (!entry.head.create(costume))
            {
                entry.head.Delete();
                entry.head = null;
            }
            entry.refs = 1;
            heads.push_back(entry);
            return entry.head;
        }
    }

    public partial class CommView
    {
        public bool read(INI_Reader ini)
        {
            if (ini.is_value("corner"))
            {
                @object.load(ini.get_value_string(), null, false);
                @object.set_color(colorLightBlue);
                return true;
            }
            if (ini.is_value("btn_pos"))
            {
                float z = ini.get_value_float(2);
                float y = ini.get_value_float(1);
                float x = ini.get_value_float(0);
                btnPos = new Vector(x, y, z);
                return true;
            }
            if (ini.is_value("win_pos"))
            {
                float z = ini.get_value_float(2);
                float y = ini.get_value_float(1);
                float x = ini.get_value_float(0);
                winPos = new Vector(x, y, z);
                return true;
            }
            if (ini.is_value("win_size"))
            {
                winWidth = ini.get_value_float(0);
                winHeight = ini.get_value_float(1);
                return true;
            }
            if (ini.is_value("fly_time"))
            {
                flyTime = ini.get_value_float(0);
                return true;
            }
            if (ini.is_value("static"))
            {
                showStatic = ini.get_value_float(0) != 0.0f;
                return true;
            }
            return false;
        }

        public void layout(EngineCamera? camera)
        {
            float along = progress * 2.5f;
            if (along < 0.0f)
            {
                along = 0.0f;
            }
            else if (along > 1.0f)
            {
                along = 1.0f;
            }
            float size = progress;
            if (size < 0.0f)
            {
                size = 0.0f;
            }
            else if (size > 1.0f)
            {
                size = 1.0f;
            }
            Vector position = btnPos + (winPos - btnPos) * along;
            float width = size * winWidth * 0.5f;
            float height = size * winHeight * 0.5f;

            Transform transform = Transform.Identity;
            transform.Translation = position + new Vector(-width, height, 0.0f);
            corners[0] = transform;
            transform.Orientation = EulerMatrix(new Vector(0.0f, 180.0f, 0.0f));
            transform.Translation = position + new Vector(width, height, 0.0f);
            corners[1] = transform;
            transform.Orientation = EulerMatrix(new Vector(180.0f, 0.0f, 0.0f));
            transform.Translation = position + new Vector(-width, -height, 0.0f);
            corners[2] = transform;
            transform.Orientation = EulerMatrix(new Vector(180.0f, 180.0f, 0.0f));
            transform.Translation = position + new Vector(width, -height, 0.0f);
            corners[3] = transform;

            Vector topLeft = default;
            Vector bottomRight = default;
            camera!.vector_to_screen(ref topLeft, corners[0].Translation);
            camera.vector_to_screen(ref bottomRight, corners[3].Translation);
            rect.Left = FloatToInt(topLeft.X);
            rect.Top = FloatToInt(topLeft.Y);
            rect.Right = FloatToInt(bottomRight.X);
            rect.Bottom = FloatToInt(bottomRight.Y);
        }

        public void draw()
        {
            EngineLight.disable_all();
            RGB white = new RGB { r = 255, g = 255, b = 255 };
            EngineLight.set_ambient(white);
            if (@object.is_valid())
            {
                glCamera(interfaceCamera);
                for (int i = 0; i < 4; i++)
                {
                    @object.set_transform(corners[i]);
                    ((ObjectHandle)@object).draw(interfaceCamera, global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum);
                }
            }
        }
    }

    public partial class CommVoice
    {
        public void reset()
        {
            @object.CopyFrom((CSimple?)null);
            waitsForObject = true;
            staticSource = null;
            silentTime = 0.0f;
            ducking = false;
            streamed = false;
            volume = 0.0f;
            level = 0.0f;
            panned = true;
        }

        public void clear_lines()
        {
            foreach (CommLine line in lines)
            {
                if (line.sound != null && line.loaded)
                {
                    line.sound.Release();
                    line.loaded = false;
                }
                ReleaseSource(ref line.instance);
            }
            lines.clear();
        }

        public void stop()
        {
            ReleaseSource(ref staticSource);
            clear_lines();
            if (ducking)
            {
                Sound_DuckEnd();
                commDucking.release();
                ducking = false;
            }
            reset();
        }

        internal void play_line(CommLine line)
        {
            SoundParams @params = new SoundParams();
            @params.streamed = (byte)(streamed ? 1 : 0);
            @params.volume = volume + level;
            if (Sound_Play(line.sound, @params, ref line.instance, false))
            {
                line.instance!.type = SOUND_VOICE;
                line.instance.set_volume(volume + level);
            }
            else
            {
                silentTime = 3.0f;
            }
        }

        public float get_pan(float x, float y, float z)
        {
            float distance = global::System.MathF.Sqrt(x * x + y * y);
            if (distance < global::System.MathF.Abs(z * (MathConstants.Pi / 18.0f)))
            {
                return 0.0f;
            }
            if (distance <= 0.1)
            {
                return 0.0f;
            }
            float scale = 1.0f / distance;
            x *= scale;
            y *= scale;
            if (y < 0.0)
            {
                y = -y;
            }
            float range = (float)(spaceflightDialoguePanRange * (1.0 / 180.0));
            float angle = global::System.MathF.Atan2(-x, y) * range;
            float s = -global::System.MathF.Sin(angle);
            float c = global::System.MathF.Cos(angle);
            float factor = spaceflightDialoguePanFactor;
            float minimum = (float)(factor * 0.01);
            if (c < minimum)
            {
                c = minimum;
            }
            return (float)(factor * s * 100.0 / c);
        }

        public void update_voice(float dt)
        {
            if (object_lost() || lines.empty())
            {
                stop();
                return;
            }

            CommLine line = lines[current];
            float pan = 0.0f;
            if (!Space_IsScriptCameraSet() && panned)
            {
                global::Liberty.Engine.Cameras.IRenderCamera? camera = GetCurrentCamera();
                if (@object.get() != null && camera != null)
                {
                    Vector offset = @object.get()!.get_position() - camera.Position;
                    Matrix3 orientation = camera.Orientation;
                    float x = Vector.Dot(offset, orientation.GetI());
                    float y = -Vector.Dot(offset, orientation.GetJ());
                    float z = Vector.Dot(offset, orientation.GetK());
                    pan = get_pan(x, y, z);
                }
            }
            if (line.instance != null)
            {
                line.instance.set_pan(pan);
                line.instance.set_volume(level + volume);
            }

            if (line.instance != null && line.instance.is_finished())
            {
                if (++current == lines.size())
                {
                    stop();
                }
                else
                {
                    play_line(lines[current]);
                }
            }
            else if (silentTime > 0.0f)
            {
                silentTime -= dt;
                if (silentTime < 0.0f)
                {
                    stop();
                }
            }
        }

        public void play(RadioMessage message, bool playStatic, bool duck, bool pan, ref uint sender, ref uint receiver, ref uint lastLine)
        {
            streamed = false;
            sender = 0;
            receiver = 0;
            lastLine = 0;
            volume = message.volume;
            panned = pan;
            VoiceProfile? profile = Voice_Find(message.voice);
            clear_lines();

            global::System.Span<int> order = stackalloc int[16];
            int count = 0;
            if (message.type != 0)
            {
                string text = "";
                if (LoadResourceString(message.type, ref text, 256) != 0)
                {
                    int p = 0;
                    while (count < 16)
                    {
                        while (CRuntime.CharAt(text, p) == ' ' || CRuntime.CharAt(text, p) == '\t' || CRuntime.CharAt(text, p) == ',')
                        {
                            p++;
                        }
                        int end;
                        int index = CRuntime.strtol(text.Substring(p), out end, 10);
                        end += p;
                        if (end <= p)
                        {
                            break;
                        }
                        order[count++] = index;
                        p = end;
                    }
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Error loading resource string %d\n",
                        "Lancer/space/HUD_Comm.cpp", 883, message.type);
                }
            }
            else
            {
                if (message.lineCount > 1)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                        "%s(%d) : *** WARNING: No permutation for comm, playing %d messages in order\n", "Lancer/space/HUD_Comm.cpp", 891,
                        message.lineCount);
                }
                for (int i = 0; i < message.lineCount; i++)
                {
                    order[i] = i;
                }
                count = message.lineCount;
            }

            uint last = 0;
            for (int i = 0; i < message.lineCount; i++)
            {
                if (i >= count)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                        "%s(%d) : *** WARNING: Comm message index %d is >= permutation size %d, skipping message part\n",
                        "Lancer/space/HUD_Comm.cpp", 906, i, count);
                    continue;
                }
                int index = order[i];
                if (index < 0 || index >= message.lineCount)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                        "%s(%d) : *** WARNING: Ignoring comm sequence permutation index %d which is >= message count %d\n",
                        "Lancer/space/HUD_Comm.cpp", 914, index, message.lineCount);
                    continue;
                }
                uint id = message.lines[index];
                Archetype_Client.ISound? sound = profile!.find_line(id);
                if (sound == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                        "%s(%d) : *** WARNING: invalid MSG id (%u) for voice profile (%s)\n", "Lancer/space/HUD_Comm.cpp", 922, id,
                        profile.get_name());
                    continue;
                }
                CommLine line = new CommLine();
                line.id = id;
                line.sound = sound;
                line.instance = null;
                line.loaded = false;
                lines.push_back(line);
                last = id;
            }

            if (lines.empty())
            {
                return;
            }

            sender = message.sender;
            receiver = message.receiver;
            lastLine = last;
            if (message.sender != 0)
            {
                @object.CopyFrom(CEqObj.cast(ObjDB_FindByID(message.sender, (int)OBJDB_ANY)));
                waitsForObject = true;
            }
            else
            {
                @object.CopyFrom((CSimple?)null);
                waitsForObject = false;
            }
            silentTime = 0.0f;
            current = 0;
            play_line(lines[current]);
            if (duck)
            {
                Sound_DuckBegin();
                commDucking.hold();
                ducking = true;
            }
            if (playStatic)
            {
                Archetype_Client.ISound? sound = SoundArch_Find(new ID_String("comm_static_1"));
                if (Sound_Play(sound, null, ref staticSource, false))
                {
                    staticSource!.type = SOUND_VOICE;
                }
            }
        }
    }

    public partial class CommSpeaker
    {
        public void release()
        {
            if (window != null)
            {
                Win3D_Destroy(window);
                window = null;
            }
            stop();
            head = null;
            noHead = false;
            speaking = false;
            sender = 0;
            receiver = 0;
            lastLine = 0;
        }

        public void show_face(CEqObj? from, in Costume costume, uint name, VoiceProfile? profile, Win3D? parent)
        {
            release();
            @object.CopyFrom(from);
            nameIds = name;
            view.open();
            if (PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.USE_DYNAMIC_COMM_HEAD) > 0.0f)
            {
                head = HeadCache().add(costume);
                noHead = false;
                if (head != null)
                {
                    Transform transform = Transform.Identity;
                    transform.Orientation = rotate;
                    int gender = GetCostumeDescriptions()!.get_costume_gender(costume);
                    if (gender == 1)
                    {
                        transform.Translation = maleOffset;
                    }
                    else if (gender == 2)
                    {
                        transform.Translation = femaleOffset;
                    }
                    else
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/HUD_Comm.cpp",
                            1008, "Invalid gender for comm appearance\n");
                        transform.Translation = maleOffset;
                    }
                    head.set_floor_height(transform.Translation.Y);
                    head.set_position(transform.Translation);
                    head.set_orientation(transform.Orientation);

                    StdList<string>? scripts = profile!.get_scripts();
                    foreach (string script in scripts!)
                    {
                        head.play(script, 0.0f, 0.0f, 1.0f, 0);
                    }
                    head.advance(0.1f);
                    head.stop();
                    foreach (string script in scripts)
                    {
                        head.play(script, 0.0f, 0.3f, 1.0f, 2);
                    }
                }
            }
            else
            {
                head = null;
                noHead = true;
            }

            if (window == null)
            {
                window = Win3D_CreateWindow("CommText", "TextControl", parent, 0);
            }
            if (window == null)
            {
                return;
            }

            window.show();
            TextControl control = (TextControl)window;
            control.init("Normal", new Vector(-0.51f, 0.229f, -1.0f), null, 0.129f, 0.06f, 1.0f, 0, 1, 0, true);
            control.get_block()!.set_wrap(true);
            control.handle_message(WIN_SET_COLOR, MsgArg.Of(colorLightBlueAlpha), 1);

            string text = "";
            int count = 0;
            CSimple? simple = @object.get();
            if (simple != null)
            {
                WString pilot = new WString();
                if (Ship_GetPilotName(simple, pilot) != 0)
                {
                    text += pilot.str;
                    count++;
                }
                CShip? ship = CShip.cast(simple);
                if (ship != null)
                {
                    uint group = ship.get_group_name();
                    if (group != 0)
                    {
                        string buffer = "";
                        LoadText(group, ref buffer);
                        if (count > 0)
                        {
                            text += "\n";
                        }
                        text += buffer;
                        count++;
                    }
                }
                if (count == 0)
                {
                    uint ids = Ship_GetObjectName(simple);
                    if (ids != 0)
                    {
                        string buffer = "";
                        LoadText(ids, ref buffer);
                        text += buffer;
                        count++;
                    }
                }
            }
            if (nameIds != 0 && count < 2)
            {
                if (count > 0)
                {
                    text += "\n";
                }
                string buffer = "";
                LoadText(nameIds, ref buffer);
                text += buffer;
                count++;
            }
            if (count > 0)
            {
                control.set_text(text);
            }
        }

        public bool update_message(float dt)
        {
            update_voice(dt);

            bool active = view.is_open();
            if (!object_lost())
            {
                active = true;
            }
            else if (!active)
            {
                if (silence > 0.0f)
                {
                    silence -= dt;
                }
                active = silence > 0.0f;
            }

            if (speaking)
            {
                if (!active)
                {
                    speaking = false;
                    if (global::Liberty.Game.Common.Globals.SinglePlayer())
                    {
                        Globals.g_pServer!.CommComplete(sender, receiver, lastLine, COMM_SAID);
                    }
                }
            }
            else if (active)
            {
                speaking = true;
            }
            return !active;
        }

        public void update(float dt, EngineCamera? camera)
        {
            if (!view.shown)
            {
                return;
            }
            view.finish();
            view.layout(interfaceCamera);
            global::Liberty.Engine.Cameras.ViewPane pane = HUD_GetScreenRect(view.corners[0].Translation, view.corners[3].Translation);
            camera!.set_pane(pane, true);
            if (!view.shown)
            {
                return;
            }

            if (head != null)
            {
                head.advance(dt);
            }
            if (object_lost())
            {
                close_view();
            }
        }

        public void cut_off()
        {
            close_view();
            if (global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                Globals.g_pServer!.CommComplete(sender, receiver, lastLine, COMM_CUT_OFF);
            }
            stop();
        }

        public void draw_frame()
        {
            glDisable(GL_TEXTURE_2D);
            glDisable(GL_CULL_FACE);
            glDisable(GL_DEPTH_TEST);
            glDisable(GL_FOG);
            glViewportCamera(interfaceCamera, "Lancer/space/HUD_Comm.cpp", 1155);
            glCamera(interfaceCamera);
            EngineLight.disable_all();
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFFu);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
            Transform world = new Transform(new Vector(0.0f, 0.0f, 0.0f));
            glWorldTransform(null, world);
            glDisable(GL_DEPTH_TEST);
            glDisable(GL_CULL_FACE);
            glDisable(GL_TEXTURE_2D);
            glEnable(GL_BLEND);
            glBlendFunc(global::Liberty.Graphics.D3D8Values.BlendOne, global::Liberty.Graphics.D3D8Values.BlendZero);
            glBegin(GL_LINES);
            glColor4ubv(stackalloc byte[] { colorLightBlueAlpha.r, colorLightBlueAlpha.g, colorLightBlueAlpha.b, colorLightBlueAlpha.a });
            Vector topLeft = view.winPos + new Vector(-0.105f, 0.105f, 0.0f);
            Vector topRight = topLeft;
            topRight.X += FRAME_SIZE;
            Vector bottomLeft = topLeft;
            bottomLeft.Y -= FRAME_SIZE;
            Vector bottomRight = topLeft;
            bottomRight.X += FRAME_SIZE;
            bottomRight.Y -= FRAME_SIZE;
            glVertex3fv(topLeft);
            glVertex3fv(topRight);
            glVertex3fv(topRight);
            glVertex3fv(bottomRight);
            glVertex3fv(bottomRight);
            glVertex3fv(bottomLeft);
            glVertex3fv(bottomLeft);
            glVertex3fv(topLeft);
            glEnd();
        }

        public void draw_head(global::Liberty.Engine.Cameras.IRenderCamera? camera, EngineLight? light, uint texture)
        {
            glDisable(GL_DEPTH_TEST);
            glDisable(GL_BLEND);
            glCamera(camera);
            glViewportCamera(camera, "Lancer/space/HUD_Comm.cpp", 1194);
            glDisable(GL_BLEND);
            glBindTexture(texture);
            glColor3ub(0x80, 0x80, 0xC8);
            glBegin(GL_QUADS);
            glTexCoord2f(0.0f, 0.0f);
            glVertex3f(-3.0f, 3.0f, BACKDROP_DEPTH);
            glTexCoord2f(BACKDROP_U, 0.0f);
            glVertex3f(3.0f, 3.0f, BACKDROP_DEPTH);
            glTexCoord2f(BACKDROP_U, BACKDROP_V);
            glVertex3f(3.0f, -3.0f, BACKDROP_DEPTH);
            glTexCoord2f(0.0f, BACKDROP_V);
            glVertex3f(-3.0f, -3.0f, BACKDROP_DEPTH);
            glEnd();

            RGB dim = new RGB { r = 20, g = 20, b = 20 };
            EngineLight.set_ambient(dim);
            EngineLight.update_all(new global::System.Span<EngineLight?>(ref light), 1, camera, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
            if (GetConfigOption((int)CONFIG_LIGHTING) == 0)
            {
                RGB full = new RGB { r = 255, g = 255, b = 255 };
                EngineLight.set_ambient(full);
            }
            glEnable(GL_CULL_FACE);
            glEnable(GL_DEPTH_TEST);
            glDepthFunc(global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            glDepthMask(1);
            if (head != null && head.deformable != null)
            {
                global::System.Span<int> meshIndex = stackalloc int[5];
                head.deformable?.Deform(meshIndex, 0.0f);
                global::Liberty.Engine.Cameras.Visibility vis;
                vis = head.deformable != null ? head.deformable.Render(camera!, null, 0) : global::Liberty.Engine.Cameras.Visibility.Unknown;
                ClientDALib.MaterialBatcher!.Flush(true);
            }
            EngineLight.disable_all();
        }
    }

    public partial class HUD_Receiver
    {
        public HUD_Receiver(INI_Reader ini)
        {
            base.setup(null, 0);
            HUDItem_state.name = "RadioReceiver";
            light = null;
            camera.set_clip(1.4f, 50.0f);
            while (ini.read_value())
            {
                if (speakerPlayer.view.read(ini))
                {
                    continue;
                }
                if (ini.is_value("speaker_offset"))
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING),
                        "%s(%d) : *** WARNING: speaker_offset is obsolete in hud ini file %s, use male_speaker_offset or " +
                        "female_speaker_offset instead\n", "Lancer/space/HUD_Comm.cpp", 1249, ini.get_file_name());
                }
                else if (ini.is_value("male_speaker_offset"))
                {
                    float z = ini.get_value_float(2);
                    float y = ini.get_value_float(1);
                    float x = ini.get_value_float(0);
                    maleOffset = new Vector(x, y, z);
                }
                else if (ini.is_value("female_speaker_offset"))
                {
                    float z = ini.get_value_float(2);
                    float y = ini.get_value_float(1);
                    float x = ini.get_value_float(0);
                    femaleOffset = new Vector(x, y, z);
                }
                else if (ini.is_value("speaker_rotate"))
                {
                    float z = ini.get_value_float(2);
                    float y = ini.get_value_float(1);
                    float x = ini.get_value_float(0);
                    rotate = EulerMatrix(new Vector(x, y, z));
                }
                else if (ini.is_value("video_fovx"))
                {
                    camera.set_fovx(ini.get_value_float(0));
                }
                else if (ini.is_value("backdrop"))
                {
                    backdrop.load(ini.get_value_string());
                }
            }

            light = new EngineLight(EngineLight.INVALID);
            light.set_type(EngineLight.POINT, false);
            light.set_position(new Vector(0.23f, 0.31f, -0.92f));
            RGB grey = new RGB { r = 128, g = 128, b = 128 };
            light.set_color(grey);
            light.set_falloff(1e9f);
            if (!light.enable())
            {
                light.Delete();
                light = null;
            }

            speakerPlayer.rotate = rotate;
            speakerPlayer.maleOffset = maleOffset;
            speakerPlayer.femaleOffset = femaleOffset;
            speakerPlayer.view.winPos = new Vector(-1.068f, 0.65f, -2.392f);
            player.inbox = radioInboxPlayer;
            player.speaker = speakerPlayer;
            other.inbox = radioInboxOther;
            other.speaker = speakerOther;
            commDucking.reset();
            receiver = this;

            lowEndButton = Win3D_CreateWindow("LowEndCommButton", "ButtonControl", this, 0);
            if (lowEndButton != null)
            {
                ((ButtonControl)lowEndButton).init("interface\\HUD\\HUD_genericcomm.3db", null, null,
                    null, new Vector(-0.1617f, 0.0986f, -0.362f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false,
                    false, 0, 0, 0);
                lowEndButton.hide();
            }
        }

        protected override void Destruct()
        {
            Win3D_Destroy(lowEndButton);
            backdrop.release();
            light?.Delete();
            light = null;
            HeadCache().clear();
            receiver = null;
            camera.Delete();
            backdrop.Delete();
            speakerOther.Delete();
            speakerPlayer.Delete();
            HUDItem_state.Delete();
            base.Destruct();
        }

        public virtual bool keep()
        {
            radioInboxPlayer.count = 0;
            radioInboxOther.count = 0;
            return true;
        }

        public override void update()
        {
            if (lowEndButton != null)
            {
                if (speakerPlayer.view.shown &&
                    (!(PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.USE_DYNAMIC_COMM_HEAD) > 0.0f) || speakerPlayer.noHead))
                {
                    lowEndButton.show();
                }
                else
                {
                    lowEndButton.hide();
                }
            }

            if (Timing_IsGameSuspended())
            {
                return;
            }
            base.update();
            float dt = (float)Timing_GetDelta();
            update_channel(player, dt);
            update_channel(other, dt);
            float level = commDucking.fade(dt);
            if (other.speaker != null)
            {
                other.speaker.level = level;
            }
            speakerPlayer.update(dt, camera);
        }

        public override void draw()
        {
            if (Letterbox_IsOn() || NavMap_IsOpen() || Win3D_Find("NN_Trade") != null)
            {
                return;
            }

            uint texture = backdrop.get_rp_handle(0);
            CommView view = speakerPlayer.view;
            if (view.shown)
            {
                speakerPlayer.draw_frame();
                if (PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.USE_DYNAMIC_COMM_HEAD) > 0.0f)
                {
                    if (speakerPlayer.head != null && speakerPlayer.head.deformable != null)
                    {
                        speakerPlayer.draw_head(camera, light, texture);
                        glViewportCamera(interfaceCamera, "Lancer/space/HUD_Comm.cpp", 1355);
                    }
                    glViewportCamera(interfaceCamera, "Lancer/space/HUD_Comm.cpp", 1357);
                    view.draw();
                    glOrthoScreen();
                    glDisable(GL_CULL_FACE);
                    if (view.showStatic)
                    {
                        DrawStatic(view.rect);
                    }
                }
                glViewportCamera(interfaceCamera, "Lancer/space/HUD_Comm.cpp", 1364);
                glCamera(interfaceCamera);
            }
            base.draw();
        }

        public int get_priority(RadioMessage message)
        {
            int highest = -100;
            VoiceProfile? profile = Voice_Find(message.voice);
            if (profile != null)
            {
                for (int i = 0; i < message.lineCount; i++)
                {
                    Archetype_Client.ISound? sound = profile.find_line(message.lines[i]);
                    if (sound != null && sound.get_priority() > highest)
                    {
                        highest = sound.get_priority();
                    }
                }
            }
            return highest;
        }

        public void complete(RadioMessage message)
        {
            if (global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                uint lastLine = message.lineCount > 0 ? message.lines[message.lineCount - 1] : message.name;
                Globals.g_pServer!.CommComplete(message.sender, message.receiver, lastLine,
                    (CommResult)message.result);
            }
        }

        public bool set_volume(RadioMessage message)
        {
            message.volume = 0.0f;
            if (HUDItem_state.target.get() == null || message.sender == 0)
            {
                return true;
            }

            CEqObj? @object = CEqObj.cast(ObjDB_FindByID(message.sender, (int)OBJDB_ANY));
            if (@object == null)
            {
                return false;
            }
            if (message.from_player())
            {
                return true;
            }

            float distance = (@object.get_position() - HUDItem_state.target.get()!.get_position()).Magnitude() - @object.get_radius();
            if (message.to_player())
            {
                if (COMM_PLAYER_FAR_DIST > distance)
                {
                    message.volume = 0.0f;
                }
                else
                {
                    message.volume = COMM_PLAYER_FAR_DIST_ATTEN;
                }
                return true;
            }

            float maxDistance;
            float startAtten;
            float maxDistanceAtten;
            if (get_priority(message) > WALLA_PRIORITY_CUTOFF)
            {
                maxDistance = CHATTER_MAX_DIST;
                startAtten = CHATTER_START_ATTEN;
                maxDistanceAtten = CHATTER_MAX_DIST_ATTEN;
            }
            else
            {
                maxDistance = WALLA_MAX_DIST;
                startAtten = WALLA_START_ATTEN;
                maxDistanceAtten = WALLA_MAX_DIST_ATTEN;
            }
            if (distance <= 0.0f)
            {
                message.volume = startAtten;
            }
            else if (distance > maxDistance)
            {
                return false;
            }
            else
            {
                message.volume = (maxDistanceAtten - startAtten) * (distance / maxDistance) + startAtten;
            }
            return true;
        }

        internal void play(CommChannel channel, RadioMessage message)
        {
            VoiceProfile? profile = Voice_Find(message.voice);
            if (profile == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: invalid VOICE id (%u) attempted to speak\n",
                    "Lancer/space/HUD_Comm.cpp", 1452, message.voice);
                return;
            }

            if (!set_volume(message))
            {
                message.result = (uint)COMM_CUT_OFF;
                complete(message);
                return;
            }

            channel.priority = get_priority(message);
            channel.playing = true;
            bool toPlayer = message.to_player();
            bool fromPlayer = message.from_player();
            if (!toPlayer && !fromPlayer)
            {
                channel.speaker!.play_voice(message, true);
                return;
            }

            bool letterbox = Letterbox_IsOn();
            if (toPlayer && !fromPlayer && !IsEmpty(message.costume) && !letterbox)
            {
                CommSpeaker speaker = channel.speaker!;
                InterfaceSound_PlayOrRestart(INTERFACE_SOUND_COMM_WINDOW);
                CEqObj? from = CEqObj.cast(ObjDB_FindByID(message.sender, (int)OBJDB_ANY));
                speaker.show_face(from, message.costume, message.name, profile, this);
                speaker.speak(message, false, true, false);
            }
            else
            {
                channel.speaker!.play_voice(message, !letterbox);
            }
        }

        internal void update_channel(CommChannel channel, float dt)
        {
            bool done = channel.speaker!.update_message(dt);
            if (done)
            {
                channel.priority = 0;
                channel.playing = false;
            }

            RadioMessage message = new RadioMessage();
            if (!channel.inbox!.peek(message))
            {
                return;
            }

            int priority = get_priority(message);
            bool dropped = false;
            if (priority < 0 && channel.playing && priority < channel.priority)
            {
                RadioMessage next = new RadioMessage();
                channel.inbox.pop(next);
                dropped = true;
                next.result = (uint)COMM_CUT_OFF;
                complete(next);
            }
            if (channel.playing && channel.priority < 0 && priority > channel.priority)
            {
                channel.speaker.cut_off();
            }
            if (dropped)
            {
                return;
            }

            if (done)
            {
                channel.inbox.pop(message);
                play(channel, message);
                channel.waiting = false;
            }
            else if (priority > COMM_CONFLICT_PRIORITY_CUTOFF)
            {
                channel.waiting = true;
            }
            else
            {
                RadioMessage next = new RadioMessage();
                channel.inbox.pop(next);
                next.result = (uint)COMM_CUT_OFF;
                complete(next);
            }
        }
    }
}
