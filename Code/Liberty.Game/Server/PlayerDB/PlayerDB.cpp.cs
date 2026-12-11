
using System.Collections.Generic;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.PlayerDB_cpp;

public partial class PlayerDB
{
    public PlayerDB()
    {
        data = null;
        maxPlayers = 0;
        serverID = 0;
        createAccounts = false;
        multipleCharacters = false;
    }

    public void free()
    {
        if (data != null)
        {
            for (int i = data.Length - 1; i >= 0; i--)
            {
                data[i].Delete();
            }
        }
        data = null;
        maxPlayers = 0;
    }

    public void init(uint max_players, bool create_accounts, bool multiple_characters)
    {
        createAccounts = create_accounts;
        multipleCharacters = multiple_characters;
        maxPlayers = max_players;
        data = Arrays.New((int)max_players, () => new PlayerData());

        string accountsPath = GetAccountsPath();
        if (!IsMPServer())
        {
            return;
        }

        BuildDirectory(accountsPath);

        string file = MakePath(accountsPath, ACCOUNTS_CONFIG, ACCOUNTS_CONFIG_EXT);
        for (;;)
        {
            byte[] read = new byte[2 * sizeof(uint) + 2 * ACCOUNT_STRING_SIZE];
            bool opened = true;
            try
            {
                using global::System.IO.FileStream config = new(file, global::System.IO.FileMode.Open, global::System.IO.FileAccess.Read,
                    global::System.IO.FileShare.ReadWrite);
                config.ReadAtLeast(read, read.Length, throwOnEndOfStream: false);
            }
            catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
            {
                opened = false;
            }

            if (!opened)
            {
                GameRandom.Seed(unchecked((int)global::System.Environment.TickCount64 ^ global::System.Environment.ProcessId));
                uint magic = Random32();
                serverID = Random32() ^ Random32();
                serverAccount.GenerateAccount("SERVER");
                byte[] config = new byte[2 * sizeof(uint) + 2 * ACCOUNT_STRING_SIZE];
                global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(config, magic);
                global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(global::System.MemoryExtensions.AsSpan(config, sizeof(uint)), serverID);
                AccountStringBytes(serverAccount.GetAccountNameChar()).CopyTo(config, 2 * sizeof(uint));
                AccountStringBytes(serverAccount.GetAccountNameSigChar()).CopyTo(config, 2 * sizeof(uint) + ACCOUNT_STRING_SIZE);
                try
                {
                    global::System.IO.File.WriteAllBytes(file, config);
                }
                catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
                {
                    SERVER_ERROR("Server/PlayerDB/PlayerDB.cpp", 122, $"cannot create {file}\n");
                    break;
                }
                continue;
            }

            serverID = global::System.BitConverter.ToUInt32(read, sizeof(uint));
            serverAccount.LoadAccountFromStrings(AccountString(global::System.MemoryExtensions.AsSpan(read, 2 * sizeof(uint), ACCOUNT_STRING_SIZE)),
                AccountString(global::System.MemoryExtensions.AsSpan(read, 2 * sizeof(uint) + ACCOUNT_STRING_SIZE, ACCOUNT_STRING_SIZE)));
            if (serverAccount.VerifyAccount())
            {
                break;
            }
            DeleteFile(file);
        }

        GameRandom.Seed(unchecked((int)global::System.Environment.TickCount64));

        foreach (string folder in ListFolder(accountsPath, "*", null, LIST_FOLDERS))
        {
            string dir = MakePath(accountsPath, folder, null);

            CAccount account = new CAccount();
            account.InitFromFolder(dir);
            accounts[account.name] = account;

            foreach (string listed in ListFolder(dir, "*", FILE_EXTENSION, LIST_ALL))
            {
                string characterFile = AsciiLower(listed);
                characters[characterFile] = account;

                string name = ReadCharacterName(MakePath(dir, characterFile, null));
                if (name.Length != 0)
                {
                    account.characters.Add(name);
                }
            }
        }

        LoadCheatMessage();
    }

