using System;
using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.Bases;

public class BaseSupport : ContentObject
{
    public const string Name = "BaseSupport";

    public BaseSupport()
    {
        GenericScripts.Load("scripts\\gcs\\genericScripts.ini");
    }

    protected override void Destruct()
    {
        GenericScripts.Clear();
        base.Destruct();
    }

    public override void HandleMessage(ControllerMessage message)
    {
        switch (message)
        {
            case ClientMessage arguments and (LocationEnterMessage or MissionStartedMessage):
                RestartRoomScripts(ContentPlayer.Find(arguments.Client));
                break;

            case BaseEnterMessage arguments:
            {
                ContentPlayer player = ContentPlayer.Require(arguments.Client);
                BaseInfo @base = BaseInfo.Require(arguments.Base);
                ArchetypeId ship = ArchetypeId.None;
                Player.GetShipId(arguments.Client, ref ship);

                BaseVisit visit = new();
                if (ship != ArchetypeId.None)
                {
                    VendorMissions.LoadOffers(@base, visit, player);
                }
                News.AddBaseNews(visit, @base.Base, player);
                ContentModule.Current._baseVisits.TryAdd(arguments.Client, visit);
            }
                break;

            case BaseExitMessage arguments:
            {
                BaseInfo? @base = BaseInfo.Find(arguments.Base);
                if (ContentModule.Current._baseVisits.TryGetValue(arguments.Client, out BaseVisit? visit))
                {
                    foreach (uint news in visit.News)
                    {
                        uint handle = news;
                        Gameflow.NewsBroadcastDestroy(ref handle);
                    }
                    visit.News.Clear();
                    VendorMissions.ClearOffers(visit);
                    ContentModule.Current._baseVisits.Remove(arguments.Client);
                }
                else
                {
                    GameLog.Warning("BaseSupport: a player leaves a base he did not enter");
                }

                if (@base != null)
                {
                    if (BasePop.HasCharacters(arguments.Client))
                    {
                        GameLog.Warning("BaseSupport: a player leaves a base with his bar characters still there");
                    }
                    @base.Unload();
                }
            }
                break;

            case GameflowObjectSelectedMessage arguments:
            {
                ContentPlayer? player = ContentPlayer.Find(arguments.Client);
                if (player == null)
                {
                    break;
                }
                BaseInfo? @base = player.GetBase();
                Character? character = default;
                if (@base == null || !@base.FindCharacter(ref character, arguments.Object))
                {
                    break;
                }

                player.Meet(@base.Base, character.Nickname);
                character.AddTalk();
                if (character.Offer.Content is RumorRecord rumor)
                {
                    StringId text = rumor.Texts[0];
                    player.Learn(text);

                    RumorHeardMessage heard = new();
                    heard.Client = arguments.Client;
                    heard.Fixture = character.Fixture;
                    Controllers.SendMessage(ObjectIds.All, heard);
                    ShareRumor(player, character, text);
                }
                else
                {
                    RestartRoomScripts(player);
                }
            }
                break;

            case MissionResponseMessage response:
            {
                if (!response.Accepted)
                {
                    break;
                }

                ClientId client = response.Client;
                ContentPlayer? player = ContentPlayer.Find(client);
                if (player == null)
                {
                    break;
                }

                if (response.Type == OfferResponseType.Vendor)
                {
                    if (!ContentModule.Current._baseVisits.TryGetValue(client, out BaseVisit? visit))
                    {
                        break;
                    }
                    List<MissionVendorOffer> offers = visit.Offers;
                    foreach (MissionVendorOffer offer in offers)
                    {
                        if (offer.Id != response.Id)
                        {
                            continue;
                        }

                        FormattedText text = new();
                        bool accepted = false;
                        if (player.GetGroupMission() == 0)
                        {
                            accepted = offer.Info.RequiredCreator.Accept(text);
                            if (accepted)
                            {
                                uint controller = Controllers.Create("content.dll", offer.Info.ControllerName,
                                    offer.Info.Parameters, Controllers.Priority.PriorityAboveNormal);

                                IdString noNpc = new();
                                player.StartMission(controller, BaseId.None, in noNpc, false, StringId.None);

                                MissionResponseMessage start = new();
                                start.Id = response.Id;
                                start.Type = response.Type;
                                start.Accepted = response.Accepted;
                                start.Client = client;
                                Controllers.SendMessage(controller, start);
                            }
                        }
                        else
                        {
                            text.BeginMadLib(MissionAlreadyTakenText);
                        }

                        Gameflow.MissionVendorAcceptance(offer.Handle, accepted, text, client);
                        if (accepted)
                        {
                            Gameflow.MissionVendorOfferDestroy(ref offer.Handle);
                            ((IReferenceCounted)offer.Info.RequiredCreator).Release();
                            offers.Remove(offer);
                        }
                        break;
                    }
                }
                else if (response.Type == OfferResponseType.Character)
                {
                    BaseInfo? @base = player.GetBase();
                    RoomInfo? room = @base != null ? @base.FindRoom(player.GetRoomId()) : null;
                    if (room == null)
                    {
                        break;
                    }
                    foreach (Character roomCharacter in room.Characters)
                    {
                        if (roomCharacter.Handle == response.Id && roomCharacter.Offer.Accept(player, roomCharacter))
                        {
                            roomCharacter.SetBehavior(Character.NoBehavior);
                            roomCharacter.SetOffer(new Offer());
                        }
                    }
                }

                RestartRoomScripts(player);
            }
                break;
        }
    }

