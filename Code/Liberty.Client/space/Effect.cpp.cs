
namespace Liberty.Client;
using static Liberty.Client.Effect_cpp;

public partial class EffectKindList
{
    public void append(EffectLink? link)
    {
        if (link != null)
        {
            link.prev = tail;
            link.next = null;
            if (tail != null)
            {
                tail.next = link;
            }
            else
            {
                head = link;
            }
            tail = link;
            count++;
        }
    }

    public void remove(EffectLink? link)
    {
        if (link != null)
        {
            if (link.next == null)
            {
                tail = link.prev;
                if (tail != null)
                {
                    tail.next = null;
                }
                else
                {
                    head = null;
                }
            }
            else if (link.prev == null)
            {
                head = link.next;
                if (head != null)
                {
                    head.prev = null;
                }
            }
            else
            {
                link.next.prev = link.prev;
                link.prev.next = link.next;
            }
            link.next = null;
            link.prev = null;
        }
        count--;
    }

    public int count = 0;
    public EffectLink? tail;
    public EffectLink? head;
}

public partial class Effect
{

    public Effect(int kind)
    {
        arch = null;
        thisFrame = false;
        stopped = false;
        priority = 1.0f;
        instance = -1;
        velocity = new Vector(0.0f, 0.0f, 0.0f);
        refs = 1;
        this.kind = kind;
    }

    protected virtual void Destruct()
    {
        owner.Delete();
    }

    public void Delete() => Destruct();

    public int addref()
    {
        return ++refs;
    }

    public int release()
    {
        int left = --refs;
        if (left <= 0)
        {
            Delete();
        }
        return left;
    }

    public virtual bool start_effect(EffectArch? effectArch)
    {
        if (effectArch != null)
        {
            if (kind <= 0)
            {
                kind = effectArch.effect_type;
            }
            EffectTypeInfo? info = EffectType_GetInfo(kind);
            if (info != null)
            {
                priority = info.priority;
            }
        }
        return true;
    }

    public void add()
    {
        if (link.effect == null && !stopped)
        {
            link.effect = this;
            lists[kind].append(link);
            addref();
        }
    }

    public bool visible(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Vector center = default;
        float radius = get_sphere(ref center);
        Vector view = camera.InverseTransform.RotateTranslate(center);
        return camera.ObjectVisibility(view, radius) >= global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
    }

    public virtual void stop()
    {
        stop_Own();
    }

    public void stop_Own()
    {
        add();
        detach();
        stopped = true;
    }

    public virtual void set_strength(float strength)
    {
    }

    public void attach(IObjRW? @object, int index, in Transform t)
    {
        owner.CopyFrom(@object);
        instance = index;
        transform = t;
        velocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void set_owner(GameObject? @object)
    {
        owner.set(@object);
    }

    public void detach()
    {
        if (instance == -1)
        {
            return;
        }
        if (owner.get() == null)
        {
            instance = -1;
            stop_Own();
            return;
        }

        CObject? @object = (CObject?)DALib.Engine.GetUserObject(instance);
        if (@object != null)
        {
            velocity = @object.get_velocity();
        }
        else
        {
            velocity = new Vector(0.0f, 0.0f, 0.0f);
        }
        Transform world = Transform.Identity;
        get_world_transform(ref world);
        instance = -1;
        transform = world;
    }

    public void get_world_transform(ref Transform world)
    {
        if (owner.get() != null && instance != -1)
        {
            world = DALib.Engine.GetTransform(instance) * transform;
        }
        else
        {
            world = transform;
        }
    }

    public Transform get_world_transform()
    {
        if (owner.get() != null && instance != -1)
        {
            return DALib.Engine.GetTransform(instance) * transform;
        }
        return transform;
    }
}

public partial class ParticleEffect
{
    public ParticleEffect(int kind) : base(kind)
    {
        effect = null;
        node = null;
        runTime = -1.0f;
        shown = false;
        ownsAlchemy = false;
        ownsArch = false;
        started = false;
        lod = 1.0f;
    }

    protected override void Destruct()
    {
        if (ownsAlchemy)
        {
            release_alchemy();
        }
        if (ownsArch && arch != null)
        {
            arch.Release();
        }
        base.Destruct();
    }

    public void release_alchemy()
    {
        if (effect != null)
        {
            effect.RemoveNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.All);
            effect.Release();
            effect = null;
        }
        if (node != null)
        {
            ClientDALib.Alchemy.RemoveNode(node);
            node.Release();
            node = null;
        }
    }

    public override bool start_effect(EffectArch? effectArch)
    {
        stopped = true;
        started = false;
        if (effectArch == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/Effect.cpp", 558,
                "ParticleEffect::start_effect: archetype invalid (null archetype passed specified)");
            stop();
            return false;
        }
        if (GetConfigOption((int)CONFIG_PARTICLES) == 0 || ClientDALib.Alchemy == null)
        {
            stop();
            return false;
        }

