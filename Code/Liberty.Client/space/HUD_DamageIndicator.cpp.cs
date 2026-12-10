
namespace Liberty.Client;
using static Liberty.Client.HUD_DamageIndicator_cpp;

public partial class DamageArrow
{

    public DamageArrow(string? file, float angle)
    {
        time = 0.0f;
        model.load(file, null, true);
        if (model.instance == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: HUD_DamageIndicator is missing: %s.", "Lancer/space/HUD_DamageIndicator.cpp",
                82, file);
            return;
        }
        Transform transform = Transform.Identity;
        transform.Translation = new Vector(0.0f, 0.0f, -1.0f);
        transform.Orientation.SetZRotation(angle * MathConstants.DegreesToRadians);
        model.set_transform(transform);
        model.update();
    }

    protected virtual void Destruct()
    {
        if (model.instance != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            model.release();
        }
        model.Delete();
    }

    public void Delete() => Destruct();

    public void draw(in RGBA @base)
    {
        float alpha = time / HIT_LIGHT;
        if (alpha > 0.0f)
        {
            RGBA color = new RGBA();
            color.set(@base.r / 255.0f, @base.g / 255.0f, @base.b / 255.0f, MAX_ALPHA < alpha ? MAX_ALPHA : alpha);
            model.set_color(color);
            ((ObjectHandle)model).draw(interfaceCamera, 0);
        }
    }
}

public partial class HUD_DamageIndicator
{
    public HUD_DamageIndicator(INI_Reader ini)
    {
        top = new DamageArrow(ARROW_MODEL, 180.0f);
        bottom = new DamageArrow(ARROW_MODEL, 0.0f);
        left = new DamageArrow(ARROW_MODEL, -90.0f);
        right = new DamageArrow(ARROW_MODEL, 90.0f);
        damageIndicator = this;
        HUDItem_state.name = "DamageIndicator";
        setup(null, 0);
        name = "HUD_DamageIndicator";
        type = "HUD_DamageIndicator";
    }

    protected override void Destruct()
    {
        damageIndicator = null;
        right.Delete();
        left.Delete();
        bottom.Delete();
        top.Delete();
        base.Destruct();
        HUDItem_state.Delete();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        move_to(transform.Translation);
        return base.setup(parent, param);
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_HUD) == 0 || Space_GetPlayer() == null)
        {
            return;
        }
        bottom.draw(colorRed);
        top.draw(colorRed);
        left.draw(colorRed);
        right.draw(colorRed);
    }

    public override void update()
    {
        if (Mouse_IsEnabled() && Space_GetPlayer() != null)
        {
            set_hidden(false);
            active = true;
        }
        else
        {
            set_hidden(true);
        }

        double dt = Timing_GetDelta();
        FadeArrow(bottom, dt);
        FadeArrow(top, dt);
        FadeArrow(left, dt);
        FadeArrow(right, dt);
        base.update();
    }

    public override void update_disabled()
    {
        if (Mouse_IsEnabled() && Space_GetPlayer() != null)
        {
            set_hidden(false);
        }

        double dt = Timing_GetDelta();
        FadeArrow(bottom, dt);
        FadeArrow(top, dt);
        FadeArrow(left, dt);
        FadeArrow(right, dt);
        base.update_disabled();
    }

    public void add_munition_hit(in Vector position, in Vector velocity)
    {
        add_hit(position + velocity * -1000.0f);
    }

    public void add_collision(in Vector position)
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }
        LightSide(this, player.get_transform().InverseRotateTranslate(position));
    }

    public void add_explosion(in Vector position, float radius)
    {
        add_hit(position);
    }

    public void add_hit(in Vector position)
    {
        GameObject? player = Space_GetPlayer();
        if (player == null)
        {
            return;
        }

        float radius = 0.0f;
        Vector center = default;
        player.get_physical_radius(ref radius, ref center);
        Transform nose = new Transform(player.get_orientation(), center);
        nose.Translation += nose.Rotate(new Vector(0.0f, 0.0f, -radius));
        Vector local = nose.InverseRotateTranslate(position);

        float z = global::System.MathF.Abs(local.Z);
        if (z > global::System.MathF.Abs(local.X) && z > global::System.MathF.Abs(local.Y))
        {
            if (local.Z < 0.0f)
            {
                return;
            }
            LightArrow(top, NEAR_LIGHT);
            LightArrow(bottom, NEAR_LIGHT);
            LightArrow(left, NEAR_LIGHT);
            LightArrow(right, NEAR_LIGHT);
        }
        LightSide(this, local);
    }
}

internal static partial class HUD_DamageIndicator_cpp
{
    internal static HUDFACTORY<HUD_DamageIndicator> factory;
    internal const float MAX_LIGHT = 1.0f;
    internal const float NEAR_LIGHT = 0.35f;
    internal const float HIT_LIGHT = 0.7f;
    internal const float MAX_ALPHA = 0.8f;
    internal static readonly string? ARROW_MODEL = "interface\\hud\\HUD_damagebottom.3db";

    internal static void LightArrow(DamageArrow arrow, float amount)
    {
        float lit = arrow.time + amount;
        arrow.time = MAX_LIGHT < lit ? MAX_LIGHT : lit;
    }

    internal static void FadeArrow(DamageArrow arrow, double dt)
    {
        if (arrow.time > 0.0f)
        {
            arrow.time = (float)(arrow.time - dt);
        }
        else
        {
            arrow.time = 0.0f;
        }
    }

    internal static void LightSide(HUD_DamageIndicator indicator, in Vector local)
    {
        Matrix3 turn = new Matrix3();
        turn.SetZRotation(MathConstants.Pi / 8);
        Vector side = Matrix3.TransposeMultiply(turn, local);
        if (side.Y > 0.0f)
        {
            LightArrow(side.X > 0.0f ? indicator.top : indicator.left, HIT_LIGHT);
        }
        else
        {
            LightArrow(side.X > 0.0f ? indicator.right : indicator.bottom, HIT_LIGHT);
        }
    }
}