    public void BuildLocalUserDir()
    {
        if (IsMPServer())
        {
            BuildDirectory(GetAccountsPath());
        }
    }

    public string MakeLocalUserPath(string file_name)
    {
        return GetAccountsPath() + "\\" + file_name;
    }

    public bool CreateAccount(ref string name)
    {
        string dir = GetAccountPath(name);
        if (global::System.IO.Path.Exists(dir))
        {
            return false;
        }
        BuildDirectory(dir);
        if (!global::System.IO.Path.Exists(dir))
        {
            return false;
        }

        try
        {
            global::System.IO.File.WriteAllBytes(MakePath(dir, "name", null),
                global::Liberty.Game.Text.ToUtf16(Scramble(name, NAME_KEY)));
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            DeleteAccount(ref name);
            return false;
        }

        if (!SinglePlayer())
        {
            SERVER_LOG($"Create account {name} \"{dir}\"\n");
        }

        CAccount created = new CAccount();
        created.InitFromFolder(dir);
        accounts[created.name] = created;
        return true;
    }

    public void DeleteAccount(ref string name)
    {
        CAccount? account = FindAccountFromName(ref name);
        if (account != null)
        {
            account.ForceLogout();
        }

        string dir = GetAccountPath(name);
        foreach (string entry in ListFolder(dir, "*", null, LIST_FILES))
        {
            DeleteFile(MakePath(dir, entry, null));
        }
        try
        {
            global::System.IO.Directory.Delete(dir, recursive: false);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
        }

        if (!SinglePlayer())
        {
            SERVER_LOG($"Delete account {name} \"{dir}\"\n");
        }

        if (account != null)
        {
            foreach (string character in account.characters)
            {
                characters.Remove(GetCharacterFile("", character));
            }
            accounts.Remove(name);
            account.Delete();
        }
    }

    public CAccount? FindAccountFromName(ref string name)
    {
        return accounts.GetValueOrDefault(name);
    }

    public CAccount? FindAccountFromCharacterID(ref string file_name)
    {
        return characters.GetValueOrDefault(file_name);
    }

    public void DeleteCharacterFromID(ref string file_name)
    {
        CAccount? account = FindAccountFromCharacterID(ref file_name);
        if (account != null)
        {
            account.DeleteCharacterFromID(ref file_name);
        }
        characters.Remove(file_name);
    }

    public byte login(SLoginInfo info, uint client)
    {
        for (PlayerData? player = traverse_active(null); player != null; player = traverse_active(player))
        {
            if (!multipleCharacters && global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(player.accountName, info.account))
            {
                return LOGIN_IN_USE;
            }
        }
        return load_user_data(info, client);
    }

    public PlayerData? traverse_active(PlayerData? player)
    {
        int next = player == null ? 0 : global::System.Array.IndexOf(data!, player) + 1;
        while (data != null && next < data.Length)
        {
            if (data[next].client != 0)
            {
                return data[next];
            }
            next++;
        }
        return null;
    }

    private byte load_user_data(SLoginInfo info, uint client)
    {
        string dir = GetAccountPath(info.account);

        if (!global::System.IO.Path.Exists(dir))
        {
            if (!info.newAccount || !create_account(info))
            {
                return LOGIN_REJECTED;
            }
        }

        if (!SinglePlayer())
        {
            string? name = ReadAccountNameFile(MakePath(dir, "name", null));
            if (name != info.account)
            {
                return LOGIN_REJECTED;
            }
        }

        return data[to_index(client)].load(dir, info, client);
    }

    private bool create_account(SLoginInfo info)
    {
        string dir = GetAccountPath(info.account);

        if (SinglePlayer())
        {
            if (!global::System.IO.Path.Exists(dir))
            {
                BuildDirectory(dir);
            }
            return create_restart_file(dir);
        }

        if (createAccounts)
        {
            string name = info.account;
            return CreateAccount(ref name);
        }
        return false;
    }