        base.start_effect(effectArch);
        EffectTypeInfo? info = EffectType_GetInfo(kind);
        if (info == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/Effect.cpp", 574,
                CFormat.Sprintf("no type info specified for %s", effectArch.nickname.get_string()));
            stop();
            return false;
        }

        if (info.priority < Effect_GetDetail() && info.generic_priority >= Effect_GetDetail() && effectArch.vis_generic != null)
        {
            arch = effectArch.vis_generic;
            priority = info.generic_priority;
        }
        else
        {
            arch = effectArch.vis_effect;
            priority = info.priority;
        }
        if (arch == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/Effect.cpp", 591,
                "ParticleEffect::start_effect: archetype invalid (no visarch specified)");
            stop();
            return false;
        }

        started = true;
        stopped = false;
        runTime = info.run_time;
        radius = info.radius;
        if (is_active())
        {
            add();
        }
        return started;
    }

    public bool create_alchemy()
    {
        if (ownsAlchemy)
        {
            return true;
        }
        if (!started)
        {
            return false;
        }

        node = ClientDALib.Alchemy.CreateNode();
        if (node == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: ParticleEffect::start_effect: couldnt create ale.tree for %s",
                "Lancer/space/Effect.cpp", 624, arch.nickname.get_string());
            started = false;
            return false;
        }

        arch.AddRef();
        ownsArch = true;
        effect = ClientDALib.FxEffectLibrary.Create(node, (uint)arch.effect_crc);
        if (effect == null)
        {
            node.Release();
            node = null;
            if (ClientDALib.FxEffectLibrary.Get((uint)arch.effect_crc) == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: could not find alchemy effect (%s) in file (%s)", "Lancer/space/Effect.cpp", 638,
                    arch.nickname.get_string(), (string)arch.alchemy);
                return false;
            }
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR),
                "%s(%d) : *** ERROR: ParticleEffect::start_effect: couldnt create ale.eff (%s) in file (%s) ... Effect is most likely corrupted",
                "Lancer/space/Effect.cpp", 644, arch.nickname.get_string(), (string)arch.alchemy);
            started = false;
            return false;
        }

        global::Liberty.Rendering.Alchemy.FxNode root = ClientDALib.Alchemy.Root;
        ClientDALib.Alchemy.AddNode(root, node);
        ownsAlchemy = true;
        return true;
    }

    public override void stop()
    {
        if (effect == null)
        {
            base.stop();
            return;
        }
        add();
        detach();
        if (runTime < 0.0f || runTime > 1.0f)
        {
            runTime = 1.0f;
        }
        effect.RemoveNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.Emitter);
    }

    public override float get_sphere(ref Vector center)
    {
        Transform world = get_world_transform();
        center = world.Translation;
        return radius;
    }

    public override bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_PARTICLES) == 0)
        {
            return false;
        }

        IObjRW? @object = owner.get();
        if (@object != null)
        {
            GameObject gameObject = (GameObject)@object;
            if (gameObject.kind == (int)OBJDB_SHIP || gameObject.kind == (int)OBJDB_SOLAR)
            {
                CEqObj? eqobj = CEqObj.cast(gameObject.CBase_state.cobj);
                if (eqobj != null && eqobj.get_cloak_percentage() >= 1.0f)
                {
                    return false;
                }
                if (cameraNebula != null)
                {
                    float immersion = 0.0f;
                    INebula? zone = gameObject.get_zone(ref immersion);
                    if (zone == null)
                    {
                        if (cameraNebulaState == NEBULA_INSIDE)
                        {
                            return false;
                        }
                    }
                    else if (zone != cameraNebula)
                    {
                        return false;
                    }
                    else
                    {
                        Transform world = Transform.Identity;
                        get_world_transform(ref world);
                        if ((world.Translation - camera.Position).MagnitudeSquared() > cameraNebulaFadeSq)
                        {
                            return false;
                        }
                    }
                }
            }
        }

        if (priority >= Effect_GetDetail())
        {
            Vector center = default;
            float sphere = get_sphere(ref center);
            Vector view = camera.InverseTransform.RotateTranslate(center);
            float depth = -view.Z;
            if (depth + sphere > camera.ZNear)
            {
                EffectTypeInfo? info = EffectType_GetInfo(kind);
                float distance = (info.pbubble[1] - info.pbubble[0]) * (1.0f - Effect_GetDetail()) + info.pbubble[0];
                if (depth - sphere < distance)
                {
                    if (GetConfigOption((int)CONFIG_ALCHEMY_LOD) != 0)
                    {
                        if (!VisEffectArch_GetLodScale(kind, camera, depth, ref lod))
                        {
                            lod = 0.0f;
                            return shown;
                        }
                    }
                    EngineCamera engineCamera = (EngineCamera)camera;
                    shown = sphere >= global::System.MathF.Abs(view.X) * engineCamera.right.X + view.Z * engineCamera.right.Z &&
                        sphere >= global::System.MathF.Abs(view.Y) * engineCamera.top.Y + view.Z * engineCamera.top.Z;
                }
            }
        }
        return shown;
    }

    public override bool update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_PARTICLES) == 0)
        {
            return false;
        }
        if (Timing_IsGameSuspended())
        {
            return true;
        }

        if (!started || (runTime > 0.0f && (runTime -= seconds) <= 0.0f) ||
            (ownsAlchemy && effect.LacksNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.Appearance)))
        {
            base.stop();
            return false;
        }

        EffectTypeInfo? info = EffectType_GetInfo(kind);
        if (info == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/Effect.cpp", 790,
                "effect shouldnt have gotten created w/o type info");
            return false;
        }

        if (!info.update_offscreen && !shown)
        {
            return false;
        }
        if (!create_alchemy())
        {
            stop();
            return false;
        }
        if (effect != null)
        {
            Transform world = get_world_transform();
            set_lod(lod);
            effect.SetTransform(global::Liberty.Rendering.Alchemy.FxTransformSelector.World, world);
            effect.UpdateTransforms(0.0f);
            effect.Update(seconds);
        }
        return true;
    }

    public override bool draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        shown = false;
        if (GetConfigOption((int)CONFIG_PARTICLES) == 0)
        {
            return false;
        }
        if (effect != null)
        {
            effect.Draw(camera);
        }
        return true;
    }

    public override void set_strength(float strength)
    {
        if (effect != null)
        {
            if (strength < 0.0f)
            {
                strength = 0.0f;
            }
            else if (strength > 1.0f)
            {
                strength = 1.0f;
            }
            effect.SetSParam(strength);
        }
    }

    public virtual void set_lod(float level)
    {
        if (effect != null)
        {
            if (level < 0.0f)
            {
                level = 0.0f;
            }
            else if (level > 1.0f)
            {
                level = 1.0f;
            }
            effect.SetLod(level);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/Effect.cpp", 860,
                "Trying to set LOD on effect that does not exist - ADO");
        }
    }
}

