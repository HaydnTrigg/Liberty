using System;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class ScriptSequence
{
    public void AddScript(string? name, SequenceScriptType type = SequenceScriptType.Next)
    {
        Csys csys = new Csys();
        csys.SetIdentity();
        AddScript(name, type, csys, null);
    }

    public void SetBindingMethod(ScriptBinding value)
    {
        BindingMethod = value;
    }

    public void SetLooping(bool value)
    {
        Looping = value;
    }

    public void SetKeepScript(bool value)
    {
        KeepScript = value;
    }

    public void UseLetterbox(bool value)
    {
        UsesLetterbox = value;
    }

    public void SetPlaceEntities(bool value)
    {
        PlaceEntities = value;
    }

    public void SetRestoreCamera(bool value)
    {
        RestoreCamera = value;
    }

    public void SetFadeAmbience(bool value)
    {
        FadeAmbience = value;
    }

    public void SetFadeMusic(bool value)
    {
        FadeMusic = value;
    }

    public void SetSequenceVolume(bool value)
    {
        SequenceVolume = value;
    }

    public void SetRestorePlayer(bool value)
    {
        RestorePlayer = value;
    }

    public void SetFreezeTime(bool value)
    {
        FreezeTime = value;
    }

    public void SetCameraPriority(int value)
    {
        CameraPriority = value;
    }

    public void SetRoomProps(bool value)
    {
        RoomProps = value;
    }

    public void SetTransition(bool value)
    {
        Transition = value;
    }

    public void SetCallback(ScriptSequenceCallback? function)
    {
        Callback = function;
    }

    public ScriptBinding BindingMethod;
    public bool Looping;
    public bool KeepScript;

    public bool UsesLetterbox;

    public bool FadeOut;
    public bool PlaceEntities;
    public bool RestoreCamera;
    public bool FadeAmbience;
    public bool FadeMusic;

    public bool FixedFade;
    public bool SequenceVolume;
    public bool RestorePlayer;
    public bool FreezeTime;
    public int CameraPriority;
    public bool RoomProps;
    public bool Skippable;

    public bool Transition;
    public ScriptSequenceCallback? Callback;

    public uint Rtc;

    public RoomId Location;

    public bool Ended;
    public bool Started;
    public bool Skipping;

    public bool Referable;
    public bool PlayerBound;
    public Csys PlayerCsys = new();
    public float PlayerFloorHeight;

    public global::Liberty.Rendering.Characters.DeformableObject? Deformable;
    [AllowNull]
    public SupportObject PlayerCharacter { get => field ?? throw new InvalidOperationException("No script has bound the player."); set; }

    public Csys CameraCsys = new();
    public float CameraFov;
    public float CameraNearPlane;
    public float CameraFarPlane;

    public bool PlaysAmbient;

    public bool PlaysMusic;
    public readonly RoomObject Room;

    public SequenceScript[] Scripts;
    public int Capacity;
    public int Count;

    public int Current;
    public bool Running;
    public BehaviorOfferKind OfferKind;
    public uint Mission;

    public OfferResponseType ResponseType;
    public FormattedText OfferText = new();
    public FormattedText OfferInformation = new();
    public bool OfferOpen;
    public bool OfferDialogAnswered;
    public bool OfferAccepted;
    public NeuroNetOfferDialog? OfferDialog;
    public bool InformationOpen;
    public bool InformationDialogClosed;
    public NeuroNetOfferDialog? InformationDialog;
    public CharacterBindings Bindings = new();
    public string? Name;
    public List<SequenceObject> Characters = [];
    public List<SequenceObject> Objects = [];

    private static NeuroNetOfferDialog CreateOfferDialog(string name)
    {
        return (NeuroNetOfferDialog?)WindowManager.CreateWindow(name, "NN_OfferDialog", null, null)
            ?? throw new InvalidOperationException("The offer dialog cannot be created.");
    }

    public static void SetTransitionScripts(float value)
    {
        ScriptSequence.s_skipTransitionScripts = !(value >= 0.5);
    }

    public static bool TransitionScriptsSkipped()
    {
        return ScriptSequence.s_skipTransitionScripts;
    }

    internal const float FixedFadeLevel = -20.0f;

    internal const float FixedFadeTime = 2.5f;

    internal const float ViewDucking = 1e10f;

    internal static bool s_skipTransitionScripts = false;

    internal static void ShowLetterbox(bool shown)
    {
        Letterbox.Set(shown ? 1.0f : 0.0f, 3.0f);
        Mouse.SetEnabled(!shown);
    }

    private void OnOfferAnswered(OfferAnswer result)
    {
        bool groupMission = !GameMode.IsSinglePlayer() && OfferKind == BehaviorOfferKind.Mission;

        if (result == OfferAnswer.Accepted)
        {
            if (!OfferDialogAnswered)
            {
                OfferDialogAnswered = true;
                OfferAccepted = true;
                if (!groupMission || Player.GroupMissionOffer == 0)
                {
                    if (groupMission)
                    {
                        Player.GroupMissionSequence = this;
                    }
                    ClientMain.Server.MissionResponse(Mission, ResponseType, OfferAccepted, Player.ClientId);
                }
            }
            if (!groupMission || Player.GroupMissionOffer != 0)
            {
                CloseOfferDialog();
            }
        }
        else if (result == OfferAnswer.Declined)
        {
            if (!OfferDialogAnswered)
            {
                OfferDialogAnswered = true;
                OfferAccepted = false;
                ClientMain.Server.MissionResponse(Mission, ResponseType, false, Player.ClientId);
            }
            CloseOfferDialog();
        }
    }

    private void OnInformationClosed(OfferAnswer result)
    {
        InformationDialogClosed = true;
        if (InformationOpen)
        {
            InformationDialog?.Delete();
            InformationDialog = null;
            if (UsesLetterbox)
            {
                ShowLetterbox(true);
            }
            Scripts[Current].RequiredScript.Finish();
            InformationOpen = false;
        }
    }

    internal static bool NextScript(ScriptSequence sequence)
    {
        sequence.Scripts[sequence.Current].Stop();
        sequence.Current = sequence.NextIndex();
        if (sequence.Current >= sequence.Count)
        {
            sequence.Current = -1;
            return true;
        }
        return false;
    }

    public ScriptSequence(RoomObject room, bool referable)
    {
        BindingMethod = ScriptBinding.None;
        Looping = false;
        KeepScript = false;
        UsesLetterbox = true;
        FadeOut = false;
        PlaceEntities = true;
        RestoreCamera = true;
        FadeAmbience = false;
        FadeMusic = false;
        FixedFade = false;
        SequenceVolume = false;
        RestorePlayer = true;
        FreezeTime = true;
        CameraPriority = 0;
        RoomProps = false;
        Skippable = true;
        Transition = false;
        Location = RoomId.None;
        Rtc = 0;
        Callback = null;
        Started = false;
        Skipping = false;
        Ended = true;
        PlayerBound = false;
        PlayerCharacter = null;
        PlayerCsys.SetIdentity();
        PlayerFloorHeight = 0;
        Deformable = null;
        PlaysAmbient = false;
        PlaysMusic = false;
        Room = room;
        Referable = referable;
        Scripts = Arrays.New<SequenceScript>(ScriptSequenceController.MaxSequenceScripts);
        Capacity = ScriptSequenceController.MaxSequenceScripts;
        Count = 0;
        Current = -1;
        Running = false;
        OfferKind = BehaviorOfferKind.Blowoff;
        Mission = 0;
        ResponseType = OfferResponseType.None;
        OfferOpen = false;
        OfferDialogAnswered = false;
        OfferAccepted = false;
        OfferDialog = null;
        InformationOpen = false;
        InformationDialogClosed = false;
        InformationDialog = null;
        Name = null;
    }

    protected virtual void Destruct()
    {
        if (!Ended)
        {
            End(true);
        }

        for (int scriptIndex = Scripts.Length - 1; scriptIndex >= 0; scriptIndex--)
        {
            Scripts[scriptIndex].Delete();
        }
        Scripts = [];

        OfferDialog?.Delete();
        OfferDialog = null;
        HeapStrings.Free(ref Name);

        ReleaseObjects();
        foreach (SequenceObject character in Characters)
        {
            character.Object.Delete();
        }
        Characters.Clear();
    }

    public void Delete() => Destruct();

    public void SetName(string? name)
    {
        HeapStrings.Free(ref this.Name);
        HeapStrings.Copy(ref this.Name, name);
    }

    public void AddScript(string? name, SequenceScriptType type, Csys csys, global::Liberty.Engine.Thorn.ThornPlayer? engine)
    {
        if (Count == Capacity)
        {
            GameLog.Error($"Too many scripts in a sequence, {name} skipped");
            return;
        }
        SequenceScript script = Scripts[Count];
        HeapStrings.Copy(ref script.Name, name);
        script.Type = type;
        script.SceneFrame.CopyFrom(csys);
        script.Engine = engine != null ? engine : ThornScripts.Load(script.Name);
        BaseSupport.ScriptDuration = script.RequiredEngine.Duration;
        Count++;
    }

    public void SetOffer(BehaviorOfferKind kind, uint mission, OfferResponseType response, FormattedText text, FormattedText informationText)
    {
        OfferKind = kind;
        this.Mission = mission;
        ResponseType = response;
        OfferText.CopyFrom(text);
        OfferInformation.CopyFrom(informationText);
    }

    public void Start()
    {
        LoadingProgress.Refresh();
        Started = true;
        Begin();
        StartScript(0);
        Running = true;
    }

    public void StartScript(int index)
    {
        LoadingProgress.Refresh();
        Current = index;
        SequenceScript entry = Scripts[index];
        entry.Load(Room, this);
        entry.RequiredScript.Bindings = Bindings;

        bool last = FadeOut;
        if (Location != RoomId.None && NextIndex() >= Count)
        {
            last = true;
        }

        entry.RequiredScript.Start(entry.Engine, entry.Name, BindingMethod, Looping, KeepScript, PlaceEntities, CameraPriority,
            last, Name, RoomProps, SequenceVolume);

        if (Transition && s_skipTransitionScripts && Started && Skippable)
        {
            Skipping = true;
        }

        if (FreezeTime)
        {
            BaseSupport.FreezeTime();
        }

        if (!PlayerBound && entry.RequiredScript.PlayerBound)
        {
            PlayerBound = true;
            PlayerCsys.CopyFrom(entry.RequiredScript.PlayerCsys);
            PlayerFloorHeight = entry.RequiredScript.GetPlayerFloorHeight();
            Deformable = entry.RequiredScript.Deformable;
            PlayerCharacter = entry.RequiredScript.Player;
        }

        if (entry.Type == SequenceScriptType.Offer)
        {
            bool accept = false;
            bool decline = false;
            for (int scriptIndex = Current + 1; scriptIndex < Count; scriptIndex++)
            {
                SequenceScriptType type = Scripts[scriptIndex].Type;
                if (type != SequenceScriptType.Accepted && type != SequenceScriptType.Declined && type != SequenceScriptType.Information && type != SequenceScriptType.Group)
                {
                    break;
                }
                if (type == SequenceScriptType.Accepted || type == SequenceScriptType.Information)
                {
                    accept = true;
                }
                else if (type == SequenceScriptType.Declined)
                {
                    decline = true;
                }
            }
            if (!accept && !decline)
            {
                accept = true;
                decline = true;
            }

            if (!OfferOpen)
            {
                OpenOffer(decline);
                if (UsesLetterbox)
                {
                    ShowLetterbox(false);
                }
                OfferOpen = true;
                OfferDialogAnswered = false;
                OfferAccepted = false;
            }
        }

        if (entry.Type == SequenceScriptType.Information && !InformationOpen)
        {
            VisitState visitState = default;
            uint id = 0;
            if (KnowledgeMap.FindObject(OfferInformation, ref id, ref visitState))
            {
                NeuroNetNavMap.SetPendingSystem(id, visitState.HasFlag(VisitState.Zone));
            }
            InformationDialog = CreateOfferDialog("ScriptSequence_InfoDialog");
            InformationDialog.Open(OfferDialogMode.Information, OfferInformation, true, OnInformationClosed);
            if (UsesLetterbox)
            {
                ShowLetterbox(false);
            }
            InformationOpen = true;
            InformationDialogClosed = false;
        }
    }

    public void Begin()
    {
        LoadingProgress.Refresh();

        BaseCamera camera = Room.RequiredCamera;
        CameraCsys.SetTransform(camera.GetTransform());
        CameraFov = camera.GetFovx();
        CameraNearPlane = camera.GetZnear();
        CameraFarPlane = camera.GetZfar();

        PlaysAmbient = false;
        PlaysMusic = false;
        for (int scriptIndex = 0; scriptIndex < Count; scriptIndex++)
        {
            global::Liberty.Engine.Thorn.ThornPlayer? engine = Scripts[scriptIndex].Engine;
            ThornScript.RequestMotionScripts(engine, true);
            ThornScript.FindBackgroundSounds(engine, out bool ambient, out bool music);
            if (ambient)
            {
                PlaysAmbient = true;
            }
            if (music)
            {
                PlaysMusic = true;
            }
        }

        LoadingProgress.Refresh();
        CharacterScripts.Get().LoadRequestedScripts();

        if (FadeAmbience && !PlaysAmbient)
        {
            if (FixedFade)
            {
                Sound.FadeAmbience(FixedFadeLevel, FixedFadeTime);
                ScriptSequenceController.Instance.SetFade(FixedFadeLevel, FixedFadeTime);
            }
            else
            {
                Sound.FadeAmbience(ViewDucking, ViewDucking);
                Sound.GetDuckingDefaults(out float level, out _, out _);
                ScriptSequenceController.Instance.FadeVolume(level, -1.0f);
            }
        }

        if (FadeMusic && !PlaysMusic)
        {
            if (FixedFade)
            {
                Sound.FadeMusic(FixedFadeLevel, FixedFadeTime);
            }
            else
            {
                Sound.FadeMusic(ViewDucking, ViewDucking);
            }
        }

        if (UsesLetterbox)
        {
            global::Liberty.Client.Common.Letterbox.Set(1.0f, 3.0f);
            HotspotMouse.Suspend();
            Mouse.SetEnabled(false);
        }
        Ended = false;
    }

    public void End(bool aborted)
    {
        if (Ended)
        {
            return;
        }

        LoadingProgress.Refresh();

        bool leaving = false;
        if (Location != RoomId.None)
        {
            if (Location != GameConstants.SpaceflightLocationId)
            {
                if (LocationController.Instance.IsRoomLoaded(Location))
                {
                    LocationController.Instance.PlayRoomSounds(Location);
                    LocationController.Instance.GoToLocationLater(Location, 0, false);
                }
                else
                {
                    LocationController.Instance.GoToLocationLater(Location, 0, true);
                }
            }
            else
            {
                BaseSupport.EndInSpaceflight();
            }
            ScreenFade.SetAlpha(1.0f);
            BaseSupport.FreezeTime();
            leaving = true;
        }

        if (RestorePlayer && !leaving && PlayerBound)
        {
            Deformable?.SetPosition(PlayerCsys.Position);
            Deformable?.SetOrientation(PlayerCsys.Orientation);
            PlayerCharacter.SetFloorHeight(PlayerFloorHeight);
        }

        if (UsesLetterbox && !leaving)
        {
            global::Liberty.Client.Common.Letterbox.Set(0.0f, 3.0f);
            HotspotMouse.Resume();
            Mouse.SetEnabled(true);
            Room.OnSequenceEnded();
        }

        if (FadeAmbience && !leaving)
        {
            if (FixedFade)
            {
                Sound.FadeAmbience(0.0f, FixedFadeTime);
                ScriptSequenceController.Instance.SetFade(0.0f, FixedFadeTime);
            }
            else
            {
                Sound.FadeAmbience(0.0f, ViewDucking);
                ScriptSequenceController.Instance.FadeVolume(0.0f, -1.0f);
            }
        }
        if (FadeMusic && !leaving)
        {
            Sound.FadeMusic(0.0f, FixedFade ? FixedFadeTime : ViewDucking);
        }

        if (RestoreCamera && !leaving)
        {
            RoomCamera.SetTransform(Room.RequiredCamera, CameraCsys.GetTransform());
            RoomCamera.SetFov(Room.RequiredCamera, CameraFov);
            RoomCamera.SetZNear(Room.RequiredCamera, CameraNearPlane);
            RoomCamera.SetZFar(Room.RequiredCamera, CameraFarPlane);
        }

        for (int scriptIndex = 0; scriptIndex < Count; scriptIndex++)
        {
            global::Liberty.Engine.Thorn.ThornPlayer? engine = Scripts[scriptIndex].Engine;
            ThornScript.RequestMotionScripts(engine, false);
        }

        Ended = true;
        if (Rtc != 0)
        {
            ClientMain.Server.RtcDone(Rtc);
        }
        if (Callback != null)
        {
            Callback(aborted);
        }
    }

    public void CloseOfferDialog()
    {
        if (!OfferOpen)
        {
            return;
        }

        OfferDialog?.Delete();
        OfferDialog = null;
        if (UsesLetterbox)
        {
            ShowLetterbox(true);
        }
        Scripts[Current].RequiredScript.Finish();
        OfferOpen = false;
    }

    public void CloseOffer()
    {
        Liberty.Client.Screens.Player.GroupMissionSequence = null;
        CloseOfferDialog();
    }

    public void OpenOffer(bool decline)
    {
        OfferDialog = CreateOfferDialog("ScriptSequence_OfferDialog");

        FormattedText text = new FormattedText();
        OfferDialogMode mode = OfferDialogMode.Mission;
        switch (OfferKind)
        {
            case BehaviorOfferKind.Bribe:
                mode = OfferDialogMode.Bribe;
                text.CopyFrom(OfferText);
                break;
            case BehaviorOfferKind.Rumor:
                mode = OfferDialogMode.Rumor;
                text.CopyFrom(OfferInformation);
                break;
            case BehaviorOfferKind.Mission:
                mode = OfferDialogMode.Mission;
                text.CopyFrom(OfferText);
                break;
            case BehaviorOfferKind.Information:
                mode = OfferDialogMode.InformationOffer;
                text.CopyFrom(OfferText);
                break;
            default:
                text.CopyFrom(OfferText);
                GameLog.Warning($"Invalid offer type {(int)OfferKind}");
                break;
        }

        OfferDialog.Open(mode, text, !decline, OnOfferAnswered);
    }

    public void AddObject(SupportObject prop, string? name)
    {
        Objects.Add(new SequenceObject { Object = prop, Name = name != null ? name : "" });
    }

    public void ReleaseObjects()
    {
        foreach (SequenceObject entry in Objects)
        {
            entry.Object.Delete();
        }
        Objects.Clear();
    }

    public void SetObjectConnected(int instance, bool connected)
    {
        foreach (SequenceObject entry in Objects)
        {
            if (entry.Object.GetInstance() == instance)
            {
                ((PropObject)entry.Object).Connected = connected;
                return;
            }
        }
    }

    public void AddCharacter(SupportObject character, string? name)
    {
        Characters.Add(new SequenceObject { Object = character, Name = name != null ? name : "" });
    }

    public SupportObject? FindCharacter(string? name)
    {
        if (name == null)
        {
            return null;
        }

        foreach (SequenceObject entry in Characters)
        {
            if (string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return entry.Object;
            }
        }
        return null;
    }

    public int FindNext(global::System.ReadOnlySpan<SequenceScriptType> types, int count)
    {
        int remaining = this.Count - Current - 1;
        for (int offset = 1; offset <= remaining; offset++)
        {
            SequenceScriptType type = Scripts[Current + offset].Type;
            for (int typeIndex = 0; typeIndex < count; typeIndex++)
            {
                if (type == types[typeIndex])
                {
                    return offset;
                }
            }
        }
        return remaining + 1;
    }

    private static SequenceScriptType[] s_nextIndexAccepted = new SequenceScriptType[] { SequenceScriptType.Next, SequenceScriptType.Accepted, SequenceScriptType.Information };

    private static SequenceScriptType[] s_nextIndexDeclined = new SequenceScriptType[] { SequenceScriptType.Next, SequenceScriptType.Declined };

    private static SequenceScriptType[] s_nextIndexGroup = new SequenceScriptType[] { SequenceScriptType.Next, SequenceScriptType.Group };

    public int NextIndex()
    {
        int step = 0;
        switch (Scripts[Current].Type)
        {
            case SequenceScriptType.Next:
                step = 1;
                break;

            case SequenceScriptType.Offer:
                if (OfferDialogAnswered)
                {
                    if (!OfferAccepted)
                    {
                        step = FindNext(s_nextIndexDeclined, 2);
                    }
                    else if (GameMode.IsSinglePlayer() || OfferKind != BehaviorOfferKind.Mission)
                    {
                        step = FindNext(s_nextIndexAccepted, 3);
                    }
                    else if (Liberty.Client.Screens.Player.GroupMissionOffer != 0)
                    {
                        step = Liberty.Client.Screens.Player.GroupMissionLeader != Liberty.Client.Screens.Player.ClientId ? FindNext(s_nextIndexGroup, 2) : FindNext(s_nextIndexAccepted, 3);
                    }
                }
                break;

            case SequenceScriptType.Accepted:
                step = FindNext(s_nextIndexAccepted, 3);
                break;

            case SequenceScriptType.Declined:
                step = FindNext(s_nextIndexDeclined, 2);
                break;

            case SequenceScriptType.Information:
                if (InformationDialogClosed)
                {
                    step = FindNext(s_nextIndexAccepted, 3);
                }
                break;

            case SequenceScriptType.Group:
                step = FindNext(s_nextIndexGroup, 2);
                break;

            default:
                break;
        }
        return Current + step;
    }

    public bool Update(int milliseconds)
    {
        if (!Started)
        {
            return false;
        }
        if (!Running)
        {
            return true;
        }

        bool done = false;
        while (Skipping && !done)
        {
            Scripts[Current].RequiredScript.Finish();
            Scripts[Current].RequiredScript.Update(0);
            done = NextScript(this);
            if (!done)
            {
                SequenceScriptType type = Scripts[Current].Type;
                if (type == SequenceScriptType.Offer || type == SequenceScriptType.Information)
                {
                    Skipping = false;
                }
                StartScript(Current);
            }
        }

        if (!done && Scripts[Current].RequiredScript.Update(milliseconds))
        {
            done = NextScript(this);
            if (!done)
            {
                StartScript(Current);
            }
        }

        if (done)
        {
            End(false);
            Current = -1;
            Running = false;
        }
        return !Running;
    }

    public void Restart()
    {
        Scripts[Current].RequiredScript.Restart();
        Started = true;
    }

    public void Advance(float fraction)
    {
        if (Started)
        {
            Scripts[Current].RequiredScript.Advance(fraction);
        }
    }
}
