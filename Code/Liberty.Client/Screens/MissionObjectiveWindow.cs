using System;
using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Content.MissionScripts;

namespace Liberty.Client.Screens;

public class MissionObjectiveWindow : WindowControl
{
    public static MissionObjectiveWindow? Instance;

    private float _phaseTime;
    private bool _holding;
    private bool _fadingIn;
    private float _holdTime;
    private bool _objectiveKept;
    private TextControl TextLine { get => field ?? throw new InvalidOperationException("The mission objective window has no text."); set; }

    public MissionObjectiveWindow()
    {
        _phaseTime = 0.0f;
        _holding = false;
        _fadingIn = true;
        _holdTime = 2.5f;
        _objectiveKept = false;
        Instance = this;
    }

    protected override void Destruct()
    {
        Instance = null;
        if (NeuroNetStoryStar.Objectives().Count == 0 && WindowManager.Find("MissionLogMoveToNNWindow") == null)
        {
            WindowManager.CreateWindow("MissionLogMoveToNNWindow", "MissionLogMoveToNNWindow", null, null);
        }
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        TextLine = CreateText("MissionObjectiveText", "MissionObjective", new Vector(-0.516f, 0.256f, 0.0f), null, 1.023f,
            0.03f, StringId.None, TextAlignment.Center, StringId.None, true);
        TextLine.Block.SetWrap(true);

        List<FormattedText> objectives = NeuroNetStoryStar.Objectives();
        if (objectives.Count == 0 || objectives[0].StringId != NeuroNetStoryStar.IdsLevelUp)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.NewStoryStar);
        }

        if (NeuroNetStoryStar.s_quietTime > 0.5f && WindowManager.Find("MissionLogMoveFromNNWindow") == null)
        {
            WindowManager.CreateWindow("MissionLogMoveFromNNWindow", "MissionLogMoveFromNNWindow", null, null);
        }

        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        return base.Setup(parent, setup);
    }

    private void Close()
    {
        if (!_objectiveKept && NeuroNetStoryStar.s_objectiveShownQueued)
        {
            NeuroNetStoryStar.Objectives().RemoveAt(0);
        }
        WindowManager.Destroy(this);
    }

    private bool IsHidden()
    {
        return (NeuroNet.IsUnavailable() || FrameTiming.IsGameSuspended()) && WindowManager.Find("NeuroNetMissionMessage") == null;
    }

    public override void Update()
    {
        if (IsHidden())
        {
            if (!_fadingIn)
            {
                Close();
            }
            return;
        }

        if (NeuroNet.IsWindowOpen() || NavBar.IsVendorOpen() || WindowManager.Find("NeuroNetMissionMessage") != null ||
            WindowManager.Find("NN_Trade") != null || WindowManager.Find("NN_Scanner") != null ||
            WindowManager.Find("NN_CommodityByBase") != null)
        {
            if ((_holding || _fadingIn) && _holdTime * 0.5f > _phaseTime)
            {
                _fadingIn = false;
                _holding = false;
                _phaseTime = 0.0f;
                _objectiveKept = true;
            }
        }

        float elapsed = (float)FrameTiming.GetDelta();
        if (elapsed > 0.05f)
        {
            elapsed = 0.05f;
        }
        if (_fadingIn)
        {
            elapsed += elapsed;
        }
        _phaseTime += elapsed;
        if (_holding)
        {
            if (_phaseTime < _holdTime)
            {
                return;
            }
            _holding = false;
            _phaseTime -= _holdTime;
        }

        Rgba color = InterfaceColors.LightBlue;
        if (_fadingIn)
        {
            float fade;
            if (_phaseTime > 1.0f)
            {
                _phaseTime -= 1.0f;
                _fadingIn = false;
                _holding = true;
                fade = 1.0f;
            }
            else
            {
                fade = _phaseTime;
            }
            color.A = (byte)FloatToInt(color.A * fade);
        }
        else
        {
            if (_phaseTime > 1.0f)
            {
                Close();
                return;
            }
            color.A -= (byte)FloatToInt(color.A * _phaseTime);
        }
        TextLine.SetCustomColor(color, true);
    }

    public override void Draw()
    {
        if (!IsHidden())
        {
            base.Draw();
        }
    }

    public void ShowObjective()
    {
        List<FormattedText> objectives = NeuroNetStoryStar.Objectives();
        NeuroNetStoryStar.s_objectiveShownQueued = objectives.Count != 0;
        if (!NeuroNetStoryStar.s_objectiveShownQueued)
        {
            return;
        }

        FormattedText next = objectives[0];
        if (next.StringId != SaveAction.IdsGameSaved)
        {
            NeuroNetStoryStar.LastObjective().CopyFrom(next);
            NeuroNetStoryStar.s_lastObjectiveKept = true;
        }

        char[] buffer = new char[NeuroNet.BufferSize];
        NeuroNetStoryStar.FormatText(next, buffer, 0, NeuroNet.BufferSize, false);
        string upper = NeuroNetStoryStar.TextOf(buffer, 0).ToUpperInvariant();
        TextLine.ReplaceText(upper.Replace("\n", ""));
    }
}