public partial class CameraParticles
{
    public CameraParticles() : base(EFT_CODE_PROJ_EFFECT)
    {
        timeLeft = cameraFlashTime * 2.0f;
        closeBy = true;
        camera = null;
    }

    public override float get_sphere(ref Vector center)
    {
        center = new Vector(0.0f, 0.0f, 0.0f);
        return 100.0f;
    }

    public override bool start_effect(EffectArch? effectArch)
    {
        Transform world = Transform.Identity;
        get_world_transform(ref world);
        camera = GetCurrentCamera();
        if (camera != null)
        {
            float distance = (camera.Position - world.Translation).Magnitude();
            float t = (distance - cameraFlashNear) / (cameraFlashFar - cameraFlashNear);
            closeBy = t <= 0.0f;
            if (!closeBy)
            {
                if (t > 1.0f)
                {
                    return false;
                }
                timeLeft *= t;
            }
        }
        add();
        FadeToBlack_FadeOutTo(new Vector(1.0f, 1.0f, 1.0f), cameraFlashTime);
        return base.start_effect(effectArch);
    }

    public override bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        return true;
    }

    public override bool update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (this.camera != null && this.camera != camera)
        {
            timeLeft = cameraFlashTime * 2.0f;
        }
        bool done = FadeToBlack_IsDone();
        if (!done && timeLeft > 0.0f)
        {
            timeLeft -= seconds;
            done = timeLeft <= 0.0f;
        }
        if (done)
        {
            FadeToBlack_FadeInFrom(new Vector(1.0f, 1.0f, 1.0f), cameraFlashTime, closeBy);
            base.stop();
        }
        return !done;
    }

    public override bool draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        return true;
    }
}

public partial class EngineTrailEffect
{
    public override float get_sphere(ref Vector center)
    {
        float r = strength * radius;
        if (r < 10.0f)
        {
            r = 10.0f;
        }
        Transform world = get_world_transform();
        center = world.Translation;
        return r;
    }

    public override bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        float fade = lod;
        shown = base.update_visibility(seconds, camera);
        if (!shown && fade > 0.0f)
        {
            float value = fade - seconds * 0.5f;
            if (value < 0.0f)
            {
                value = 0.0f;
            }
            lod = value;
            shown = true;
        }
        return shown;
    }

    public override void set_strength(float s)
    {
        strength = s;
        base.set_strength(s);
    }
}

