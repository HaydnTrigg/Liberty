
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

    protected virtual void Destruct()
    {
        free();
        foreach (var account in accounts)
        {
            account.second.Delete();
        }
        serverAccount.Delete();
    }

    public void Delete() => Destruct();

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

        string? accountsPath = GetAccountsPath();
        if (!IsMPServer())
        {
            return;
        }

        BuildDirectory(accountsPath);

        string file = "";
        MakePath(ref file, accountsPath, ACCOUNTS_CONFIG, ACCOUNTS_CONFIG_EXT);
        for (;;)
        {
            CFile? config = CFile.fopen(file, "rb");
            if (config == null)
            {
                config = CFile.fopen(file, "wb");
                if (config == null)
                {
                    SERVER_ERROR("Server/PlayerDB/PlayerDB.cpp", 122, "cannot create %s\n", file);
                    break;
                }

                CRuntime.srand(CRuntime.GetTickCount() ^ (uint)global::System.Environment.ProcessId);
                uint magic = Random32();
                serverID = Random32() ^ Random32();
                CFile.fwrite(global::System.BitConverter.GetBytes(magic), sizeof(uint), 1, config);
                CFile.fwrite(global::System.BitConverter.GetBytes(serverID), sizeof(uint), 1, config);

                serverAccount.GenerateAccount("SERVER");
                CFile.fwrite(AccountStringBytes(serverAccount.GetAccountNameChar()), ACCOUNT_STRING_SIZE, 1, config);
                CFile.fwrite(AccountStringBytes(serverAccount.GetAccountNameSigChar()), ACCOUNT_STRING_SIZE, 1, config);
                CFile.fclose(config);
                continue;
            }

            byte[] magic1 = new byte[sizeof(uint)];
            byte[] id = new byte[sizeof(uint)];
            byte[] name = new byte[ACCOUNT_STRING_SIZE + 1];
            byte[] signature = new byte[ACCOUNT_STRING_SIZE + 1];
            CFile.fread(magic1, sizeof(uint), 1, config);
            CFile.fread(id, sizeof(uint), 1, config);
            CFile.fread(name, ACCOUNT_STRING_SIZE, 1, config);
            CFile.fread(signature, ACCOUNT_STRING_SIZE, 1, config);
            CFile.fclose(config);

            serverID = global::System.BitConverter.ToUInt32(id);
            serverAccount.LoadAccountFromStrings(CRuntime.FromAnsi(name), CRuntime.FromAnsi(signature));
            if (serverAccount.VerifyAccount())
            {
                break;
            }
            CRuntime._unlink(file);
        }

        CRuntime.srand(CRuntime.GetTickCount());

        foreach (string folder in ListFolder(accountsPath, "*", null, LIST_FOLDERS))
        {
            string dir = "";
            MakePath(ref dir, accountsPath, folder, null);

            CAccount account = new CAccount();
            account.InitFromFolder(dir);
            accounts[account.name] = account;

            foreach (string listed in ListFolder(dir, "*", FILE_EXTENSION, LIST_ALL))
            {
                string characterFile = CRuntime._strlwr(listed);
                characters[characterFile] = account;

                string path = "";
                MakePath(ref path, dir, characterFile, null);
                string name = "";
                ReadCharacterName(path, ref name);
                if (name.Length != 0)
                {
                    account.characters.push_back(name);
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

    public bool MakeLocalUserPath(ref string path, string? file_name)
    {
        path = CFormat.Sprintf("%s\\%s", GetAccountsPath(), file_name);
        return true;
    }

    public bool GetCharactersForAccount(ref string arg0, StdList<string> arg1)
    {
        return true;
    }

    public bool SetAccountPassword(ref string name, ref string password)
    {
        string dir = "";
        GetAccountPath(ref dir, name);
        if (CRuntime._access(dir, 6) != 0)
        {
            return false;
        }

        string file = "";
        MakePath(ref file, dir, "password", null);
        CFile? @out = CFile.fopen(file, "wb");
        if (@out != null)
        {
            string scrambled = "";
            int count = Scramble(ref scrambled, password, password);
            CFile.fwrite(WideBytes(scrambled, count), sizeof(char), count, @out);
            CFile.fclose(@out);
        }
        return true;
    }

    public bool GetAccountAdminRights(ref string name)
    {
        CAccount? account = FindAccountFromName(ref name);
        return account != null && account.admin;
    }

    public bool SetAccountAdminRights(ref string name, bool admin)
    {
        CAccount? account = FindAccountFromName(ref name);
        if (account == null)
        {
            return false;
        }
        SetAccountFlag(name, "admin", admin);
        account.admin = admin;
        return true;
    }

    public bool GetAccountBanned(ref string name)
    {
        CAccount? account = FindAccountFromName(ref name);
        return account != null && !account.enabled;
    }

    public bool BanAccount(ref string name, bool ban)
    {
        CAccount? account = FindAccountFromName(ref name);
        if (account == null)
        {
            return false;
        }
        SetAccountFlag(name, "banned", ban);
        account.enabled = !ban;
        return true;
    }

    public void LockAccountAccess(ref string name)
    {
        CAccount? account = FindAccountFromName(ref name);
        if (account != null)
        {
            account.ForceLogout();
            account.locked = true;
        }
    }

    public void UnlockAccountAccess(ref string name)
    {
        CAccount? account = FindAccountFromName(ref name);
        if (account != null)
        {
            account.locked = false;
        }
    }

    public bool CreateAccount(ref string name)
    {
        string dir = "";
        GetAccountPath(ref dir, name);
        if (CRuntime._access(dir, 6) == 0)
        {
            return false;
        }
        BuildDirectory(dir);
        if (CRuntime._access(dir, 6) != 0)
        {
            return false;
        }

        string file = "";
        MakePath(ref file, dir, "name", null);
        CFile? @out = CFile.fopen(file, "wb");
        if (@out == null)
        {
            DeleteAccount(ref name);
            return false;
        }
        string scrambled = "";
        int count = Scramble(ref scrambled, name, NAME_KEY);
        CFile.fwrite(WideBytes(scrambled, count), sizeof(char), count, @out);
        CFile.fclose(@out);

        if (!SinglePlayer())
        {
            SERVER_LOG("Create account %S \"%s\"\n", name, dir);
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

        string dir = "";
        GetAccountPath(ref dir, name);
        foreach (string entry in ListFolder(dir, "*", null, LIST_FILES))
        {
            string file = "";
            MakePath(ref file, dir, entry, null);
            CRuntime._unlink(file);
        }
        CRuntime._rmdir(dir);

        if (!SinglePlayer())
        {
            SERVER_LOG("Delete account %S \"%s\"\n", name, dir);
        }

        if (account != null)
        {
            foreach (string character in account.characters)
            {
                string file;
                file = "";
                GetCharacterFile(ref file, character);
                characters.erase(file);
            }
            accounts.erase(name);
            account.Delete();
        }
    }

    public CAccount? FindAccountFromName(ref string name)
    {
        var it = accounts.find(name);
        return it != accounts.end() ? it.Value.second : null;
    }

    public CAccount? FindAccountFromClientID(uint client)
    {
        if (client == 0)
        {
            return null;
        }
        return Players[client].account;
    }

    public CAccount? FindAccountFromCharacterID(ref string file_name)
    {
        var it = characters.find(file_name);
        return it != characters.end() ? it.Value.second : null;
    }

    public CAccount? FindAccountFromCharacterName(ref string character)
    {
        string file;
        file = "";
        GetCharacterFile(ref file, character);
        string id = file;
        return FindAccountFromCharacterID(ref id);
    }

    public void DeleteCharacterFromID(ref string file_name)
    {
        CAccount? account = FindAccountFromCharacterID(ref file_name);
        if (account != null)
        {
            account.DeleteCharacterFromID(ref file_name);
        }
        characters.erase(file_name);
    }

    public bool DeleteCharacterFromName(ref string character)
    {
        string file;
        file = "";
        GetCharacterFile(ref file, character);
        string id = file;
        DeleteCharacterFromID(ref id);
        return true;
    }

    public byte login(SLoginInfo info, uint client)
    {
        for (PlayerData? player = traverse_active(null); player != null; player = traverse_active(player))
        {
            if (!multipleCharacters && CRuntime.WcsICmp(player.accountName, AsWide(info.account)) == 0)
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
        string dir = "";
        GetAccountPath(ref dir, AsWide(info.account));

        if (CRuntime._access(dir, 6) != 0)
        {
            if (!info.unknownC0 || create_account(info) != 0)
            {
                return LOGIN_REJECTED;
            }
        }

        if (!SinglePlayer())
        {
            string file = "";
            MakePath(ref file, dir, "name", null);
            CFile? @in = CFile.fopen(file, "rb");
            if (@in == null)
            {
                return LOGIN_REJECTED;
            }
            byte[] scrambled = new byte[1024 * sizeof(char)];
            string name = "";
            int count = CFile.fread(scrambled, sizeof(char), 1024, @in);
            CFile.fclose(@in);
            Unscramble(ref name, new string(global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, char>(new global::System.ReadOnlySpan<byte>(scrambled, 0, count * sizeof(char)))), count, NAME_KEY);

            string account = AsWide(info.account);
            if (count != account.Length || string.CompareOrdinal(name, 0, account, 0, count) != 0)
            {
                return LOGIN_REJECTED;
            }
        }

        return data[to_index(client)].load(dir, info, client);
    }

    private int create_account(SLoginInfo info)
    {
        string dir = "";
        GetAccountPath(ref dir, AsWide(info.account));

        if (SinglePlayer())
        {
            if (CRuntime._access(dir, 6) != 0)
            {
                BuildDirectory(dir);
            }
            return create_restart_file(dir) ? 0 : -1;
        }

        if (createAccounts)
        {
            string name = AsWide(info.account);
            return CreateAccount(ref name) ? 0 : -1;
        }
        return -1;
    }

    public bool create_new_character(in SCreateCharacterInfo info, uint client)
    {
        string name = NewCharacterName(info);
        string file;
        file = "";
        GetCharacterFile(ref file, name);
        string id = file;
        if (FindAccountFromCharacterID(ref id) != null)
        {
            return false;
        }

        PlayerData player = data[to_index(client)];
        CAccount? account = player.account;

        if (account != null && (uint)account.characters.size() >= MAX_CHARACTERS)
        {
            return true;
        }

        if (!player.create_character(info))
        {
            return false;
        }
        if (account != null)
        {
            account.characters.push_back(name);
            characters[id] = account;
        }
        return true;
    }

    public void cleanup(uint client)
    {
        PlayerData player = Players[client];

        RemoveClientFromSpace(client);
        RemoveClientFromBase(client);

        if ((player.system & ID_MASK) != 0)
        {
            SystemExitMessage message = new() { system = player.system, toSystem = 0, client = client };
            SendControllerMessage((int)CONTROLLER_MSG_SYSTEM_EXIT, message);
        }

        if (player.tradeOffer != null)
        {
            Globals.Server.TerminateTrade(client, 4);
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
        serverStats.logouts++;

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
                    pClient.PlayerIsLeavingServer(other, client);
                }
            }
        }

        string accountName = player.accountName;
        CAccount? account = FindAccountFromName(ref accountName);
        if (account != null && !SinglePlayer())
        {
            SERVER_LOG("Logout on account %S (\"%s\")\n", accountName, account.id);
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
        if (Players.is_valid(client))
        {
            PlayerData player = Players[client];
            if (player.has_character())
            {
                return player.get_character_name();
            }
        }
        return null;
    }

    public uint CountPlayersInSystem(int system)
    {
        uint count = 0;
        for (uint i = 0; i < maxPlayers; i++)
        {
            if (data[i].system == (uint)system)
            {
                count++;
            }
        }
        return count;
    }

    public void SetMOTD(ref string text)
    {
        motd = text;
        for (uint client = 1; client <= maxPlayers; client++)
        {
            if (is_valid(client))
            {
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE(client, text);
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
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_4(i, client, group);
            }
        }
    }

    public void SendSystemID(uint client, uint system)
    {
        for (uint i = 1; i <= maxPlayers; i++)
        {
            if (is_valid(i))
            {
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_5(i, client, system);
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
        uint high = (uint)CRuntime.rand() << 16;
        return high | ((uint)CRuntime.rand() & 0xFFFF);
    }

    internal static void SetAccountFlag(string account, string? flag, bool set)
    {
        string dir = "";
        string file = "";
        GetAccountPath(ref dir, account);
        MakePath(ref file, dir, flag, null);

        if (set)
        {
            CFile? @out = CFile.fopen(file, "wb");
            if (@out != null)
            {
                CFile.fclose(@out);
            }
        }
        else
        {
            CRuntime._unlink(file);
        }
    }

    internal static string AsWide(ushort[] text)
    {
        global::System.ReadOnlySpan<char> chars = global::System.Runtime.InteropServices.MemoryMarshal.Cast<ushort, char>(new global::System.ReadOnlySpan<ushort>(text));
        int end = global::System.MemoryExtensions.IndexOf(chars, '\0');
        return new string(end >= 0 ? chars.Slice(0, end) : chars);
    }

    internal static byte[] AccountStringBytes(string? text)
    {
        byte[] bytes = new byte[ACCOUNT_STRING_SIZE];
        byte[] ansi = CRuntime.Ansi(text ?? "");
        global::System.Array.Copy(ansi, bytes, global::System.Math.Min(ansi.Length, bytes.Length));
        return bytes;
    }

    internal static byte[] WideBytes(string text, int count)
    {
        return global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(text, 0, count)).ToArray();
    }
}
