using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Server;

public static class ServerChat
{
    internal const uint MaximumTextLength = 1024;

    internal static bool EncodeText(TextStyle style, string message, ref uint size)
    {
        RenderDisplayList list = new RenderDisplayList();
        list.Nodes.Add(new RdlEntry(new StyleNode(style)));
        list.Nodes.Add(new RdlEntry(new TextNode(message, -1)));
        byte[] commandBuffer = ServerModule.Current._commandBuffer;
        return new BinaryRdlWriter().WriteBuffer(list, commandBuffer, (uint)commandBuffer.Length, ref size);
    }

    internal static void Invite(ClientId client, ClientId target, string? name)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client) || !ServerModule.Current.Players.IsLoggedIn(target))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        PlayerData other = ServerModule.Current.Players[target];
        if (!other.HasCharacter() || (name != null && !global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(name, other.GetCharacterName())))
        {
            return;
        }

        PlayerGroup? group = player.Group;
        if (group == null)
        {
            group = new PlayerGroup();
            group.AddMember(client);
        }

        if (player.Client == other.Client)
        {
            SendGroupMessage(client, GroupMessageType.InviteSelf, player.GetClientId());
        }
        else if (other.MissionId != 0)
        {
            SendGroupMessage(player.GetClientId(), GroupMessageType.OnMission, other.GetClientId());
        }
        else if (group.IsFull())
        {
            SendGroupMessage(client, GroupMessageType.InviteFull, player.GetClientId());
        }
        else if (group.IsMember(other.Client))
        {
            SendGroupMessage(client, GroupMessageType.InviteMember, other.GetClientId());
        }
        else
        {
            group.AddInvite(other.Client);
            SendGroupMessage(client, GroupMessageType.InviteSent, other.GetClientId());
            SendGroupMessage(other.GetClientId(), GroupMessageType.Invited, client);
        }
    }

    internal static void Join(ClientId client, ClientId target, string? name)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client) || !ServerModule.Current.Players.IsLoggedIn(target))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        PlayerData other = ServerModule.Current.Players[target];
        if (!other.HasCharacter() || (name != null && !global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(name, other.GetCharacterName())))
        {
            return;
        }

        PlayerGroup? group = other.Group;
        if (player.Client == other.Client)
        {
            SendGroupMessage(client, GroupMessageType.JoinSelf, player.GetClientId());
        }
        else if (group == null || !group.IsInvited(player.Client))
        {
            SendGroupMessage(client, GroupMessageType.NotInvited, player.GetClientId());
        }
        else if (group.IsMember(player.Client))
        {
            SendGroupMessage(client, GroupMessageType.JoinMember, other.GetClientId());
        }
        else if (player.MissionId != 0)
        {
            SendGroupMessage(player.GetClientId(), GroupMessageType.OnMission, player.GetClientId());
        }
        else if (group.IsFull())
        {
            SendGroupMessage(client, GroupMessageType.JoinFull, other.GetClientId());
        }
        else
        {
            if (player.Group != null)
            {
                player.Group.RemoveMember(player.Client);
            }
            SendGroupMessage(player.GetClientId(), GroupMessageType.Joined, other.GetClientId());
            group.AddMember(player.Client);
            group.RemoveInvite(player.Client);
        }
    }

    internal static void Leave(ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.Group != null)
        {
            player.Group.RemoveMember(player.Client);
        }
        else
        {
            SendGroupMessage(player.GetClientId(), GroupMessageType.NotInGroup, player.GetClientId());
        }
    }

    internal static void HandleGroupMessage(ChatId from, uint size, byte[]? data)
    {
        if (size != GroupMessage.Size)
        {
            return;
        }

        GroupMessage message = GroupMessage.FromBytes(data);
        switch (message.Type)
        {
            case GroupMessageType.Invite:
                Invite(from.Client, message.Client, null);
                break;

            case GroupMessageType.Leave:
                Leave(from.Client);
                break;

            case GroupMessageType.Join:
                Join(from.Client, message.Client, null);
                break;

            default:
                break;
        }
    }

    internal static ClientId FindCharacterClient(ChatMessage message, string name)
    {
        if (message.Sender.IsChannel)
        {
            return ClientId.None;
        }

        for (PlayerData? player = ServerModule.Current.Players.NextActivePlayer(null); player != null; player = ServerModule.Current.Players.NextActivePlayer(player))
        {
            if (player.HasCharacter() && global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(name, player.GetCharacterName()))
            {
                return player.GetClientId();
            }
        }
        return ClientId.None;
    }

    internal static void InviteCommand(ChatMessage message, List<string> arguments)
    {
        if (arguments.Count >= 3)
        {
            ClientId target = FindCharacterClient(message, arguments[2]);
            if (target != ClientId.None)
            {
                Invite(message.Sender.Client, target, arguments[2]);
            }
        }
    }

    internal static void JoinCommand(ChatMessage message, List<string> arguments)
    {
        if (arguments.Count >= 3)
        {
            ClientId target = FindCharacterClient(message, arguments[2]);
            if (target != ClientId.None)
            {
                Join(message.Sender.Client, target, arguments[2]);
            }
        }
    }

    internal static void LeaveCommand(ChatMessage message, List<string> arguments)
    {
        if (!message.Sender.IsChannel)
        {
            Leave(message.Sender.Client);
        }
    }

    internal static void EchoCommand(ChatMessage message, List<string> arguments)
    {
        uint size = 0;
        if (!EncodeText(TextStyle.Notice, arguments.Count == 2 ? arguments[1] : "invalid argument count", ref size))
        {
            GameLog.Notice("Failed to encode echo message.");
            return;
        }
        ServerModule.Current.ChatClient.DispatchChat(message.Sender, message.Sender, size, ServerModule.Current._commandBuffer);
    }

    internal static void SendToChannel(ChatMessage message, List<string> arguments, ChatId channel, TextStyle style)
    {
        if (arguments.Count != 3)
        {
            return;
        }

        message.Recipient = channel;
        uint size = 0;
        if (!EncodeText(style, arguments[2], ref size))
        {
            GameLog.Notice("Failed to re-encode chat message.");
            return;
        }
        message.Rdl = ServerModule.Current._commandBuffer;
        message.Size = size;
        message.Changed = true;
    }

    internal static void UniverseCommand(ChatMessage message, List<string> arguments)
    {
        SendToChannel(message, arguments, ChatId.Universe, TextStyle.Universe);
    }

    internal static void SystemCommand(ChatMessage message, List<string> arguments)
    {
        SendToChannel(message, arguments, ChatId.System, TextStyle.System);
    }

    internal static void LocalCommand(ChatMessage message, List<string> arguments)
    {
        SendToChannel(message, arguments, ChatId.Local, TextStyle.Local);
    }

    internal static void GroupCommand(ChatMessage message, List<string> arguments)
    {
        SendToChannel(message, arguments, ChatId.Group, TextStyle.Group);
    }

    public const string ChatSpace = "[\\s\\u180E-[\\u0085\\u00A0\\uFEFF]]+";
    public const string ChatRest = "([^\\n]*)";
    internal static readonly ImmutableArray<(global::System.Text.RegularExpressions.Regex pattern, CommandHandler handler)> s_commands =
    [
        (Command("^echo" + ChatSpace + ChatRest), EchoCommand),
        (Command("^(invite|i)" + ChatSpace + ChatRest), InviteCommand),
        (Command("^(join|j)" + ChatSpace + ChatRest), JoinCommand),
        (Command("^(leave|lv)"), LeaveCommand),
        (Command("^(universe|u)" + ChatSpace + ChatRest), UniverseCommand),
        (Command("^(system|s)" + ChatSpace + ChatRest), SystemCommand),
        (Command("^(local|l)" + ChatSpace + ChatRest), LocalCommand),
        (Command("^(group|g)" + ChatSpace + ChatRest), GroupCommand),
    ];

    private static global::System.Text.RegularExpressions.Regex Command(string pattern) =>
        new(pattern, global::System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    internal static bool RunCommands(ChatMessage message, string line)
    {
        for (int index = s_commands.Length - 1; index >= 0; index--)
        {
            (global::System.Text.RegularExpressions.Regex pattern, CommandHandler handler) = s_commands[index];
            global::System.Text.RegularExpressions.Match match = pattern.Match(line);
            if (match.Success)
            {
                List<string> arguments = new();
                for (int group = 0; group < match.Groups.Count; group++)
                {
                    arguments.Add(match.Groups[group].Value);
                }
                handler(message, arguments);
                return true;
            }
        }
        return false;
    }

    internal static void ChatToUniverse(PlayerData? player, ChatId recipient, uint size)
    {
        if (player != null && (player.Account == null || !player.Account.Administrator))
        {
            GameLog.Notice("Universe chat attempted from an account without the proper rights.");
            return;
        }

        for (PlayerData? other = ServerModule.Current.Players.NextActivePlayer(null); other != null; other = ServerModule.Current.Players.NextActivePlayer(other))
        {
            ServerModule.Current.ChatClient.DispatchChat(other.GetClientId(), recipient, size, ServerModule.Current._chatBuffer);
        }
    }

    internal static void ChatToSystem(PlayerData? player, SystemId? system, ChatId recipient, uint size)
    {
        if (player == null && system == null)
        {
            GameLog.Notice("System chat attempted without a player or console system.");
            return;
        }

        for (PlayerData? other = ServerModule.Current.Players.NextActivePlayer(null); other != null; other = ServerModule.Current.Players.NextActivePlayer(other))
        {
            if ((player != null && other.System == player.System) || other.System == system)
            {
                ServerModule.Current.ChatClient.DispatchChat(other.GetClientId(), recipient, size, ServerModule.Current._chatBuffer);
            }
        }
    }

    internal static void ChatToLocal(PlayerData? player, ClientId client, ChatId from, ChatId recipient, uint size)
    {
        if (player == null)
        {
            GameLog.Notice("Local chat attempted from console.");
            return;
        }

        if (ServerModule.Current._systemMap.TryGetValue(player.System, out StarSystem? system))
        {
            SortedSet<ClientId> players = new();
            system.GetKnownPlayers(client, players);
            foreach (ClientId known in players)
            {
                ServerModule.Current.ChatClient.DispatchChat(known, recipient, size, ServerModule.Current._chatBuffer);
            }
        }

        ServerModule.Current.ChatClient.DispatchChat(from, recipient, size, ServerModule.Current._chatBuffer);
    }

    internal static void ChatToGroup(PlayerData? player, uint size)
    {
        if (player != null && player.Group != null)
        {
            player.Group.DeliverChat(size, ServerModule.Current._chatBuffer);
        }
        else
        {
            GameLog.Notice("Console group chat attempted. Feature is not implemented.");
        }
    }

    internal static void ChatToPlayer(ChatId from, ChatId recipient, uint size)
    {
        if (ServerModule.Current.Players.IsLoggedIn(recipient.Client))
        {
            ServerModule.Current.ChatClient.DispatchChat(recipient, from, size, ServerModule.Current._chatBuffer);
        }
        ServerModule.Current.ChatClient.DispatchChat(from, recipient, size, ServerModule.Current._chatBuffer);
    }

    public static void SendGroupMessage(ClientId recipient, GroupMessageType type, ClientId who)
    {
        byte[] bytes = new GroupMessage { Type = type, Client = who }.ToBytes();
        ServerModule.Current.ChatClient.DispatchChat(recipient, ChatId.GroupControl, (uint)bytes.Length, bytes);
    }

    public static void SendGroupMessageToAll(GroupMessageType type, ClientId who)
    {
        for (PlayerData? player = ServerModule.Current.Players.NextActivePlayer(null); player != null; player = ServerModule.Current.Players.NextActivePlayer(player))
        {
            SendGroupMessage(player.GetClientId(), type, who);
        }
    }

}