public partial class BeamEffect
{

    public BeamEffect(int kind) : base(kind)
    {
        beamArch = null;
        shown = false;
        hit = false;
        player = false;
        playerShot = false;
        radius = 50.0f;
        elapsed = -1.0f;
        fading = -1.0f;
        passTime = 0.1f;
        beamEffects++;
    }

    protected override void Destruct()
    {
        beamEffects--;
        base.Destruct();
    }

    public override bool start_effect(EffectArch? effectArch)
    {
        beamArch = effectArch.vis_beam;
        if (beamArch == null)
        {
            return false;
        }

        kind = EFT_CODE_PROJ_EFFECT;
        EffectTypeInfo? info = EffectType_GetInfo(kind);
        if (info != null)
        {
            priority = info.priority;
        }
        stopped = false;
        add();
        if (codeBeam == null)
        {
            codeBeam = effectShapes.find_shape("code_beam");
            if (codeBeam == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/Effect.cpp", 1013,
                    "texture ( code_beam ) for BeamEffect not found");
                base.stop();
                return false;
            }
        }
        return true;
    }

    public override void stop()
    {
        if (hit)
        {
            base.stop();
            return;
        }
        add();
        detach();
        if (fading < 0.0f || fading > beamFadeTime)
        {
            fading = beamFadeTime;
        }
    }

    public override bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (codeBeam != null)
        {
            if (priority >= Effect_GetDetail())
            {
                Vector center = default;
                float sphere = get_sphere(ref center);
                Vector view = camera.InverseTransform.RotateTranslate(center);
                float depth = -view.Z;
                if (depth + sphere > camera.ZNear)
                {
                    EffectTypeInfo? info = EffectType_GetInfo(kind);
                    float distance = (info.pbubble[1] - info.pbubble[0]) * (1.0f - Effect_GetDetail()) + info.pbubble[0];
                    if (depth - sphere < distance)
                    {
                        EngineCamera engineCamera = (EngineCamera)camera;
                        shown = sphere >= global::System.MathF.Abs(view.X) * engineCamera.right.X + view.Z * engineCamera.right.Z &&
                            sphere >= global::System.MathF.Abs(view.Y) * engineCamera.top.Y + view.Z * engineCamera.top.Z;
                    }
                }
            }
            else
            {
                base.stop();
            }
        }
        return shown;
    }

    public override bool update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_PARTICLES) == 0)
        {
            return false;
        }
        if (!Timing_IsGameSuspended())
        {
            if (elapsed >= 0.0f)
            {
                elapsed += seconds;
            }
            else
            {
                elapsed = 0.0f;
            }
            if (fading > 0.0f)
            {
                fading -= seconds;
                if (fading <= 0.0f)
                {
                    base.stop();
                    return false;
                }
            }
        }
        return true;
    }

    public static void draw_batch(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        global::Liberty.Graphics.RenderPipeline? rp = ClientDALib.Pipeline;
        rp.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
        set_texture_stage_states(rp, 0, modulate_stage_states);
        set_texture_stage_states(rp, 1, disabled_stage_states);
        set_render_states(rp, vertex_color_states);
        rp.SetTexture(0, codeBeam.get_rp_handle(0));
        rp.SetRenderState(global::Liberty.Graphics.RenderState.Clipping, 1u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 1u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendOne);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendOne);
        uint lighting;
        rp.GetRenderState(global::Liberty.Graphics.RenderState.Lighting, out lighting);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
        global::Liberty.Rendering.PipelineExtensions.SetModelView(rp!, camera.InverseTransform);

        builder.SetPipeline(rp);
        builder.EndIndexed();
        builder.SetPipeline(null);

        rp.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, lighting);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        rp.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
        set_render_states(rp, no_vertex_color_states);
    }

    public override bool draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        shown = false;
        if (GetConfigOption((int)CONFIG_PARTICLES) == 0)
        {
            return false;
        }

        Transform world = Transform.Identity;
        get_world_transform(ref world);
        float travelled = 1.0f;
        if (elapsed < passTime)
        {
            travelled = elapsed / passTime;
        }
        float fade = 1.0f;
        if (fading > 0.0f)
        {
            fade = fading / beamFadeTime;
            if (fade <= 0.0f)
            {
                return false;
            }
        }

        if (!hit && travelled != 0.0f)
        {
            switch (beamArch.type)
            {
                case 0:
                    draw_spear(world, travelled, fade);
                    break;
                case 1:
                    draw_bolt(world, travelled, fade);
                    break;
            }
            return true;
        }
        draw_spear(world, 0.0f, fade);
        return true;
    }

    public bool draw_spear(in Transform world, float travelled, float fade)
    {
        float width = beamArch.core_width;
        if (travelled == 0.0f && playerShot && !Space_IsInside())
        {
            width = beamArch.flash_size;
        }
        float head = beamArch.head_width;
        if (head < width)
        {
            head = width;
        }
        float tip = beamArch.tip_length - width;
        float tail = beamArch.tail_length - width;

        Vector coreX = new Vector(width, 0.0f, 0.0f);
        Vector coreY = new Vector(0.0f, width, 0.0f);
        Vector headX = new Vector(head, 0.0f, 0.0f);
        Vector headY = new Vector(0.0f, head, 0.0f);
        Vector front = new Vector(0.0f, 0.0f, -(tip * travelled + width));
        Vector back = new Vector(0.0f, 0.0f, tail * travelled + width);
        Vector center = world.Translation;
        Vector cx = world * coreX;
        Vector cnx = world * -coreX;
        Vector cy = world * coreY;
        Vector cny = world * -coreY;
        Vector hx = world * headX;
        Vector hnx = world * -headX;
        Vector hy = world * headY;
        Vector hny = world * -headY;
        Vector f = world * front;
        Vector b = world * back;

        float u0 = 0.0f, u1 = 0.0f;
        TextureRange(beamArch.head_texture, 0.0f, 0.5f, 0.5f, 1.0f, ref u0, ref u1);
        float middle = (u0 + u1) * 0.5f;
        float t0 = 0.0f, t1 = 0.0f;
        TextureRange(beamArch.trail_texture, 0.0f, 0.45f, 0.55f, 1.0f, ref t0, ref t1);
        float headBrightness = fade * beamArch.head_brightness;
        float trailBrightness = fade * beamArch.trail_brightness;

        builder.Color3f(headBrightness * beamArch.core_color.X, headBrightness * beamArch.core_color.Y, headBrightness * beamArch.core_color.Z);
        builder.TexCoord2f(0.75f, middle);
        ushort c = builder.Vertex3f(center.X, center.Y, center.Z);
        builder.Color3f(headBrightness * beamArch.outter_color.X, headBrightness * beamArch.outter_color.Y, headBrightness * beamArch.outter_color.Z);
        builder.TexCoord2f(0.5f, u0);
        ushort ihx = builder.Vertex3f(hx.X, hx.Y, hx.Z);
        builder.TexCoord2f(0.5f, u1);
        ushort ihy = builder.Vertex3f(hy.X, hy.Y, hy.Z);
        builder.TexCoord2f(1.0f, u1);
        ushort ihnx = builder.Vertex3f(hnx.X, hnx.Y, hnx.Z);
        builder.TexCoord2f(1.0f, u0);
        ushort ihny = builder.Vertex3f(hny.X, hny.Y, hny.Z);

        builder.Color3f(trailBrightness * beamArch.core_color.X, trailBrightness * beamArch.core_color.Y, trailBrightness * beamArch.core_color.Z);
        builder.TexCoord2f(0.0f, t0);
        ushort tc = builder.Vertex3f(center.X, center.Y, center.Z);
        builder.Color3f(trailBrightness * beamArch.tip_color.X, trailBrightness * beamArch.tip_color.Y, trailBrightness * beamArch.tip_color.Z);
        builder.TexCoord2f(0.25f, t1);
        ushort itip = builder.Vertex3f(f.X, f.Y, f.Z);
        builder.Color3f(trailBrightness * beamArch.tail_color.X, trailBrightness * beamArch.tail_color.Y, trailBrightness * beamArch.tail_color.Z);
        builder.TexCoord2f(0.25f, t1);
        ushort itail = builder.Vertex3f(b.X, b.Y, b.Z);
        builder.Color3f(trailBrightness * beamArch.outter_color.X, trailBrightness * beamArch.outter_color.Y, trailBrightness * beamArch.outter_color.Z);
        builder.TexCoord2f(0.25f, t0);
        ushort icx = builder.Vertex3f(cx.X, cx.Y, cx.Z);
        ushort icnx = builder.Vertex3f(cnx.X, cnx.Y, cnx.Z);
        ushort icy = builder.Vertex3f(cy.X, cy.Y, cy.Z);
        ushort icny = builder.Vertex3f(cny.X, cny.Y, cny.Z);

        builder.IndexTriangle(c, ihx, ihy);
        builder.IndexTriangle(c, ihnx, ihy);
        builder.IndexTriangle(c, ihnx, ihny);
        builder.IndexTriangle(c, ihx, ihny);
        builder.IndexTriangle(tc, itip, icx);
        builder.IndexTriangle(tc, itip, icnx);
        builder.IndexTriangle(tc, itip, icy);
        builder.IndexTriangle(tc, itip, icny);
        builder.IndexTriangle(tc, itail, icx);
        builder.IndexTriangle(tc, itail, icnx);
        builder.IndexTriangle(tc, itail, icy);
        builder.IndexTriangle(tc, itail, icny);
        return true;
    }

    public bool draw_bolt(in Transform world, float travelled, float fade)
    {
        float width = beamArch.core_width;
        if (travelled == 0.0f)
        {
            width = beamArch.flash_size;
        }
        float head = beamArch.head_width;
        if (head < width)
        {
            head = width;
        }
        float tip = beamArch.tip_length - width;
        float tail = beamArch.tail_length - width;
        float core = beamArch.core_length;
        if (tip < 0.0f)
        {
            tip = 0.0f;
        }
        if (tail < 0.0f)
        {
            tail = 0.0f;
        }
        if (core < 0.0f)
        {
            core = 0.0f;
        }

        Vector coreX = new Vector(width, 0.0f, 0.0f);
        Vector coreY = new Vector(0.0f, width, 0.0f);
        Vector headX = new Vector(head, 0.0f, 0.0f);
        Vector headY = new Vector(0.0f, head, 0.0f);
        Vector offset = new Vector(0.0f, 0.0f, core * travelled);
        Vector front = new Vector(0.0f, 0.0f, -(tip * travelled + width));
        Vector back = new Vector(0.0f, 0.0f, tail * travelled + width);
        Vector center = world.Translation;
        Vector cx = world * coreX;
        Vector cnx = world * -coreX;
        Vector cy = world * coreY;
        Vector cny = world * -coreY;
        Vector hx = world * headX;
        Vector hnx = world * -headX;
        Vector hy = world * headY;
        Vector hny = world * -headY;
        Vector f = world * front;
        Vector b = world * (back + offset);
        Vector o = world * offset;
        Vector ox = world * (coreX + offset);
        Vector onx = world * (-coreX + offset);
        Vector oy = world * (coreY + offset);
        Vector ony = world * (-coreY + offset);

        float u0 = 0.0f, u1 = 0.0f;
        TextureRange(beamArch.head_texture, 0.0f, 0.5f, 0.5f, 1.0f, ref u0, ref u1);
        float middle = (u0 + u1) * 0.5f;
        float t0 = 0.0f, t1 = 0.0f;
        TextureRange(beamArch.trail_texture, 0.0f, 0.45f, 0.55f, 1.0f, ref t0, ref t1);
        float headBrightness = fade * beamArch.head_brightness;
        float trailBrightness = fade * beamArch.trail_brightness;

        builder.Color3f(headBrightness * beamArch.core_color.X, headBrightness * beamArch.core_color.Y, headBrightness * beamArch.core_color.Z);
        builder.TexCoord2f(0.75f, middle);
        ushort c = builder.Vertex3f(center.X, center.Y, center.Z);
        builder.Color3f(headBrightness * beamArch.outter_color.X, headBrightness * beamArch.outter_color.Y, headBrightness * beamArch.outter_color.Z);
        builder.TexCoord2f(0.5f, u0);
        ushort ihx = builder.Vertex3f(hx.X, hx.Y, hx.Z);
        builder.TexCoord2f(1.0f, u0);
        ushort ihy = builder.Vertex3f(hy.X, hy.Y, hy.Z);
        builder.TexCoord2f(1.0f, u1);
        ushort ihnx = builder.Vertex3f(hnx.X, hnx.Y, hnx.Z);
        builder.TexCoord2f(0.5f, u1);
        ushort ihny = builder.Vertex3f(hny.X, hny.Y, hny.Z);

        builder.Color3f(trailBrightness * beamArch.core_color.X, trailBrightness * beamArch.core_color.Y, trailBrightness * beamArch.core_color.Z);
        builder.TexCoord2f(0.0f, t1);
        ushort tc = builder.Vertex3f(center.X, center.Y, center.Z);
        builder.Color3f(trailBrightness * beamArch.tip_color.X, trailBrightness * beamArch.tip_color.Y, trailBrightness * beamArch.tip_color.Z);
        builder.TexCoord2f(0.25f, t0);
        ushort itip = builder.Vertex3f(f.X, f.Y, f.Z);
        builder.Color3f(trailBrightness * beamArch.outter_color.X, trailBrightness * beamArch.outter_color.Y, trailBrightness * beamArch.outter_color.Z);
        builder.TexCoord2f(0.25f, t1);
        ushort icx = builder.Vertex3f(cx.X, cx.Y, cx.Z);
        ushort icnx = builder.Vertex3f(cnx.X, cnx.Y, cnx.Z);
        ushort icy = builder.Vertex3f(cy.X, cy.Y, cy.Z);
        ushort icny = builder.Vertex3f(cny.X, cny.Y, cny.Z);
        builder.Color3f(trailBrightness * beamArch.sec_core_color.X, trailBrightness * beamArch.sec_core_color.Y,
            trailBrightness * beamArch.sec_core_color.Z);
        builder.TexCoord2f(0.0f, t0);
        ushort io = builder.Vertex3f(o.X, o.Y, o.Z);
        builder.Color3f(trailBrightness * beamArch.tail_color.X, trailBrightness * beamArch.tail_color.Y, trailBrightness * beamArch.tail_color.Z);
        builder.TexCoord2f(0.25f, t1);
        ushort itail = builder.Vertex3f(b.X, b.Y, b.Z);
        builder.Color3f(trailBrightness * beamArch.sec_outter_color.X, trailBrightness * beamArch.sec_outter_color.Y,
            trailBrightness * beamArch.sec_outter_color.Z);
        builder.TexCoord2f(0.25f, t0);
        ushort iox = builder.Vertex3f(ox.X, ox.Y, ox.Z);
        ushort ionx = builder.Vertex3f(onx.X, onx.Y, onx.Z);
        ushort ioy = builder.Vertex3f(oy.X, oy.Y, oy.Z);
        ushort iony = builder.Vertex3f(ony.X, ony.Y, ony.Z);

        builder.IndexTriangle(c, ihx, ihy);
        builder.IndexTriangle(c, ihnx, ihy);
        builder.IndexTriangle(c, ihnx, ihny);
        builder.IndexTriangle(c, ihx, ihny);
        builder.IndexTriangle(tc, itip, icx);
        builder.IndexTriangle(tc, itip, icnx);
        builder.IndexTriangle(tc, itip, icy);
        builder.IndexTriangle(tc, itip, icny);
        builder.IndexQuad(tc, io, iox, icx);
        builder.IndexQuad(tc, io, ionx, icnx);
        builder.IndexQuad(tc, io, ioy, icy);
        builder.IndexQuad(tc, io, iony, icny);
        builder.IndexTriangle(io, itail, iox);
        builder.IndexTriangle(io, itail, ionx);
        builder.IndexTriangle(io, itail, ioy);
        builder.IndexTriangle(io, itail, iony);
        return true;
    }

    public void set_speed(float speed)
    {
        if (beamArch != null)
        {
            passTime = (beamArch.core_length + beamArch.tail_length + 7.5f) / speed;
        }
        else
        {
            passTime = 50.0f / speed;
        }
    }

    public void set_hit(bool hitSomething, bool hitPlayer)
    {
        hit = hitSomething;
        player = hitPlayer;
    }
}

