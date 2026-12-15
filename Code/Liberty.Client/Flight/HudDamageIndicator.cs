using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class HudDamageIndicator : WindowControl, IHudItem
{
    public DamageArrow Top;
    public DamageArrow Bottom;
    public DamageArrow Left;
    public DamageArrow Right;

    public HudItemState ItemState { get; } = new();

    public HudDamageIndicator()
    {
        Top = new DamageArrow(s_arrowModel, 180.0f);
        Bottom = new DamageArrow(s_arrowModel, 0.0f);
        Left = new DamageArrow(s_arrowModel, -90.0f);
        Right = new DamageArrow(s_arrowModel, 90.0f);
        Instance = this;
        Setup(null, null);
        Name = "HUD_DamageIndicator";
        Type = "HUD_DamageIndicator";
    }

    protected override void Destruct()
    {
        Instance = null;
        Right.Delete();
        Left.Delete();
        Bottom.Delete();
        Top.Delete();
        base.Destruct();
        ItemState.Delete();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        return base.Setup(parent, setup);
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.Hud) || Space.GetPlayer() == null)
        {
            return;
        }
        Bottom.Draw(InterfaceColors.Red);
        Top.Draw(InterfaceColors.Red);
        Left.Draw(InterfaceColors.Red);
        Right.Draw(InterfaceColors.Red);
    }

    public override void Update()
    {
        if (Mouse.IsEnabled() && Space.GetPlayer() != null)
        {
            SetHidden(false);
            Active = true;
        }
        else
        {
            SetHidden(true);
        }

        double delta = FrameTiming.GetDelta();
        DamageArrow.Fade(Bottom, delta);
        DamageArrow.Fade(Top, delta);
        DamageArrow.Fade(Left, delta);
        DamageArrow.Fade(Right, delta);
        base.Update();
    }

    public override void UpdateDisabled()
    {
        if (Mouse.IsEnabled() && Space.GetPlayer() != null)
        {
            SetHidden(false);
        }

        double delta = FrameTiming.GetDelta();
        DamageArrow.Fade(Bottom, delta);
        DamageArrow.Fade(Top, delta);
        DamageArrow.Fade(Left, delta);
        DamageArrow.Fade(Right, delta);
        base.UpdateDisabled();
    }

    public void AddMunitionHit(in Vector position, in Vector velocity)
    {
        AddHit(position + velocity * -1000.0f);
    }

    public void AddCollision(in Vector position)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
        {
            return;
        }
        LightSide(this, player.GetTransform().InverseRotateTranslate(position));
    }

    public void AddExplosion(in Vector position)
    {
        AddHit(position);
    }

    public void AddHit(in Vector position)
    {
        ClientGameObject? player = Space.GetPlayer();
        if (player == null)
        {
            return;
        }

        float radius = 0.0f;
        Vector center = default;
        player.GetPhysicalRadius(ref radius, ref center);
        Transform nose = new Transform(player.GetOrientation(), center);
        nose.Translation += nose.Rotate(new Vector(0.0f, 0.0f, -radius));
        Vector local = nose.InverseRotateTranslate(position);

        float z = global::System.MathF.Abs(local.Z);
        if (z > global::System.MathF.Abs(local.X) && z > global::System.MathF.Abs(local.Y))
        {
            if (local.Z < 0.0f)
            {
                return;
            }
            DamageArrow.AddLight(Top, BehindNoseLight);
            DamageArrow.AddLight(Bottom, BehindNoseLight);
            DamageArrow.AddLight(Left, BehindNoseLight);
            DamageArrow.AddLight(Right, BehindNoseLight);
        }
        LightSide(this, local);
    }

    public static HudDamageIndicator? Instance;

    internal const float BehindNoseLight = 0.35f;

    internal static readonly string? s_arrowModel = "interface\\hud\\HUD_damagebottom.3db";

    internal static void LightSide(HudDamageIndicator indicator, in Vector local)
    {
        Matrix3 turn = new Matrix3();
        turn.SetZRotation(MathConstants.Pi / 8);
        Vector side = Matrix3.TransposeMultiply(turn, local);
        if (side.Y > 0.0f)
        {
            DamageArrow.AddLight(side.X > 0.0f ? indicator.Top : indicator.Left, DamageArrow.HitLight);
        }
        else
        {
            DamageArrow.AddLight(side.X > 0.0f ? indicator.Right : indicator.Bottom, DamageArrow.HitLight);
        }
    }
}
