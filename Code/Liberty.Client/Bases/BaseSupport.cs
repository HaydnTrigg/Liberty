using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Graphics;

namespace Liberty.Client.Bases;

public static class BaseSupport
{
    public static void Startup()
    {
        LocationController.Instance.Startup();
        CharacterScripts.LoadScriptPaths();
        CharacterScripts.LoadDefaultScripts();
    }

    public static void Shutdown()
    {
        CharacterScripts.ShutdownInstance();
        LocationController.Instance.Shutdown();
        SupportObject.ClearAll();
        ArchetypeCache.Instance.Release();
        Hotspot.ReportLeaks();
    }

    public static void EnterBase(BaseId @base, RoomId location, bool skipArrival)
    {
        LoadingScreen.Show();
        LocationController.Instance.Reset();
        LocationController.Instance.ChangingLocation = true;
        ScriptDuration = 0;
        Player.SetBase(@base);
        Player.Location = location;
        MissionBriefing.SetBase(@base);
        LightBulb.LoadTextures();
        ArchetypeClient.IniSound.LoadPersistent(SoundPersistence.Gameflow);
        LoadingProgress.Refresh();
        Sound.SetViewMode(SoundViewMode.CutScene);
        LoadingProgress.Refresh();
        ScreenFade.SetAlpha(1.0f);
        ScreenFade.Fade(0.0f, (float)(1.0 / ScreenFade.Duration));
        LoadingProgress.Refresh();
        HotspotMouse.Initialize();
        Mouse.SetCursor("arrow", false);
        LoadingProgress.Refresh();
        ScriptSequenceController.Instance.Init();
        s_timeRemainder = 0.0f;
        LoadingProgress.Refresh();
        s_spaceflightRequested = false;
        s_launchRequested = false;
        s_exitRequested = false;
        RoomShips.SetLanding(!skipArrival);
        LocationController.Instance.BaseEntered = true;
        LoadingProgress.Refresh();

        if (location == RoomId.None)
        {
            LocationController.Instance.EnterBaseAtStart(@base);
        }
        else
        {
            LocationController.Instance.EnterBase(@base);
            LocationController.Instance.PlayRoomSounds(location);
            LocationController.Instance.GoToLocation(location);
        }
        LoadingProgress.Refresh();

        RoomObject? room = LocationController.Instance.GetCurrentRoom();
        if ((room == null || !room.CharacterSelected) && !skipArrival)
        {
            if (room != null && !room.HasLandingScript())
            {
                ScriptDuration = 0;
            }
            NeuroNetArrivalText.ShowBaseArrival(ScriptDuration * 0.001f);
        }
        LoadingProgress.Refresh();

        FrameTiming.FrameRateCap = RtcSlider.GetFpsCap();
    }

    public static void LeaveBase()
    {
        FrameTiming.FrameRateCap = RtcSlider.GetDefaultFpsCap();
        LocationController.Instance.LeaveCurrentBase();
        ScriptSequenceController.Instance.Shutdown();
        DeformableModel.ReleaseShared();
        CharacterScripts.ResetScripts();
        Sound.Shutdown();
        ArchetypeClient.IniSound.ReleasePersistent(SoundPersistence.Gameflow);
        LightBulb.ReleaseTextures();
        ArchetypeCache.Instance.Release();
        Player.SetBase(BaseId.None);
        Player.Location = RoomId.None;
    }

    public static GameState Frame()
    {
        double elapsed = FrameTiming.GetDelta();
        if ((uint)FrameTiming.FrameCount <= s_frozenUntilFrame)
        {
            elapsed = 0.0;
        }

        if (!FrameTiming.IsGameSuspended())
        {
            Update(elapsed);
            ModelLibraryRegister.Update((float)elapsed);
        }
        else
        {
            HotspotMouse.MouseLeave();
        }

        if (DisplayManager.BeginScene())
        {
            OpenGl.SetViewportToCamera(null);
            OpenGl.ClearColor(0.0f, 0.0f, 0.0f, 1.0f);
            OpenGl.Clear(color: true, depth: true);
            LocationController.Instance.DrawCurrentRoom();
            OpenGl.Clear(color: false, depth: true);
            OpenGl.DepthFunction(CompareFunction.LessEqual);
            WindowManager.Draw();
            if (!FrameTiming.IsSuspended())
            {
                ScreenFade.Draw(LocationController.GetCamera());
            }
            DisplayManager.EndScene();
            DisplayManager.SwapBuffers();
        }
        LoadingScreen.Start();
        Sound.SetViewMode(SoundViewMode.CutScene);
        Sound.UpdateAll(LocationController.GetCamera(), (float)elapsed);

        GameState result = GameState.None;
        if (s_spaceflightRequested)
        {
            result = GameState.Briefing;
        }
        else if (s_exitRequested)
        {
            result = GameState.Quit;
        }
        if (s_launchRequested)
        {
            s_launchRequested = false;
            result = GameState.Launch;
        }
        return result;
    }

    public static void FreezeTime() => s_frozenUntilFrame = (uint)(FrameTiming.FrameCount + 2);

    public static void LaunchShip() => s_launchRequested = true;

    public static void RefreshView()
    {
        if (LocationController.GetCamera() is { } camera)
        {
            Letterbox.Refresh();
            Letterbox.Update(camera, 0.0f);
        }
    }

    public static void EndInSpaceflight()
    {
        ScreenFade.SetAlpha(1.0f);
        s_spaceflightRequested = true;
    }

    internal static void Update(double elapsed)
    {
        float time = (float)(s_timeRemainder + elapsed);
        double milliseconds = Math.Floor(time * 1000.0);
        s_timeRemainder = (float)(time - milliseconds * 0.001);
        ScriptSequenceController.Instance.Update(DoubleToInt(milliseconds));

        float seconds = (float)elapsed;
        LocationController.Instance.Update(seconds);

        for (LinkedListNode<SupportObject>? node = SupportObject.All().First; node != null; node = node.Next)
        {
            SupportObject @object = node.Value;
            if (!@object.SkipUpdate)
            {
                @object.Update(elapsed);
            }
        }

        Letterbox.Update(LocationController.GetCamera(), seconds);
        ScreenFade.Update(seconds);
        HotspotMouse.Update();

        if (Letterbox.Target == 0.0 && Letterbox.Amount == 0.0 && ScreenFade.Target == 0.0 &&
            ScreenFade.Alpha == 0.0)
        {
            RoomObject? room = LocationController.GetRoom();
            if (room != null && !room.CameraMoving && !Mouse.IsEnabled)
            {
                Mouse.IsEnabled = true;
            }
        }
    }

    internal static bool s_exitRequested;
    internal static bool s_spaceflightRequested;
    internal static bool s_launchRequested;
    internal static uint s_frozenUntilFrame;
    internal static float s_timeRemainder;
    public static uint ScriptDuration;
}