public static partial class Globals
{
    public static float Effect_GetDetail()
    {
        return detail;
    }

    public static float Effect_GetPerfOption()
    {
        return 1.0f - detail;
    }

    public static int Effect_LoadShapes()
    {
        int result = 0;
        foreach (UniqueCacheString file in shapeFiles)
        {
            result = effectShapes.load(file, null);
        }
        if (ClientDALib.FxRuntime != null && meshFactory.ptr == null && FxMesh_CreateFactory(ref meshFactory.ptr))
        {
            ClientDALib.FxRuntime.MeshFactory = meshFactory.ptr;
        }
        return result;
    }

    public static void Effect_Shutdown()
    {
        Effect_RemoveAll();
        meshFactory.free();
        effectShapes.unload();
        ParticleHeap().Shrink();
    }

    public static void Effect_AddShapeFile(string? file)
    {
        shapeFiles.push_back(new UniqueCacheString(file));
    }

    public static void Effect_ClearShapeFiles()
    {
        shapeFiles.clear();
    }

    public static void Effect_RemoveAll()
    {
        foreach (EffectKindList list in lists)
        {
            while (list.tail != null)
            {
                Effect effect = list.tail.effect;
                effect.stop();
                Unlist(effect);
            }
        }
    }

    public static void Effect_DrawList(global::Liberty.Engine.Cameras.IRenderCamera? camera, float seconds, int kind)
    {
        if (GetConfigOption((int)CONFIG_EFFECTS) == 0)
        {
            return;
        }

        glPerspectiveCamera(camera);
        using ScopedRenderState zfunc = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        using ScopedRenderState dither = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.DitherEnable, 0u);
        QuadCache.SetGroup(new QuadGroup("effects"));

