using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class CommSpeaker : CommVoice
{
    public CommSpeaker()
    {
        Head = null;
        NoHead = false;
        MessageNameIds = StringId.None;
        SilenceLeft = 0.0f;
        Speaking = false;
        Sender = ObjectId.None;
        Receiver = ObjectId.None;
        LastLine = 0;
        TextWindow = null;
    }

    protected override void Destruct()
    {
        Release();
        _view.Delete();
        base.Destruct();
    }

    public void PlayVoice(RadioMessage message, bool pan)
    {
        Release();
        Speak(message, false, false, pan);
    }

    public void CloseView()
    {
        if (_view.Close())
        {
            Head = null;
            if (TextWindow != null)
            {
                TextWindow.Hide();
            }
        }
    }

    public void Speak(RadioMessage message, bool playStatic, bool duck, bool pan)
    {
        Play(message, playStatic, duck, pan, ref Sender, ref Receiver, ref LastLine);
        SilenceLeft = message.RadioSilence;
    }

    internal CommView _view = new();
    public EngineCharacter? Head;
    public bool NoHead;
    public Matrix3 HeadRotation;
    public Vector MaleOffset;
    public Vector FemaleOffset;
    public StringId MessageNameIds;
    public float SilenceLeft;
    public Window3D? TextWindow;
    public bool Speaking;
    public ObjectId Sender;
    public ObjectId Receiver;
    public uint LastLine;

    internal const float BackdropU = 1.0f;
    internal const float BackdropV = 1.0f;
    internal const float BackdropDepth = -30.0f;

    internal const float FrameSize = 0.207f;

    internal static void LoadText(StringId ids, ref string text)
    {
        if (ResourceStrings.Load(ids, ref text, 256) == 0)
        {
            text = "";
        }
    }

    public void Release()
    {
        if (TextWindow != null)
        {
            WindowManager.Destroy(TextWindow);
            TextWindow = null;
        }
        Stop();
        Head = null;
        NoHead = false;
        Speaking = false;
        Sender = ObjectId.None;
        Receiver = ObjectId.None;
        LastLine = 0;
    }

    public void ShowFace(EquippedObject? from, in Costume costume, StringId name, VoiceProfile profile, Window3D? parent)
    {
        Release();
        SenderObject.CopyFrom(from);
        MessageNameIds = name;
        _view.Open();
        if (PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.UseDynamicCommHead) > 0.0f)
        {
            Head = CommHeadCache.Instance().GetOrCreate(costume);
            NoHead = false;
            if (Head != null)
            {
                Transform transform = Transform.Identity;
                transform.Orientation = HeadRotation;
                Gender gender = CostumeDescriptions.Required.GetCostumeGender(costume);
                if (gender == Gender.Male)
                {
                    transform.Translation = MaleOffset;
                }
                else if (gender == Gender.Female)
                {
                    transform.Translation = FemaleOffset;
                }
                else
                {
                    GameLog.Warning("Invalid gender for comm appearance");
                    transform.Translation = MaleOffset;
                }
                Head.SetFloorHeight(transform.Translation.Y);
                Head.SetPosition(transform.Translation);
                Head.SetOrientation(transform.Orientation);

                List<string> scripts = profile.GetScripts();
                foreach (string script in scripts)
                {
                    Head.Play(script, 0.0f, 0.0f, 1.0f, default);
                }
                Head.Advance(0.1f);
                Head.Stop();
                foreach (string script in scripts)
                {
                    Head.Play(script, 0.0f, 0.3f, 1.0f, new() { Loop = true });
                }
            }
        }
        else
        {
            Head = null;
            NoHead = true;
        }

        if (TextWindow == null)
        {
            TextWindow = WindowManager.CreateWindow("CommText", "TextControl", parent, null);
        }
        if (TextWindow == null)
        {
            return;
        }

        TextWindow.Show();
        TextControl control = (TextControl)TextWindow;
        control.Initialize("Normal", new Vector(-0.51f, 0.229f, -1.0f), null, 0.129f, 0.06f, StringId.None, TextAlignment.Center, StringId.None, true);
        control.GetBlock().SetWrap(true);
        control.SetCustomColor(InterfaceColors.LightBlueAlpha, true);

        string text = "";
        int lineCount = 0;
        SimpleObject? simple = SenderObject.Get();
        if (simple != null)
        {
            WString pilot = new WString();
            if (ObjectNames.GetPilotName(simple, pilot) != 0)
            {
                text += pilot.Value;
                lineCount++;
            }
            Ship? ship = Ship.Cast(simple);
            if (ship != null)
            {
                StringId group = ship.GetGroupName();
                if (group != StringId.None)
                {
                    string buffer = "";
                    LoadText(group, ref buffer);
                    if (lineCount > 0)
                    {
                        text += "\n";
                    }
                    text += buffer;
                    lineCount++;
                }
            }
            if (lineCount == 0)
            {
                StringId ids = ObjectNames.GetNameResourceId(simple);
                if (ids != StringId.None)
                {
                    string buffer = "";
                    LoadText(ids, ref buffer);
                    text += buffer;
                    lineCount++;
                }
            }
        }
        if (MessageNameIds != StringId.None && lineCount < 2)
        {
            if (lineCount > 0)
            {
                text += "\n";
            }
            string buffer = "";
            LoadText(MessageNameIds, ref buffer);
            text += buffer;
            lineCount++;
        }
        if (lineCount > 0)
        {
            control.SetText(text);
        }
    }

    public bool UpdateMessage(float delta)
    {
        UpdateVoice(delta);

        bool active = _view.IsOpen();
        if (!SenderLost())
        {
            active = true;
        }
        else if (!active)
        {
            if (SilenceLeft > 0.0f)
            {
                SilenceLeft -= delta;
            }
            active = SilenceLeft > 0.0f;
        }

        if (Speaking)
        {
            if (!active)
            {
                Speaking = false;
                if (GameMode.IsSinglePlayer())
                {
                    ClientMain.Server.CommComplete(Sender, Receiver, LastLine, CommResult.Said);
                }
            }
        }
        else if (active)
        {
            Speaking = true;
        }
        return !active;
    }

    public void Update(float delta, EngineCamera camera)
    {
        if (!_view.Shown)
        {
            return;
        }
        _view.Finish();
        _view.Layout(WindowManager.Camera);
        global::Liberty.Engine.Cameras.ViewPane pane = Hud.GetScreenRect(_view.Corners[0].Translation, _view.Corners[3].Translation);
        camera.SetPane(pane);
        if (!_view.Shown)
        {
            return;
        }

        if (Head != null)
        {
            Head.Advance(delta);
        }
        if (SenderLost())
        {
            CloseView();
        }
    }

    public void CutOff()
    {
        CloseView();
        if (GameMode.IsSinglePlayer())
        {
            ClientMain.Server.CommComplete(Sender, Receiver, LastLine, CommResult.CutOff);
        }
        Stop();
    }

    public void DrawFrame()
    {
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.Fog);
        OpenGl.SetViewportToCamera(WindowManager.Camera);
        OpenGl.SetCamera(WindowManager.Camera);
        EngineLight.DisableAll();
        RenderHost.Pipeline.SetAmbient(0xFFFFFFFFu);
        RenderHost.Pipeline.SetCullMode(global::Liberty.Graphics.CullMode.None);
        Transform world = new Transform(new Vector(0.0f, 0.0f, 0.0f));
        OpenGl.WorldTransform(null, world);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.Zero);
        OpenGl.Begin(PrimitiveMode.Lines);
        OpenGl.Color4ubv(stackalloc byte[] { InterfaceColors.LightBlueAlpha.R, InterfaceColors.LightBlueAlpha.G, InterfaceColors.LightBlueAlpha.B, InterfaceColors.LightBlueAlpha.A });
        Vector topLeft = _view.WindowPosition + new Vector(-0.105f, 0.105f, 0.0f);
        Vector topRight = topLeft;
        topRight.X += FrameSize;
        Vector bottomLeft = topLeft;
        bottomLeft.Y -= FrameSize;
        Vector bottomRight = topLeft;
        bottomRight.X += FrameSize;
        bottomRight.Y -= FrameSize;
        OpenGl.Vertex3fv(topLeft);
        OpenGl.Vertex3fv(topRight);
        OpenGl.Vertex3fv(topRight);
        OpenGl.Vertex3fv(bottomRight);
        OpenGl.Vertex3fv(bottomRight);
        OpenGl.Vertex3fv(bottomLeft);
        OpenGl.Vertex3fv(bottomLeft);
        OpenGl.Vertex3fv(topLeft);
        OpenGl.End();
    }

    public void DrawHead(global::Liberty.Engine.Cameras.IRenderCamera camera, EngineLight? light, uint texture)
    {
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.Disable(GlCapability.Blend);
        OpenGl.SetCamera(camera);
        OpenGl.SetViewportToCamera(camera);
        OpenGl.Disable(GlCapability.Blend);
        OpenGl.BindTexture(texture);
        OpenGl.Color3ub(0x80, 0x80, 0xC8);
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.TexCoord2f(0.0f, 0.0f);
        OpenGl.Vertex3f(-3.0f, 3.0f, BackdropDepth);
        OpenGl.TexCoord2f(BackdropU, 0.0f);
        OpenGl.Vertex3f(3.0f, 3.0f, BackdropDepth);
        OpenGl.TexCoord2f(BackdropU, BackdropV);
        OpenGl.Vertex3f(3.0f, -3.0f, BackdropDepth);
        OpenGl.TexCoord2f(0.0f, BackdropV);
        OpenGl.Vertex3f(-3.0f, -3.0f, BackdropDepth);
        OpenGl.End();

        Rgb dim = new Rgb { R = 20, G = 20, B = 20 };
        EngineLight.SetAmbient(dim);
        EngineLight.UpdateAll(new global::System.Span<EngineLight?>(ref light), 1, camera, null);
        if (!ClientConfig.IsOptionOn(ConfigOption.Lighting))
        {
            Rgb full = new Rgb { R = 255, G = 255, B = 255 };
            EngineLight.SetAmbient(full);
        }
        OpenGl.Enable(GlCapability.CullFace);
        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthFunction(global::Liberty.Graphics.CompareFunction.LessEqual);
        OpenGl.DepthMask(true);
        if (Head != null && Head.Deformable != null)
        {
            global::System.Span<int> meshIndex = stackalloc int[5];
            Head.Deformable.Deform(meshIndex, 0.0f);
            Head.Deformable.Render(camera, null);
            RenderHost.Batcher.Flush(true);
        }
        EngineLight.DisableAll();
    }
}
