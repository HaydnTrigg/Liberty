using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Platform;

namespace Liberty.Client.Flight;

public class HudReceiver : Window3D, IHudItem
{
    public override void UpdateDisabled()
    {
        Update();
    }

    internal CommSpeaker _playerSpeaker = new();
    internal CommSpeaker _otherSpeaker = new();
    internal CommChannel _playerChannel;
    internal CommChannel _otherChannel;
    public LibraryTexture Backdrop = new();
    public Matrix3 HeadRotation;
    public Vector MaleOffset;
    public Vector FemaleOffset;
    public GameCamera HeadCamera = new();
    public EngineLight? HeadLight;
    public Window3D? LowEndButton;

    public HudItemState ItemState { get; } = new();

    public static bool IsSpeaker(ObjectId id)
    {
        if (s_instance == null)
        {
            return false;
        }
        SimpleObject? @object = s_instance._otherSpeaker.SenderObject.Get();
        if (@object != null && @object.Id == id)
        {
            return true;
        }
        @object = s_instance._playerSpeaker.SenderObject.Get();
        return @object != null && @object.Id == id;
    }

    public static bool IsSpeakerShown()
    {
        return s_instance != null && s_instance._playerSpeaker._view.Shown && !Letterbox.IsOn();
    }

    public static void PreloadHead(in Costume costume)
    {
        if (s_instance != null && CommHeadCache.Instance().GetOrCreate(costume) == null)
        {
            GameLog.Warning($"Failed to load costume {costume.Body}/{costume.Head}");
        }
    }

    public static LibraryTexture StaticTexture = new();
    public static StaticBlendMode StaticBlend = StaticBlendMode.AlphaAdditive;

    internal const byte StaticIntensity = 255;

    internal static CommDucking s_ducking = new();

    internal static HudReceiver? s_instance;

    internal static bool IsCostumeEmpty(in Costume costume)
    {
        return costume.Head == 0 && costume.Body == 0 && costume.LeftHand == 0 && costume.RightHand == 0 &&
            costume.AccessoryCount == 0;
    }

    internal static void DrawStatic(global::Liberty.Platform.Interop.Rect rect)
    {
        if (StaticTexture.Texture == 0)
        {
            StaticTexture.Load("static");
        }
        OpenGl.OrthoScreen();
        OpenGl.BindTexture(StaticTexture.GetPipelineHandle(0));
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.Color3ub(StaticIntensity, StaticIntensity, StaticIntensity);
        switch (StaticBlend)
        {
            case StaticBlendMode.Alpha:
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
                break;

            case StaticBlendMode.AlphaAdditive:
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.One);
                break;

            case StaticBlendMode.ColorSquared:
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceColor, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
                break;

            case StaticBlendMode.ColorSquaredAdditive:
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceColor, global::Liberty.Graphics.BlendFactor.One);
                break;

            case StaticBlendMode.Premultiplied:
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
                break;