        if (ClientDALib.Alchemy != null)
        {
            ClientDALib.Alchemy.Batching = GetConfigOption((int)CONFIG_BATCH_PARTICLES) != 0;
            (bool UseDynamicVertexBuffer, bool CopyToDynamicVertexBuffer) settings = default;
            settings.UseDynamicVertexBuffer = GetConfigOption((int)CONFIG_USE_DYN_VB) == 1;
            settings.CopyToDynamicVertexBuffer = GetConfigOption((int)CONFIG_COPY_TO_DYN_VB) == 1;
            ClientDALib.Alchemy.Settings = settings;
        }
        ClientDALib.MaterialBatcher.SetBinPriority(1, -1);

        if (seconds > 0.1f)
        {
            seconds = 0.1f;
        }

        if (kind < EFT_CUSTOM_EFFECTS && GetConfigOption((int)CONFIG_PARTICLES) != 0 && ClientDALib.Alchemy != null && ClientDALib.Alchemy.Begin())
        {
            if (kind >= 0)
            {
                Effect_UpdateKind(camera, seconds, kind);
            }
            else
            {
                for (int i = 0; i < EFT_CUSTOM_EFFECTS; i++)
                {
                    Effect_UpdateKind(camera, seconds, i);
                }
            }
            ClientDALib.Alchemy.End();
        }

