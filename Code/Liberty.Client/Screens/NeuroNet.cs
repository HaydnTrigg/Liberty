using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public static class NeuroNet
{
    public static void Destroy()
    {
        if (NeuroNetMainButton.Opened != null)
        {
            NeuroNetMainButton.Opened.OnClose();
            NeuroNetMainButton.Opened.Delete();
        }
        if (NeuroNetTrade.OpenWindow != null)
        {
            NeuroNetTrade.OpenWindow.CloseTrade();
        }
        KnowledgeMap.Destroy();
        InfocardMap.Destroy();
        NeuroNetArrivalText.CloseWindow();
        NeuroNetStoryStar.ClearObjectives();
        NeuroNetMissionMessage.CloseWindow();
    }

    public static bool IsUnavailable()
    {
        if (WindowManager.NeuroNetDialogOpen || !Mouse.IsEnabled() || FrameTiming.IsSuspended() || LocationController.Instance.ChangingLocation)
        {
            return true;
        }
        if (Player.IsDocked())
        {
            return false;
        }
        return Space.GetPlayer() == null;
    }

    public static bool IsWindowOpen()
    {
        return NeuroNetMainButton.Opened != null && NeuroNetMainButton.Opened.IsWindowOpen();
    }

    public static void CloseWindow()
    {
        if (NeuroNetMainButton.Opened != null)
        {
            NeuroNetMainButton.Opened.CloseWindow();
        }
    }

    public static void SetWindowPosition(UserCommand id, in Vector position)
    {
        if (NeuroNetMainButton.Opened != null)
        {
            NeuroNetMainButton.Opened.SetWindowPosition(id, position);
        }
    }

    public static Window3D? GetButton(UserCommand id)
    {
        if (NeuroNetMainButton.Opened == null)
        {
            return null;
        }
        return NeuroNetMainButton.Opened.GetButton(id);
    }

    internal static uint s_clickSound;
    internal static bool s_clickSoundInitialized;

    public static void OnClick(uint message)
    {
        if (!Mouse.IsEnabled() || WindowManager.NeuroNetDialogOpen)
        {
            return;
        }

        if (!Player.IsDocked())
        {
            Hud.WindowMessage(message);
            return;
        }

        if (NeuroNetMainButton.Opened == null || NavBar.IsVendorOpen() || NeuroNetMainButton.Opened.IsWindowOpen())
        {
            return;
        }

        if (!s_clickSoundInitialized)
        {
            s_clickSound = NicknameId.Create("click_on_characters_and_buttons");
            s_clickSoundInitialized = true;
        }
        using ToolTipInfo tip = new();
        tip.TextId = IdsClickTip;
        if (InCityscape())
        {
            tip.TextId = IdsClickTipCityscape;
        }
        tip.Id = (int)tip.TextId;
        Rollover.ShowTip(tip, 8.0f);
        Messaging.Say(s_clickSound);
    }

    public static void FlushControls()
    {
        WireControls.Flush();
        WireControls.Begin();
        ButtonIcons.Flush();
        ButtonIcons.Load();
        Font.Flush();
    }

    public static Rgba GetGaugeColor(float share)
    {
        if (share < 0.25f)
        {
            return InterfaceColors.LightBlueAlpha;
        }
        if (share < 0.5f)
        {
            return new Rgba(0xFF, 0x80, 0x40, 0xFF);
        }
        if (!(share > 0.75f))
        {
            return new Rgba(0xFF, 0x40, 0x40, 0xFF);
        }

        float phase = WindowManager.GetBlinkTime();
        float level = WindowManager.GetBlink() ? 1.0f - phase : phase;
        Rgba color = new Rgba();
        color.A = 0xFF;
        color.R = (byte)FloatToInt(255.0f * level);
        color.G = (byte)FloatToInt(color.R * level);
        color.B = color.G;
        return color;
    }

    public static Standing GetStanding(ClientGameObject? player, ClientGameObject? @object)
    {
        float attitude = 0;
        if (player != null && @object != null && @object.GetAttitudeTowards(ref attitude, player) == ObjectResult.Ok)
        {
            if (attitude <= Reputation.HostileReputation)
            {
                return Standing.Hostile;
            }
            if (attitude >= Reputation.FriendlyReputation)
            {
                return Standing.Friendly;
            }
        }
        return Standing.Neutral;
    }

    public static void Create(bool createButtons)
    {
        if (NeuroNetMainButton.Opened != null)
        {
            return;
        }

        KeepStoryObjectives = false;
        KnowledgeMap.Create();
        InfocardMap.Create();
        if (createButtons)
        {
            WindowManager.CreateWindow("NN_MainButton", "NN_MainButton", null, null);
        }
        Messaging.Initialize();
    }

    public static Rgba GetObjectColor(ClientGameObject? player, ClientGameObject? @object)
    {
        if (@object == null || player == null)
        {
            return InterfaceColors.White;
        }

        ClientGameObject? found = ObjectDatabase.FindById(@object.GetId(), ObjectKind.Ship);
        if (found != null)
        {
            if (((ClientShip)found).TradeRequested)
            {
                return InterfaceColors.Purple;
            }
            if (found.IsPlayer())
            {
                Ship? ship = Ship.Cast(found);
                if (ship != null && ship.PlayerGroupId != 0)
                {
                    ClientGameObject? playerShip = Space.GetPlayer();
                    if (playerShip != null && ((ClientShip)playerShip).CommonShip().PlayerGroupId == ship.PlayerGroupId)
                    {
                        return InterfaceColors.Pink;
                    }
                }
            }
        }

        float attitude = 0;
        if (@object.GetAttitudeTowards(ref attitude, player) != ObjectResult.Ok)
        {
            return InterfaceColors.White;
        }
        return GetReputationColor(attitude);
    }

    public static Rgba GetReputationColor(float reputation)
    {
        if (reputation <= Reputation.HostileReputation)
        {
            return InterfaceColors.Red;
        }
        if (reputation >= Reputation.FriendlyReputation)
        {
            return InterfaceColors.Green;
        }
        return InterfaceColors.White;
    }

    public static ReputationLevel GetReputationLevel(float reputation)
    {
        if (reputation <= Reputation.HostileReputation)
        {
            return ReputationLevel.Hostile;
        }
        if (reputation <= UnfriendlyReputation)
        {
            return ReputationLevel.Unfriendly;
        }
        if (reputation >= Reputation.FriendlyReputation)
        {
            return ReputationLevel.Ally;
        }
        if (reputation > LikedReputation)
        {
            return ReputationLevel.Friendly;
        }
        return ReputationLevel.Neutral;
    }

    public static StringId GetPartName(CollisionGroupType type) => type switch
    {
        CollisionGroupType.None or CollisionGroupType.Component => (StringId)0x708,
        CollisionGroupType.Fin => (StringId)0x709,
        CollisionGroupType.TopFin => (StringId)0x70A,
        CollisionGroupType.PortFin => (StringId)0x70B,
        CollisionGroupType.StarboardFin => (StringId)0x70C,
        CollisionGroupType.PortWing => (StringId)0x70D,
        CollisionGroupType.StarboardWing => (StringId)0x70E,
        CollisionGroupType.MiddleWing => (StringId)0x70F,
        CollisionGroupType.Engine => (StringId)0x710,
        CollisionGroupType.PortEngine => (StringId)0x711,
        CollisionGroupType.MiddleEngine => (StringId)0x712,
        CollisionGroupType.StarboardEngine => (StringId)0x713,
        CollisionGroupType.TopEngine => (StringId)0x714,
        CollisionGroupType.BottomEngine => (StringId)0x715,
        CollisionGroupType.Spoiler => (StringId)0x716,
        CollisionGroupType.Tail => (StringId)0x717,
        CollisionGroupType.PortSidePanel => (StringId)0x718,
        CollisionGroupType.StarboardSidePanel => (StringId)0x719,
        CollisionGroupType.PortArm => (StringId)0x71A,
        CollisionGroupType.StarboardArm => (StringId)0x71B,
        _ => StringId.None,
    };

    public static void Watch(ClientSimple? @object)
    {
        WatchedObject key = new WatchedObject(@object);
        bool missing = !WatchedObjects.Exists(watched => watched.Equal(key));
        key.Delete();
        if (missing)
        {
            WatchedObjects.Add(new WatchedObject(@object));
        }
    }

    public static void Unwatch(ClientSimple? @object)
    {
        WatchedObject key = new WatchedObject(@object);
        int index = WatchedObjects.FindIndex(watched => watched.Equal(key));
        key.Delete();
        if (index != -1)
        {
            WatchedObjects[index].Delete();
            WatchedObjects.RemoveAt(index);
        }
    }

    public static List<WatchedObject> WatchedObjects = [];
    public static bool InterfaceMoving = false;
    public static bool KeepStoryObjectives = false;
    public const int BufferSize = 4096;
    public static ushort[] BufferCharacters = new ushort[BufferSize];
    public static ushort[] TextCharacters = new ushort[BufferSize];

    public static string? Buffer()
    {
        return Read(BufferCharacters, 0);
    }

    public static string Text()
    {
        return Read(TextCharacters, 0);
    }

    public static string Read(ushort[] buffer, int offset)
    {
        ReadOnlySpan<char> text = MemoryMarshal.Cast<ushort, char>(buffer.AsSpan(offset));
        int end = text.IndexOf('\0');
        return new string(end < 0 ? text : text[..end]);
    }

    public static void Write(ushort[] buffer, int offset, int capacity, string? text)
    {
        text ??= "";
        int length = Math.Min(text.Length, Math.Max(capacity - 1, 0));
        for (int characterIndex = 0; characterIndex < length; characterIndex++)
        {
            buffer[offset + characterIndex] = text[characterIndex];
        }
        buffer[offset + length] = 0;
    }

    internal const float UnfriendlyReputation = -0.2f;
    internal const float LikedReputation = 0.2f;
    internal const StringId IdsClickTip = (StringId)0x45E;
    internal const StringId IdsClickTipCityscape = (StringId)0x3A0;

    internal static bool InCityscape()
    {
        RoomObject? room = LocationController.Instance.GetCurrentRoom();
        BaseData? @base = LocationController.Instance.GetCurrentBaseData();
        return room != null && @base != null && room.Room == BaseData.MakeLocationId(@base.GetBaseId(), "Cityscape");
    }

    internal const uint TopLayer = 7;

    internal const uint OrderBackground = 99;
    internal const uint OrderControls = 100;
    internal const uint OrderHover = 101;
    internal const uint OrderSelected = 102;
    internal const uint OrderText = 103;
}
