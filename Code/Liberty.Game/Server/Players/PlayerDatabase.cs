using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server.Players;

public class PlayerDatabase
{
    public PlayerData this[uint client]
    {
        get
        {
            return Slots[ToIndex(client)];
        }
    }

    public bool IsLoggedIn(uint client)
    {
        if (client == 0)
        {
            return false;
        }
        uint index = ToIndex(client);
        if (index >= MaxPlayers)
        {
            return false;
        }
        if (Slots[index].Client == 0)
        {
            return false;
        }
        return true;
    }

    public bool IsLoggedInShipOwner(uint client, uint ship)
    {
        if (IsLoggedIn(client))
        {
            if (this[client].Ship != ship)
            {
                return false;
            }
            return true;
        }
        return false;
    }

    public uint GetServerId()
    {
        return ServerId;
    }

    public string? GetServerSignature()
    {
        return ServerAccount.GetAccountNameSignatureString();
    }

    public string GetMessageOfTheDay()
    {
        return MessageOfTheDay;
    }

    private uint ToIndex(uint client)
    {
        return client - 1;
    }

    public PlayerData[]? Slots;
    public uint MaxPlayers;
    public uint ServerId;
    public bool CreateAccounts;
    public bool MultipleCharacters;
    public PlayerAccount ServerAccount = new();
    public string MessageOfTheDay = "";
    public global::System.Collections.Generic.Dictionary<string, Account?> AccountsByCharacterFile = new(global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance);
    public global::System.Collections.Generic.Dictionary<string, Account?> Accounts = new(global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance);