            case StaticBlendMode.HalfAdditive:
                OpenGl.Color3ub(0x80, 0x80, 0x80);
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.One);
                break;

            case StaticBlendMode.Opaque:
                OpenGl.Disable(GlCapability.Blend);
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceColor, global::Liberty.Graphics.BlendFactor.InverseSourceColor);
                break;

            default:
                return;
        }
        int random = GameRandom.Next(1 << 12);
        float offsetU = (random & 0xFF) * (1.0f / 256.0f);
        float offsetV = ((random >> 4) & 0xFC) * (1.0f / 256.0f);
        float left = (float)rect.Left;
        float top = (float)rect.Top;
        float right = (float)rect.Right;
        float bottom = (float)rect.Bottom;
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.TexCoord2f(offsetU, offsetV);
        OpenGl.Vertex3f(left, top, 0.0f);
        OpenGl.TexCoord2f(offsetU + 1.0f, offsetV);
        OpenGl.Vertex3f(right, top, 0.0f);
        OpenGl.TexCoord2f(offsetU + 1.0f, offsetV + 1.0f);
        OpenGl.Vertex3f(right, bottom, 0.0f);
        OpenGl.TexCoord2f(offsetU, offsetV + 1.0f);
        OpenGl.Vertex3f(left, bottom, 0.0f);
        OpenGl.End();
    }

    public HudReceiver(IniFileReader ini)
    {
        base.Setup(null, null);
        HeadLight = null;
        HeadCamera.SetClip(1.4f, 50.0f);
        while (ini.ReadValue())
        {
            if (_playerSpeaker._view.Read(ini))
            {
                continue;
            }
            if (ini.IsValue("speaker_offset"))
            {
                GameLog.Warning(
                    $"speaker_offset is obsolete in hud ini file {ini.GetFileName()}, " +
                    "use male_speaker_offset or female_speaker_offset instead");
            }
            else if (ini.IsValue("male_speaker_offset"))
            {
                float z = ini.GetValueFloat(2);
                float y = ini.GetValueFloat(1);
                float x = ini.GetValueFloat(0);
                MaleOffset = new Vector(x, y, z);
            }
            else if (ini.IsValue("female_speaker_offset"))
            {
                float z = ini.GetValueFloat(2);
                float y = ini.GetValueFloat(1);
                float x = ini.GetValueFloat(0);
                FemaleOffset = new Vector(x, y, z);
            }
            else if (ini.IsValue("speaker_rotate"))
            {
                float z = ini.GetValueFloat(2);
                float y = ini.GetValueFloat(1);
                float x = ini.GetValueFloat(0);
                HeadRotation = OrientationMatrices.FromEulerAngles(new Vector(x, y, z));
            }
            else if (ini.IsValue("video_fovx"))
            {
                HeadCamera.SetFovX(ini.GetValueFloat(0));
            }
            else if (ini.IsValue("backdrop"))
            {
                Backdrop.Load(ini.GetValueString());
            }
        }

        HeadLight = new EngineLight(LightType.Invalid);
        HeadLight.SetType(LightType.Point, false);
        HeadLight.SetPosition(new Vector(0.23f, 0.31f, -0.92f));
        Rgb gray = new Rgb { R = 128, G = 128, B = 128 };
        HeadLight.SetColor(gray);
        HeadLight.SetFalloff(1e9f);
        if (!HeadLight.Enable())
        {
            HeadLight.Delete();
            HeadLight = null;
        }

        _playerSpeaker.HeadRotation = HeadRotation;
        _playerSpeaker.MaleOffset = MaleOffset;
        _playerSpeaker.FemaleOffset = FemaleOffset;
        _playerSpeaker._view.WindowPosition = new Vector(-1.068f, 0.65f, -2.392f);
        _playerChannel = new CommChannel(RadioInbox.Player, _playerSpeaker);
        _otherChannel = new CommChannel(RadioInbox.Others, _otherSpeaker);
        s_ducking.Reset();
        s_instance = this;

        LowEndButton = WindowManager.CreateWindow("LowEndCommButton", "ButtonControl", this, null);
        if (LowEndButton != null)
        {
            ((ButtonControl)LowEndButton).Initialize("interface\\HUD\\HUD_genericcomm.3db", null, null,
                null, new Vector(-0.1617f, 0.0986f, -0.362f), null, new Vector(0.0f, 0.0f, 0.0f), false, false,
                StringId.None, StringId.None, UserCommand.None);
            LowEndButton.Hide();
        }
    }

    protected override void Destruct()
    {
        WindowManager.Destroy(LowEndButton);
        Backdrop.Release();
        HeadLight?.Delete();
        HeadLight = null;
        CommHeadCache.Instance().Clear();
        s_instance = null;
        HeadCamera.Delete();
        Backdrop.Delete();
        _otherSpeaker.Delete();
        _playerSpeaker.Delete();
        ItemState.Delete();
        base.Destruct();
    }

    public virtual bool Keep()
    {
        RadioInbox.Player.Count = 0;
        RadioInbox.Others.Count = 0;
        return true;
    }

    public override void Update()
    {
        if (LowEndButton != null)
        {
            if (_playerSpeaker._view.Shown &&
                (!(PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.UseDynamicCommHead) > 0.0f) || _playerSpeaker.NoHead))
            {
                LowEndButton.Show();
            }
            else
            {
                LowEndButton.Hide();
            }
        }

        if (FrameTiming.IsGameSuspended())
        {
            return;
        }
        base.Update();
        float delta = (float)FrameTiming.GetDelta();
        UpdateChannel(_playerChannel, delta);
        UpdateChannel(_otherChannel, delta);
        float level = s_ducking.Fade(delta);
        if (_otherChannel._speaker != null)
        {
            _otherChannel._speaker.DuckingLevel = level;
        }
        _playerSpeaker.Update(delta, HeadCamera);
    }

    public override void Draw()
    {
        if (Letterbox.IsOn() || NeuroNetNavMap.IsOpen() || WindowManager.Find("NN_Trade") != null)
        {
            return;
        }

        uint texture = Backdrop.GetPipelineHandle(0);
        CommView view = _playerSpeaker._view;
        if (view.Shown)
        {
            _playerSpeaker.DrawFrame();
            if (PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.UseDynamicCommHead) > 0.0f)
            {
                if (_playerSpeaker.Head != null && _playerSpeaker.Head.Deformable != null)
                {
                    _playerSpeaker.DrawHead(HeadCamera, HeadLight, texture);
                    OpenGl.SetViewportToCamera(WindowManager.Camera);
                }
                OpenGl.SetViewportToCamera(WindowManager.Camera);
                view.Draw();
                OpenGl.OrthoScreen();
                OpenGl.Disable(GlCapability.CullFace);
                if (view.ShowStatic)
                {
                    DrawStatic(view.StaticRect);
                }
            }
            OpenGl.SetViewportToCamera(WindowManager.Camera);
            OpenGl.SetCamera(WindowManager.Camera);
        }
        base.Draw();
    }

    public int GetPriority(RadioMessage message)
    {
        int highest = -100;
        VoiceProfile? profile = VoiceProfile.Find(message.Voice);
        if (profile != null)
        {
            for (int lineIndex = 0; lineIndex < message.LineCount; lineIndex++)
            {
                ArchetypeClient.SoundArchetype? sound = profile.FindLine(message.Lines[lineIndex]);
                if (sound != null && sound.GetPriority() > highest)
                {
                    highest = sound.GetPriority();
                }
            }
        }
        return highest;
    }

    public void Complete(RadioMessage message)
    {
        if (GameMode.IsSinglePlayer())
        {
            uint lastLine = message.LineCount > 0 ? message.Lines[message.LineCount - 1] : (uint)message.Name;
            ClientMain.Server.CommComplete(message.Sender, message.Receiver, lastLine,
                message.Result);
        }
    }

    public bool SetVolume(RadioMessage message)
    {
        message.Volume = 0.0f;
        if (ItemState.Target.Get() == null || message.Sender == ObjectId.None)
        {
            return true;
        }

        EquippedObject? @object = EquippedObject.Cast(ObjectDatabase.FindById(message.Sender, ObjectKind.Any));
        if (@object == null)
        {
            return false;
        }
        if (message.FromPlayer())
        {
            return true;
        }

        float distance = (@object.GetPosition() - ItemState.RequiredTarget.GetPosition()).Magnitude() - @object.GetRadius();
        if (message.ToPlayer())
        {
            if (CommConstants.PlayerFarDistance > distance)
            {
                message.Volume = 0.0f;
            }
            else
            {
                message.Volume = CommConstants.PlayerFarDistanceAttenuation;
            }
            return true;
        }

        float maxDistance;
        float startAttenuation;
        float maxDistanceAttenuation;
        if (GetPriority(message) > CommConstants.WallaPriorityCutoff)
        {
            maxDistance = CommConstants.ChatterMaxDistance;
            startAttenuation = CommConstants.ChatterStartAttenuation;
            maxDistanceAttenuation = CommConstants.ChatterMaxDistanceAttenuation;
        }
        else
        {
            maxDistance = CommConstants.WallaMaxDistance;
            startAttenuation = CommConstants.WallaStartAttenuation;
            maxDistanceAttenuation = CommConstants.WallaMaxDistanceAttenuation;
        }
        if (distance <= 0.0f)
        {
            message.Volume = startAttenuation;
        }
        else if (distance > maxDistance)
        {
            return false;
        }
        else
        {
            message.Volume = (maxDistanceAttenuation - startAttenuation) * (distance / maxDistance) + startAttenuation;
        }
        return true;
    }

    internal void Play(CommChannel channel, RadioMessage message)
    {
        VoiceProfile? profile = VoiceProfile.Find(message.Voice);
        if (profile == null)
        {
            GameLog.Warning($"invalid VOICE id ({message.Voice}) attempted to speak");
            return;
        }

        if (!SetVolume(message))
        {
            message.Result = CommResult.CutOff;
            Complete(message);
            return;
        }

        channel.Priority = GetPriority(message);
        channel.Playing = true;
        bool toPlayer = message.ToPlayer();
        bool fromPlayer = message.FromPlayer();
        if (!toPlayer && !fromPlayer)
        {
            channel._speaker.PlayVoice(message, true);
            return;
        }

        bool letterbox = Letterbox.IsOn();
        if (toPlayer && !fromPlayer && !IsCostumeEmpty(message.Costume) && !letterbox)
        {
            CommSpeaker speaker = channel._speaker;
            InterfaceSound.PlayOrRestart(InterfaceSoundId.CommWindow);
            EquippedObject? from = EquippedObject.Cast(ObjectDatabase.FindById(message.Sender, ObjectKind.Any));
            speaker.ShowFace(from, message.Costume, message.Name, profile, this);
            speaker.Speak(message, false, true, false);
        }
        else
        {
            channel._speaker.PlayVoice(message, !letterbox);
        }
    }

    internal void UpdateChannel(CommChannel channel, float delta)
    {
        bool done = channel._speaker.UpdateMessage(delta);
        if (done)
        {
            channel.Priority = 0;
            channel.Playing = false;
        }

        RadioMessage message = new RadioMessage();
        if (!channel.Inbox.Peek(message))
        {
            return;
        }

        int priority = GetPriority(message);
        bool dropped = false;
        if (priority < 0 && channel.Playing && priority < channel.Priority)
        {
            RadioMessage next = new RadioMessage();
            channel.Inbox.Pop(next);
            dropped = true;
            next.Result = CommResult.CutOff;
            Complete(next);
        }
        if (channel.Playing && channel.Priority < 0 && priority > channel.Priority)
        {
            channel._speaker.CutOff();
        }
        if (dropped)
        {
            return;
        }

        if (done)
        {
            channel.Inbox.Pop(message);
            Play(channel, message);
        }
        else if (priority <= CommConstants.ConflictPriorityCutoff)
        {
            RadioMessage next = new RadioMessage();
            channel.Inbox.Pop(next);
            next.Result = CommResult.CutOff;
            Complete(next);
        }
    }
}
