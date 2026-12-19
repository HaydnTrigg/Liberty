using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using Liberty.Files;
using Liberty.Files.Text;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Server.Players;

public class PlayerDatabase
{
    public PlayerData this[ClientId client]
    {
        get
        {
            return Slots[client.Slot];
        }
    }

    public bool IsLoggedIn(ClientId client)
    {
        if (client == ClientId.None)
        {
            return false;
        }
        uint index = client.Slot;
        if (index >= MaxPlayers)
        {
            return false;
        }
        if (Slots[index].Client == ClientId.None)
        {
            return false;
        }
        return true;
    }

    public bool IsLoggedInShipOwner(ClientId client, ObjectId ship)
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

    public IEnumerable<ClientId> ClientIds
    {
        get
        {
            for (uint slot = 0; slot < MaxPlayers; slot++)
            {
                yield return ClientId.FromSlot(slot);
            }
        }
    }

    public PlayerData[] Slots = [];
    public uint MaxPlayers;
    public uint ServerId;
    public bool CreateAccounts;
    public bool MultipleCharacters;
    public PlayerAccount ServerAccount = new();
    public string MessageOfTheDay = "";
    public Dictionary<string, Account> AccountsByCharacterFile = new(AsciiLowerCaseComparer.Instance);
    public Dictionary<string, Account> Accounts = new(AsciiLowerCaseComparer.Instance);

    public string ReadCharacterName(string file)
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

        using SaveGameWriter? writer = SaveGameWriter.Open(path);
        if (writer == null)
        {
            Log.Warning($"Failed to open '{path}' for writing.");
            return false;
        }

        string file = Path.Join(Path.GetDirectoryName(Environment.ProcessPath), "NewPlayer.fl");
        byte[]? player = PlayerFiles.ReadSaveGame(file);
        if (player == null)
        {
            Log.Warning($"Failed to open '{file}' for reading.");
            writer.Close();
            PlayerFiles.DeleteFile(path);
            return false;
        }
        int playerEnd = Array.IndexOf(player, (byte)0);
        writer.WriteData(player, playerEnd >= 0 ? playerEnd : player.Length);