        if (kind < 0)
        {
            bool beams = beamEffects != 0 && codeBeam != null;
            if (beams)
            {
                BeamEffect.builder.Reset();
            }
            for (int i = EFT_CODE_PROJ_EFFECT; i <= EFT_FLASHLIGHT; i++)
            {
                Effect_UpdateKind(camera, seconds, i);
            }
            if (beams)
            {
                BeamEffect.draw_batch(camera);
            }
        }

        {
            using ScopedRenderState flushZfunc = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            using ScopedRenderState zwrite = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
            QuadCache.Flush(ClientDALib.Pipeline, QuadCache.currentGroupKey);
        }
        ClientDALib.MaterialBatcher.SetBinSortOrder(1, 2);
    }

    public static void Effect_UpdateKind(global::Liberty.Engine.Cameras.IRenderCamera? camera, float seconds, int kind)
    {
        EffectLink? next = lists[kind].tail;
        while (next != null)
        {
            Effect effect = next.effect;
            next = next.prev;
            if (!effect.stopped)
            {
                if (effect.instance == -1)
                {
                    effect.transform.Translation += effect.velocity * seconds;
                }
                bool seen = effect.update_visibility(seconds, camera);
                if (!EffectType_GetInfo(effect.kind).exist_offscreen && !seen)
                {
                    effect.stop_Own();
                }
                else if (effect.update(seconds, camera) && seen)
                {
                    effect.draw(camera);
                }
                if (effect.stopped || !effect.is_active())
                {
                    Unlist(effect);
                }
            }
            else
            {
                Unlist(effect);
            }
        }
    }

    public static void CensusEffectShapes(CensusWriter census)
    {
        census.section("client.effect_shape");
        census.integer("effect_shape.file.count", (long)shapeFiles.size());
        for (int i = 0; i < shapeFiles.size(); i++)
        {
            using CensusScope scope = new(census, "effect_shape.file[%u]", (uint)i);
            census.text("", CensusDataPath(shapeFiles[i].value));
        }
        CensusShapeMap(census, "effect_shape", effectShapes);
    }
}

