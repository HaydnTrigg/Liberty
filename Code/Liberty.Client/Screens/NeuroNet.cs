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

    public static void SetWindowPosition(uint id, in Vector position)
    {
        if (NeuroNetMainButton.Opened != null)
        {
            NeuroNetMainButton.Opened.SetWindowPosition(id, position);
        }
    }

    public static Window3D? GetButton(uint id)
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

    public static int GetAttitude(ClientGameObject? player, ClientGameObject? @object)
    {
        float attitude = 0;
        if (player != null && @object != null && @object.GetAttitudeTowards(ref attitude, player) == 0)
        {
            if (attitude <= Reputation.HostileReputation)
            {
                return -1;
            }
            if (attitude >= Reputation.FriendlyReputation)
            {
                return 1;
            }
        }
        return 0;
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

        ClientGameObject? found = ObjectDatabase.FindById(@object.GetId(), (int)ObjectKind.Ship);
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
                    if (playerShip != null && Ship.Cast(playerShip)!.PlayerGroupId == ship.PlayerGroupId)
                    {
                        return InterfaceColors.Pink;
                    }
                }
            }
        }

        float attitude = 0;
        if (@object.GetAttitudeTowards(ref attitude, player) != 0)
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

    public static int GetReputationLevel(float reputation)
    {
        if (reputation <= Reputation.HostileReputation)
        {
            return 0;
        }
        if (reputation <= UnfriendlyReputation)
        {
            return 1;
        }
        if (reputation >= Reputation.FriendlyReputation)
        {
            return 4;
        }
        if (reputation > LikedReputation)
        {
            return 3;
        }
        return 2;
    }

    public static uint GetTypeName(ObjectType type)
    {
        foreach (var name in s_typeNames)
        {
            if (name.type == type)
            {
                return name.ids;
            }
        }
        return 0;
    }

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
    public static ushort[] BufferCharacters = new ushort[4096];
    public static ushort[] TextCharacters = new ushort[4096];

    public static string? Buffer()
    {
        return Read(BufferCharacters, 0);
    }

    public static string? Text()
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
    internal const uint IdsClickTip = 0x45E;
    internal const uint IdsClickTipCityscape = 0x3A0;
    internal static readonly (ObjectType type, uint ids)[] s_typeNames =
    {
        (ObjectType.None, 0x708),
        (ObjectType.Moon, 0x708),
        (ObjectType.Planet, 0x709),
        (ObjectType.Sun, 0x70A),
        (ObjectType.BlackHole, 0x70B),
        (ObjectType.Satellite, 0x70C),
        (ObjectType.DockingRing, 0x70D),
        (ObjectType.JumpGate, 0x70E),
        (ObjectType.TradelaneRing, 0x70F),
        (ObjectType.Station, 0x710),
        (ObjectType.Waypoint, 0x711),
        (ObjectType.AirlockGate, 0x712),
        (ObjectType.JumpHole, 0x713),
        (ObjectType.WeaponsPlatform, 0x714),
        (ObjectType.DestroyableDepot, 0x715),
        (ObjectType.NonTargetable, 0x716),
        (ObjectType.MissionSatellite, 0x717),
        (ObjectType.Fighter, 0x718),
        (ObjectType.Freighter, 0x719),
        (ObjectType.Gunboat, 0x71A),
        (ObjectType.Cruiser, 0x71B),
    };

    internal static bool InCityscape()
    {
        RoomObject? room = LocationController.Instance.GetCurrentRoom();
        BaseData? @base = LocationController.Instance.GetCurrentBaseData();
        return room != null && @base != null && room.Room == BaseData.MakeLocationId(@base.GetBaseId(), "Cityscape");
    }
}