    public bool create_new_character(SCreateCharacterInfo info, uint client)
    {
        string name = info.name;
        string id = GetCharacterFile("", name);
        if (FindAccountFromCharacterID(ref id) != null)
        {
            return false;
        }

        PlayerData player = data[to_index(client)];
        CAccount? account = player.account;

        if (account != null && (uint)account.characters.Count >= MAX_CHARACTERS)
        {
            return true;
        }

        if (!player.create_character(info))
        {
            return false;
        }
        if (account != null)
        {
            account.characters.Add(name);
            characters[id] = account;
        }
        return true;
    }

    public void cleanup(uint client)
    {
        PlayerData player = this[client];

        RemoveClientFromSpace(client);
        RemoveClientFromBase(client);

        if ((player.system & ID_MASK) != 0)
        {
            SystemExitMessage message = new() { system = player.system, toSystem = 0, client = client };
            SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_EXIT, message);
        }

        if (player.tradeOffer != null)
        {
            ServerModule.Current.Server.TerminateTrade(client, TradeResult.ENDED);
        }
    }

    public void logout(uint client)
    {
        PlayerData player = data[to_index(client)];

        if (!SinglePlayer())
        {
            player.save();
        }
        cleanup(client);

        uint id = client;
        SendControllerMessage((int)CONTROLLER_MSG_LOGOUT, id);

        if (player.group != null)
        {
            player.group.HandleClientLogout(client);
        }

        if (player.has_character())
        {
            for (uint other = 1; other <= maxPlayers; other++)
            {
                if (other != client && is_valid(other))
                {
                    ServerModule.Current.pClient.PlayerIsLeavingServer(other, client);
                }
            }
        }

        string accountName = player.accountName;
        CAccount? account = FindAccountFromName(ref accountName);
        if (account != null && !SinglePlayer())
        {
            SERVER_LOG($"Logout on account {accountName} (\"{account.id}\")\n");
        }

        player.clear();
    }

    public void logout_all()
    {
        PlayerData? player;
        while ((player = traverse_active(null)) != null)
        {
            logout(player.client);
        }
    }

    public string? GetActiveCharacterName(uint client)
    {
        if (is_valid(client))
        {
            PlayerData player = this[client];
            if (player.has_character())
            {
                return player.get_character_name();
            }
        }
        return null;
    }

    public void SetMOTD(ref string text)
    {
        motd = text;
        for (uint client = 1; client <= maxPlayers; client++)
        {
            if (is_valid(client))
            {
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_MOTD(client, text);
            }
        }
    }

    public uint GetGroupID(uint client)
    {
        if (is_valid(client))
        {
            CPlayerGroup? group = this[client].group;
            if (group != null)
            {
                return group.GetID();
            }
        }
        return 0;
    }

    public void SendGroupID(uint client, uint group)
    {
        for (uint i = 1; i <= maxPlayers; i++)
        {
            if (is_valid(i))
            {
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_GROUP(i, client, group);
            }
        }
    }

    public void SendSystemID(uint client, uint system)
    {
        for (uint i = 1; i <= maxPlayers; i++)
        {
            if (is_valid(i))
            {
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_SYSTEM(i, client, system);
            }
        }
    }
}

internal static partial class PlayerDB_cpp
{
    internal const string ACCOUNTS_CONFIG = "accounts";
    internal const string ACCOUNTS_CONFIG_EXT = "cfg";
    internal const int ACCOUNT_STRING_SIZE = 36;

    internal static uint Random32()
    {
        uint high = (uint)GameRandom.Next(1 << 16) << 16;
        return high | (uint)GameRandom.Next(1 << 16);
    }

    internal static byte[] AccountStringBytes(string? text)
    {
        byte[] bytes = new byte[ACCOUNT_STRING_SIZE];
        byte[] ansi = global::System.Text.Encoding.Latin1.GetBytes(text ?? "");
        global::System.Array.Copy(ansi, bytes, global::System.Math.Min(ansi.Length, bytes.Length));
        return bytes;
    }

    internal static string AccountString(global::System.ReadOnlySpan<byte> bytes)
    {
        int end = global::System.MemoryExtensions.IndexOf(bytes, (byte)0);
        return global::System.Text.Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
    }
}