    public string ReadCharacterName(string? file)
    {
        byte[]? text = PlayerFiles.ReadSaveGame(file);
        if (text != null)
        {
            IniFileReader ini = new IniFileReader();
            ini.OpenMemory(text, (uint)text.Length);
            while (ini.ReadHeader())
            {
                if (!ini.IsHeader("Player"))
                {
                    continue;
                }
                int commentDepth = 0;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("/*"))
                    {
                        commentDepth++;
                    }
                    else if (ini.IsValue("*/"))
                    {
                        commentDepth--;
                    }
                    if (commentDepth <= 0 && ini.IsValue("name"))
                    {
                        return PlayerFiles.HexToText(ini.GetValueString());
                    }
                }
            }
        }
        return "";
    }

    public bool CreateRestartFile(string? directory)
    {
        string path = PlayerFiles.MakePath(directory, PlayerFiles.RestartName, PlayerFiles.FileExtension);

        using SaveGameWriter writer = new SaveGameWriter();
        if (!writer.Open(path))
        {
            GameLog.Warning($"Failed to open '{path}' for writing.");
            return false;
        }

        string file = global::System.IO.Path.Join(global::System.IO.Path.GetDirectoryName(global::System.Environment.ProcessPath), "NewPlayer.fl");
        byte[]? player = PlayerFiles.ReadSaveGame(file);
        if (player == null)
        {
            GameLog.Warning($"Failed to open '{file}' for reading.");
            writer.Close();
            PlayerFiles.DeleteFile(path);
            return false;
        }
        int playerEnd = global::System.Array.IndexOf(player, (byte)0);
        writer.WriteData(player, playerEnd >= 0 ? playerEnd : player.Length);

        file = PlayerFiles.MakePath(global::Liberty.Files.FileSystems.DataFolder.Files.GetFileName(), ServerModule.Current._initialWorld, null);
        byte[] world;
        try
        {
            world = PlayerFiles.TextModeBytes(global::System.IO.File.ReadAllBytes(file));
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            GameLog.Warning($"Failed to open '{file}' for reading.");
            writer.Close();
            PlayerFiles.DeleteFile(path);
            return false;
        }
        writer.WriteData(world, world.Length);
        writer.Close();
        return true;
    }

    public PlayerDatabase()
    {
        Slots = null;
        MaxPlayers = 0;
        ServerId = 0;
        CreateAccounts = false;
        MultipleCharacters = false;
    }

    public void Free()
    {
        if (Slots != null)
        {
            for (int characterIndex = Slots.Length - 1; characterIndex >= 0; characterIndex--)
            {
                Slots[characterIndex].Delete();
            }
        }
        Slots = null;
        MaxPlayers = 0;
    }

    public void Initialize(uint maxPlayers, bool createAccounts, bool multipleCharacters)
    {
        CreateAccounts = createAccounts;
        MultipleCharacters = multipleCharacters;
        MaxPlayers = maxPlayers;
        Slots = Arrays.New((int)maxPlayers, () => new PlayerData());

        string accountsPath = PlayerFiles.GetAccountsPath();
        if (!GameMode.IsMultiplayerServer())
        {
            return;
        }

        GamePaths.CreateDirectory(accountsPath);

        string file = PlayerFiles.MakePath(accountsPath, AccountsConfig, AccountsConfigExtension);
        for (;;)
        {
            byte[] read = new byte[2 * sizeof(uint) + 2 * AccountStringSize];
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
                uint magic = RandomUInt32();
                ServerId = RandomUInt32() ^ RandomUInt32();
                ServerAccount.GenerateAccount("SERVER");
                byte[] config = new byte[2 * sizeof(uint) + 2 * AccountStringSize];
                global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(config, magic);
                global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(global::System.MemoryExtensions.AsSpan(config, sizeof(uint)), ServerId);
                AccountStringBytes(ServerAccount.GetAccountNameString()).CopyTo(config, 2 * sizeof(uint));
                AccountStringBytes(ServerAccount.GetAccountNameSignatureString()).CopyTo(config, 2 * sizeof(uint) + AccountStringSize);
                try
                {
                    global::System.IO.File.WriteAllBytes(file, config);
                }
                catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
                {
                    GameLog.Error($"cannot create {file}");
                    break;
                }
                continue;
            }

            ServerId = global::System.BitConverter.ToUInt32(read, sizeof(uint));
            ServerAccount.LoadAccountFromStrings(AccountString(global::System.MemoryExtensions.AsSpan(read, 2 * sizeof(uint), AccountStringSize)),
                AccountString(global::System.MemoryExtensions.AsSpan(read, 2 * sizeof(uint) + AccountStringSize, AccountStringSize)));
            if (ServerAccount.VerifyAccount())
            {
                break;
            }
            PlayerFiles.DeleteFile(file);
        }

        GameRandom.Seed(unchecked((int)global::System.Environment.TickCount64));

        foreach (string folder in PlayerFiles.ListFolder(accountsPath, "*", null, ListKind.Folders))
        {
            string directory = PlayerFiles.MakePath(accountsPath, folder, null);

            Account account = new Account();
            account.InitializeFromFolder(directory);
            Accounts[account.Name] = account;

            foreach (string listed in PlayerFiles.ListFolder(directory, "*", PlayerFiles.FileExtension, ListKind.All))
            {
                string characterFile = PlayerFiles.AsciiLower(listed);
                AccountsByCharacterFile[characterFile] = account;

                string name = ReadCharacterName(PlayerFiles.MakePath(directory, characterFile, null));
                if (name.Length != 0)
                {
                    account.Characters.Add(name);
                }
            }
        }

        LoadCheatMessage();
    }

    public void BuildLocalUserDirectory()
    {
        if (GameMode.IsMultiplayerServer())
        {
            GamePaths.CreateDirectory(PlayerFiles.GetAccountsPath());
        }
    }

    public string MakeLocalUserPath(string fileName)
    {
        return PlayerFiles.GetAccountsPath() + "\\" + fileName;
    }

    public bool CreateAccount(ref string name)
    {
        string directory = PlayerFiles.GetAccountPath(name);
        if (global::System.IO.Path.Exists(directory))
        {
            return false;
        }
        GamePaths.CreateDirectory(directory);
        if (!global::System.IO.Path.Exists(directory))
        {
            return false;
        }

        try
        {
            global::System.IO.File.WriteAllBytes(PlayerFiles.MakePath(directory, "name", null),
                global::Liberty.Game.Text.ToUtf16(PlayerFiles.Scramble(name, PlayerFiles.NameKey)));
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            DeleteAccount(ref name);
            return false;
        }

        if (!GameMode.IsSinglePlayer())
        {
            ServerReport.Log($"Create account {name} \"{directory}\"\n");
        }

        Account created = new Account();
        created.InitializeFromFolder(directory);
        Accounts[created.Name] = created;
        return true;
    }

    public void DeleteAccount(ref string name)
    {
        Account? account = FindAccountFromName(ref name);
        if (account != null)
        {
            account.ForceLogout();
        }

        string directory = PlayerFiles.GetAccountPath(name);
        foreach (string entry in PlayerFiles.ListFolder(directory, "*", null, ListKind.Files))
        {
            PlayerFiles.DeleteFile(PlayerFiles.MakePath(directory, entry, null));
        }
        try
        {
            global::System.IO.Directory.Delete(directory, recursive: false);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
        }

        if (!GameMode.IsSinglePlayer())
        {
            ServerReport.Log($"Delete account {name} \"{directory}\"\n");
        }

        if (account != null)
        {
            foreach (string character in account.Characters)
            {
                AccountsByCharacterFile.Remove(PlayerFiles.GetCharacterFile("", character));
            }
            Accounts.Remove(name);
            account.Delete();
        }
    }

    public Account? FindAccountFromName(ref string name)
    {
        return Accounts.GetValueOrDefault(name);
    }

    public Account? FindAccountFromCharacterId(ref string fileName)
    {
        return AccountsByCharacterFile.GetValueOrDefault(fileName);
    }

    public void DeleteCharacterFromId(ref string fileName)
    {
        Account? account = FindAccountFromCharacterId(ref fileName);
        if (account != null)
        {
            account.DeleteCharacterFromId(ref fileName);
        }
        AccountsByCharacterFile.Remove(fileName);
    }

    public byte Login(LoginRequest request, uint client)
    {
        for (PlayerData? player = NextActivePlayer(null); player != null; player = NextActivePlayer(player))
        {
            if (!MultipleCharacters && global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(player.AccountName, request.Account))
            {
                return LoginInUse;
            }
        }
        return LoadUserData(request, client);
    }

    public PlayerData? NextActivePlayer(PlayerData? player)
    {
        int next = player == null ? 0 : global::System.Array.IndexOf(Slots!, player) + 1;
        while (Slots != null && next < Slots.Length)
        {
            if (Slots[next].Client != 0)
            {
                return Slots[next];
            }
            next++;
        }
        return null;
    }

    private byte LoadUserData(LoginRequest request, uint client)
    {
        string directory = PlayerFiles.GetAccountPath(request.Account);

        if (!global::System.IO.Path.Exists(directory))
        {
            if (!request.NewAccount || !CreateRequestedAccount(request))
            {
                return LoginRejected;
            }
        }

        if (!GameMode.IsSinglePlayer())
        {
            string? name = PlayerFiles.ReadAccountNameFile(PlayerFiles.MakePath(directory, "name", null));
            if (name != request.Account)
            {
                return LoginRejected;
            }
        }

        return Slots[ToIndex(client)].Load(directory, request, client);
    }

    private bool CreateRequestedAccount(LoginRequest request)
    {
        string directory = PlayerFiles.GetAccountPath(request.Account);

        if (GameMode.IsSinglePlayer())
        {
            if (!global::System.IO.Path.Exists(directory))
            {
                GamePaths.CreateDirectory(directory);
            }
            return CreateRestartFile(directory);
        }

        if (CreateAccounts)
        {
            string name = request.Account;
            return CreateAccount(ref name);
        }
        return false;
    }

    public bool CreateNewCharacter(NewCharacterRequest request, uint client)
    {
        string name = request.Name;
        string id = PlayerFiles.GetCharacterFile("", name);
        if (FindAccountFromCharacterId(ref id) != null)
        {
            return false;
        }

        PlayerData player = Slots[ToIndex(client)];
        Account? account = player.Account;

        if (account != null && (uint)account.Characters.Count >= MaxCharacters)
        {
            return true;
        }

        if (!player.CreateCharacter(request))
        {
            return false;
        }
        if (account != null)
        {
            account.Characters.Add(name);
            AccountsByCharacterFile[id] = account;
        }
        return true;
    }

    public void Cleanup(uint client)
    {
        PlayerData player = this[client];

        ServerSpace.RemoveClient(client);
        BaseDatabase.RemoveClientFromBase(client);

        if ((player.System & ServerSpace.IdMask) != 0)
        {
            SystemExitMessage message = new() { System = player.System, ToSystem = 0, Client = client };
            Controllers.SendToAll((int)ControllerMessage.SystemExit, message);
        }

        if (player.TradeOffer != null)
        {
            ServerModule.Current.Server.TerminateTrade(client, TradeResult.Ended);
        }
    }

    public void Logout(uint client)
    {
        PlayerData player = Slots[ToIndex(client)];

        if (!GameMode.IsSinglePlayer())
        {
            player.Save();
        }
        Cleanup(client);

        uint id = client;
        Controllers.SendToAll((int)ControllerMessage.Logout, id);

        if (player.Group != null)
        {
            player.Group.HandleClientLogout(client);
        }

        if (player.HasCharacter())
        {
            for (uint other = 1; other <= MaxPlayers; other++)
            {
                if (other != client && IsLoggedIn(other))
                {
                    ServerModule.Current._client.PlayerIsLeavingServer(other, client);
                }
            }
        }

        string accountName = player.AccountName;
        Account? account = FindAccountFromName(ref accountName);
        if (account != null && !GameMode.IsSinglePlayer())
        {
            ServerReport.Log($"Logout on account {accountName} (\"{account.Id}\")\n");
        }

        player.Clear();
    }

    public void LogoutAll()
    {
        PlayerData? player;
        while ((player = NextActivePlayer(null)) != null)
        {
            Logout(player.Client);
        }
    }

    public string? GetActiveCharacterName(uint client)
    {
        if (IsLoggedIn(client))
        {
            PlayerData player = this[client];
            if (player.HasCharacter())
            {
                return player.GetCharacterName();
            }
        }
        return null;
    }

    public void SetMessageOfTheDay(ref string text)
    {
        MessageOfTheDay = text;
        for (uint client = 1; client <= MaxPlayers; client++)
        {
            if (IsLoggedIn(client))
            {
                ServerModule.Current._client.SendMessageOfTheDay(client, text);
            }
        }
    }

    public uint GetGroupId(uint client)
    {
        if (IsLoggedIn(client))
        {
            PlayerGroup? group = this[client].Group;
            if (group != null)
            {
                return group.GetId();
            }
        }
        return 0;
    }

    public void SendGroupId(uint client, uint group)
    {
        for (uint recipient = 1; recipient <= MaxPlayers; recipient++)
        {
            if (IsLoggedIn(recipient))
            {
                ServerModule.Current._client.SendPlayerGroup(recipient, client, group);
            }
        }
    }

    public void SendSystemId(uint client, uint system)
    {
        for (uint recipient = 1; recipient <= MaxPlayers; recipient++)
        {
            if (IsLoggedIn(recipient))
            {
                ServerModule.Current._client.SendPlayerSystem(recipient, client, system);
            }
        }
    }

    public static void LoadCheatMessage()
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        string path = global::System.IO.Path.Join(global::System.IO.Path.GetDirectoryName(global::System.Environment.ProcessPath), "CheatMessage.txt");

        byte[] bytes;
        try
        {
            bytes = global::System.IO.File.ReadAllBytes(path);
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            return;
        }
        string text = global::Liberty.Game.Text.FromUtf16(bytes);
        if (text.Length != 0)
        {
            ServerModule.Current._cheatMessage = FixedField.Text(text, CheatMessageMaxLength);
        }
    }

    internal const int CheatMessageMaxLength = 79;

    public const uint MaxCharacters = 5;

    public const int LoginBanned = 0;

    public const int LoginInUse = 1;

    public const int LoginRejected = 2;

    public const int LoginOk = 3;

    public const int LoginNoFolder = 6;

    public const int LoginLocked = 7;

    internal const string AccountsConfig = "accounts";

    internal const string AccountsConfigExtension = "cfg";

    internal const int AccountStringSize = 36;

    internal static uint RandomUInt32()
    {
        uint high = (uint)GameRandom.Next(1 << 16) << 16;
        return high | (uint)GameRandom.Next(1 << 16);
    }

    internal static byte[] AccountStringBytes(string? text)
    {
        byte[] bytes = new byte[AccountStringSize];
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