        file = PlayerFiles.MakePath(DataFolder.Root, ServerModule.Current._initialWorld, null);
        byte[] world;
        try
        {
            world = PlayerFiles.TextModeBytes(File.ReadAllBytes(file));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warning($"Failed to open '{file}' for reading.");
            writer.Close();
            PlayerFiles.DeleteFile(path);
            return false;
        }
        writer.WriteData(world, world.Length);
        writer.Close();
        return true;
    }

    public void Free()
    {
        for (int characterIndex = Slots.Length - 1; characterIndex >= 0; characterIndex--)
        {
            Slots[characterIndex].Delete();
        }
        Slots = [];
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
                using FileStream config = new(file, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite);
                config.ReadAtLeast(read, read.Length, throwOnEndOfStream: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                opened = false;
            }

            if (!opened)
            {
                GameRandom.Seed(unchecked((int)Environment.TickCount64 ^ Environment.ProcessId));
                uint magic = RandomUInt32();
                ServerId = RandomUInt32() ^ RandomUInt32();
                ServerAccount.GenerateAccount("SERVER");
                byte[] config = new byte[2 * sizeof(uint) + 2 * AccountStringSize];
                BinaryPrimitives.WriteUInt32LittleEndian(config, magic);
                BinaryPrimitives.WriteUInt32LittleEndian(MemoryExtensions.AsSpan(config, sizeof(uint)), ServerId);
                AccountStringBytes(ServerAccount.GetAccountNameString()).CopyTo(config, 2 * sizeof(uint));
                AccountStringBytes(ServerAccount.GetAccountNameSignatureString()).CopyTo(config, 2 * sizeof(uint) + AccountStringSize);
                try
                {
                    File.WriteAllBytes(file, config);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Log.Error($"cannot create {file}");
                    break;
                }
                continue;
            }

            ServerId = BitConverter.ToUInt32(read, sizeof(uint));
            ServerAccount.LoadAccountFromStrings(AccountString(MemoryExtensions.AsSpan(read, 2 * sizeof(uint), AccountStringSize)),
                AccountString(MemoryExtensions.AsSpan(read, 2 * sizeof(uint) + AccountStringSize, AccountStringSize)));
            if (ServerAccount.VerifyAccount())
            {
                break;
            }
            PlayerFiles.DeleteFile(file);
        }

        GameRandom.Seed(unchecked((int)Environment.TickCount64));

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
        if (Path.Exists(directory))
        {
            return false;
        }
        GamePaths.CreateDirectory(directory);
        if (!Path.Exists(directory))
        {
            return false;
        }

        try
        {
            File.WriteAllBytes(PlayerFiles.MakePath(directory, "name", null),
                Text.ToUtf16(PlayerFiles.Scramble(name, PlayerFiles.NameKey)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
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
            Directory.Delete(directory, recursive: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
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

    public LoginResponseCode Login(LoginRequest request, ClientId client)
    {
        for (PlayerData? player = NextActivePlayer(null); player != null; player = NextActivePlayer(player))
        {
            if (!MultipleCharacters && AsciiLowerCaseComparer.Instance.Equals(player.AccountName, request.Account))
            {
                return LoginResponseCode.InUse;
            }
        }
        return LoadUserData(request, client);
    }

    public int ActiveCount => Slots.Count(player => player.Client != ClientId.None);

    public PlayerData? NextActivePlayer(PlayerData? player)
    {
        int next = player == null ? 0 : Array.IndexOf(Slots, player) + 1;
        while (next < Slots.Length)
        {
            if (Slots[next].Client != ClientId.None)
            {
                return Slots[next];
            }
            next++;
        }
        return null;
    }

    private LoginResponseCode LoadUserData(LoginRequest request, ClientId client)
    {
        string directory = PlayerFiles.GetAccountPath(request.Account);

        if (!Path.Exists(directory))
        {
            if (!request.NewAccount || !CreateRequestedAccount(request))
            {
                return LoginResponseCode.NoPlayer;
            }
        }

        if (!GameMode.IsSinglePlayer())
        {
            string? name = PlayerFiles.ReadAccountNameFile(PlayerFiles.MakePath(directory, "name", null));
            if (name != request.Account)
            {
                return LoginResponseCode.NoPlayer;
            }
        }

        return Slots[client.Slot].Load(directory, request, client);
    }

    private bool CreateRequestedAccount(LoginRequest request)
    {
        string directory = PlayerFiles.GetAccountPath(request.Account);

        if (GameMode.IsSinglePlayer())
        {
            if (!Path.Exists(directory))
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

    public bool CreateNewCharacter(NewCharacterRequest request, ClientId client)
    {
        string name = request.Name;
        string id = PlayerFiles.GetCharacterFile("", name);
        if (FindAccountFromCharacterId(ref id) != null)
        {
            return false;
        }

        PlayerData player = Slots[client.Slot];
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

    public void Cleanup(ClientId client)
    {
        PlayerData player = this[client];

        ServerSpace.RemoveClient(client);
        BaseDatabase.RemoveClientFromBase(client);

        if (player.System.IsValid)
        {
            SystemExitMessage message = new() { System = player.System, ToSystem = SystemId.None, Client = client };
            Controllers.SendToAll(message);
        }

        if (player.TradeOffer != null)
        {
            ServerModule.Current.Server.TerminateTrade(client, TradeResult.Ended);
        }
    }

    public void Logout(ClientId client)
    {
        PlayerData player = Slots[client.Slot];

        if (!GameMode.IsSinglePlayer())
        {
            player.Save();
        }
        Cleanup(client);

        Controllers.SendToAll(new LogoutMessage { Client = client });

        if (player.Group != null)
        {
            player.Group.HandleClientLogout(client);
        }

        if (player.HasCharacter())
        {
            foreach (ClientId other in ClientIds)
            {
                if (other != client && IsLoggedIn(other))
                {
                    ServerModule.Current.Client.PlayerIsLeavingServer(other, client);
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

    public string? GetActiveCharacterName(ClientId client)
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
        foreach (ClientId client in ClientIds)
        {
            if (IsLoggedIn(client))
            {
                ServerModule.Current.Client.SendMessageOfTheDay(client, text);
            }
        }
    }

    public uint GetGroupId(ClientId client)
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

    public void SendGroupId(ClientId client, uint group)
    {
        foreach (ClientId recipient in ClientIds)
        {
            if (IsLoggedIn(recipient))
            {
                ServerModule.Current.Client.SendPlayerGroup(recipient, client, group);
            }
        }
    }

    public void SendSystemId(ClientId client, SystemId system)
    {
        foreach (ClientId recipient in ClientIds)
        {
            if (IsLoggedIn(recipient))
            {
                ServerModule.Current.Client.SendPlayerSystem(recipient, client, system);
            }
        }
    }

    public static void LoadCheatMessage()
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        string path = Path.Join(Path.GetDirectoryName(Environment.ProcessPath), "CheatMessage.txt");

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }
        string text = Text.FromUtf16(bytes);
        if (text.Length != 0)
        {
            ServerModule.Current._cheatMessage = FixedField.Text(text, CheatMessageMaxLength);
        }
    }

    internal const int CheatMessageMaxLength = 79;

    public const uint MaxCharacters = 5;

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
        byte[] ansi = Encoding.Latin1.GetBytes(text ?? "");
        Array.Copy(ansi, bytes, Math.Min(ansi.Length, bytes.Length));
        return bytes;
    }

    internal static string AccountString(ReadOnlySpan<byte> bytes)
    {
        int end = MemoryExtensions.IndexOf(bytes, (byte)0);
        return Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
    }
}