internal static partial class Effect_cpp
{
    internal static StdVector<UniqueCacheString> shapeFiles = new();
    internal static EffectKindList[] lists = Arrays.New<EffectKindList>(EFT_NUMTYPES + 1);

    internal static void Unlist(Effect? effect)
    {
        if (effect.link.effect != null)
        {
            effect.link.effect = null;
            lists[effect.kind].remove(effect.link);
            effect.release();
        }
    }

    internal static global::Liberty.Game.Runtime.ComPtr<global::Liberty.Rendering.Alchemy.IFxMeshFactory> meshFactory = new();

    internal static Heap? ParticleHeap_heap;

    internal static Heap ParticleHeap()
    {
        ParticleHeap_heap ??= new Heap(0, -1);
        return ParticleHeap_heap;
    }

    internal static float detail = 1.0f;
    internal const float beamFadeTime = 0.3f;
    internal static Shape? codeBeam;
    internal static int beamEffects = 0;
    internal const float cameraFlashTime = 0.4f;
    internal const float cameraFlashFar = 3000.0f;
    internal const float cameraFlashNear = 2000.0f;

    public partial class GenericEffectPerf : PerfOptions.CallbackClass
    {
        public GenericEffectPerf() : base("generic_effect_perf", null)
        {
        }

        public override void apply(float v)
        {
            detail = 1.0f - v;
        }
    }

    internal static PerfOptions.Registrar genericEffectOption;

    internal static void TextureRange(int type, float a0, float a1, float b0, float b1, ref float from, ref float to)
    {
        if (type == 1)
        {
            from = a0;
            to = a1;
        }
        else
        {
            from = b0;
            to = b1;
        }
    }
}