    public static void GetNpcPlacements(RoomId location, List<int> placements)
    {
        int count = Gameflow.GetCharacterPlacementCount(location);
        for (int placementIndex = 0; placementIndex < count; placementIndex++)
        {
            global::System.ReadOnlySpan<char> name = Gameflow.GetCharacterPlacementName(location, placementIndex);
            int matchedParts = 0;
            int offset = global::System.MemoryExtensions.IndexOfAnyExcept(name, '\\', '/');
            int start = offset;
            while (start != -1)
            {
                offset = global::System.MemoryExtensions.IndexOfAny(name[start..], '\\', '/');
                int end = offset == -1 ? -1 : start + offset;
                string part = name.Slice(start, end == -1 ? name.Length - start : end - start).ToString();
                start = end;

                switch (matchedParts)
                {
                    case 0:
                        if (string.Equals(part, "zg", StringComparison.OrdinalIgnoreCase))
                        {
                            matchedParts = 1;
                        }
                        break;

                    case 1:
                        if (string.Equals(part, "npc", StringComparison.OrdinalIgnoreCase))
                        {
                            matchedParts = 2;
                        }
                        break;

                    case 2:
                        if (part[0] is 'm' or 'M')
                        {
                            matchedParts = 3;
                        }
                        break;

                    case 3:
                        if (string.Equals(part, "a", StringComparison.OrdinalIgnoreCase))
                        {
                            matchedParts = 4;
                            placements.Add(placementIndex);
                        }
                        break;
                }

                if (start != -1)
                {
                    offset = global::System.MemoryExtensions.IndexOfAnyExcept(name[start..], '\\', '/');
                    start = offset == -1 ? -1 : start + offset;
                }
            }
        }
    }
    public static void NotifyBribe(ContentPlayer player)
    {
        if (ContentModule.Current._baseVisits.TryGetValue(player.GetClient(), out BaseVisit? visit))
        {
            VendorMissions.ClearOffers(visit);
            VendorMissions.LoadOffers(player.RequiredBase, visit, player);
        }
    }
    internal const StringId MissionAlreadyTakenText = (StringId)1840;

    internal static void RestartRoomScripts(ContentPlayer? player)
    {
        if (player == null)
        {
            return;
        }
        BaseInfo? @base = player.GetBase();
        if (@base == null)
        {
            return;
        }
        RoomInfo? room = @base.FindRoom(player.GetRoomId());
        if (room == null)
        {
            return;
        }

        foreach (Character character in room.Characters)
        {
            CharacterScripts.StartCharacterScript(character);
        }
    }

    internal static void ShareRumor(ContentPlayer player, Character character, StringId text)
    {
        RoomInfo? room = player.RequiredBase.FindRoom(player.GetRoomId());
        if (room == null)
        {
            return;
        }

        foreach (Character roomCharacter in room.Characters)
        {
            if (roomCharacter.Offer.Content is RumorRecord rumor && rumor.Texts[0] == text)
            {
                if (roomCharacter != character)
                {
                    roomCharacter.SetOffer(new Offer());
                }
                CharacterScripts.StartCharacterScript(roomCharacter);
            }
        }
    }
}
