using System.Collections.Generic;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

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

    public static void EnterBase(uint @base, uint location, bool skipArrival)
    {
        LoadingScreen.Show();
        LocationController.Instance.Reset();
        LocationController.Instance.ChangingLocation = true;
        ScriptDuration = 0;
        Player.SetBase(@base);
        Player.SetLocation(location);
        MissionBriefing.SetBase(@base);
        LightBulb.LoadTextures();
        ArchetypeClient.IniSound.LoadClasses(SoundClasses.Gameflow);
        LoadingProgress.Refresh();
        Sound.SetViewMode(BaseViewMode);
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

        if (location == 0)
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
        ArchetypeClient.IniSound.ReleaseClasses(SoundClasses.Gameflow);
        LightBulb.ReleaseTextures();
        ArchetypeCache.Instance.Release();
        Player.SetBase(0);
        Player.SetLocation(0);
    }

    public static int Frame()
    {
        double elapsed = FrameTiming.GetDelta();
        if ((uint)FrameTiming.GetFrameCount() <= s_frozenUntilFrame)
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
            OpenGl.Clear(global::Liberty.Graphics.ClearFlags.Color | global::Liberty.Graphics.ClearFlags.Depth);
            LocationController.Instance.DrawCurrentRoom();
            OpenGl.Clear(global::Liberty.Graphics.ClearFlags.Depth);
            OpenGl.DepthFunction(global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            WindowManager.Draw();
            if (!FrameTiming.IsSuspended())
            {
                ScreenFade.Draw(LocationController.GetCamera());
            }
            DisplayManager.EndScene();
            DisplayManager.SwapBuffers();
        }
        LoadingScreen.Start();
        Sound.SetViewMode(BaseViewMode);
        Sound.UpdateAll(LocationController.GetCamera(), (float)elapsed);

        int result = 0;
        if (s_spaceflightRequested)
        {
            result = SupportResult.Spaceflight;
        }
        else if (s_exitRequested)
        {
            result = SupportResult.Exit;
        }
        if (s_launchRequested)
        {
            s_launchRequested = false;
            result = SupportResult.Launch;
        }
        return result;
    }

    public static void FreezeTime()
    {
        s_frozenUntilFrame = (uint)(FrameTiming.GetFrameCount() + 2);
    }

    public static void LaunchShip()
    {
        s_launchRequested = true;
    }

    public static void RefreshView()
    {
        BaseCamera? camera = LocationController.GetCamera();
        if (camera != null)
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
        double milliseconds = global::System.Math.Floor(time * 1000.0);
        s_timeRemainder = (float)(time - milliseconds * 0.001);
        ScriptSequenceController.Instance.Update(DoubleToInt(milliseconds));

        float seconds = (float)elapsed;
        LocationController.Instance.Update(seconds);

        for (LinkedListNode<SupportObject?>? node = SupportObject.All()!.First; node != null; node = node.Next)
        {
            SupportObject? @object = node.Value;
            if (!@object!.SkipUpdate)
            {
                @object.Update(elapsed);
            }
        }

        Letterbox.Update(LocationController.GetCamera(), seconds);
        ScreenFade.Update(seconds);
        HotspotMouse.Update();

        if (Letterbox.GetTarget() == 0.0 && Letterbox.GetAmount() == 0.0 && ScreenFade.GetTarget() == 0.0 &&
            ScreenFade.GetAlpha() == 0.0)
        {
            RoomObject? room = LocationController.GetRoom();
            if (room != null && !room.IsCameraMoving() && !Mouse.IsEnabled())
            {
                Mouse.SetEnabled(true);
            }
        }
    }

    internal const int BaseViewMode = 3;
    internal static bool s_exitRequested = false;
    internal static bool s_spaceflightRequested = false;
    internal static bool s_launchRequested = false;
    internal static uint s_frozenUntilFrame = 0;
    internal static float s_timeRemainder = 0.0f;
    public static uint ScriptDuration = 0;
}
