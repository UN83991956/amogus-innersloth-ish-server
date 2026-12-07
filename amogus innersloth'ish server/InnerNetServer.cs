using Hazel;
using Hazel.Udp;
using Impostor.Api.Innersloth;
using Impostor.Api.Net;
using Impostor.Api.Net.Inner;
using Microsoft.AspNetCore.Http;
using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;
using static InnerNetServer;
public class InnerNetServer
{
    public InnerNetServer()
    {
        Start();
    }
    public class Player : IDisposable
    {
        public Player(Connection connection, string plrName, string friendCode = "")
        {
            this.ClientId = ++InnerNetServer.ClientIdCount;
            this.connection = connection;
            this.PlayerName = plrName;
            this.FriendCode = friendCode;
        }
        public void Dispose()
        {
            connection.Dispose();
            currentGame = null;
            InnerNetServer.Instance.allClients.Remove(this);
            GC.SuppressFinalize(this);
        }
        public uint MessagesPerMinute = 0;
        public uint ReportsPerMinute = 0;
        public int ClientId;
        public bool InScene = false;
        public PlayerControl Character;
        public string PlayerName;
        public string FriendCode;
        public PlatformSpecificData PSD;
        public Game currentGame;
        public Connection connection;
        public LimboStates limboState = LimboStates.PreSpawn;
        public PlayerProgress PlayerProgress;
    }
    public class Game : IDisposable
    {
        public Timer expireTimer = null!;
        public Timer finalExpireTimer = null!;
        public bool IsPublic = false;
        DateTime createdTime = DateTime.Now;
        public DateTime StartedTime;
        public int Age
        {
            get
            {
                return (int)(DateTime.Now - createdTime).TotalSeconds;
            }
        }
        public Game(int gameId)
        {
            GameId = gameId;
        }
        public void Broadcast(MessageWriter writer, Player source = null)
        {
            foreach (var player in Clients)
            {
                if (source == player) continue;
                InnerNetServer.Instance.SendTo(writer, player);
            }
        }
        public void OnPlayerLeft(Player player, DisconnectReason reason)
        {
            if (!Clients.Contains(player)) return;
            var npi = AllPlayers.FirstOrDefault(x => x.ClientId == player.ClientId);
            if (npi != null)
            {
                npi.Disconnected = true;
                AllPlayers.Remove(npi);
            }
            Clients.Remove(player);
            if (Host == player)
            {
                Host = null;
            }
            var clients = Clients;
            lock (clients)
            {
                if (Host == null)
                {
                    if (Clients.Count > 0)
                    {
                        Host = Clients.OrderBy(x => npi.PlayerId).ToList()[0];
                        Console.WriteLine($"new host {Host.PlayerName}");
                    }
                    else
                    {
                        Console.WriteLine("not enough players :( disposing");
                        Dispose();
                        return;
                    }
                }
            }
            var w = MessageWriter.Get(SendOption.Reliable);
            w.StartMessage(4);
            w.Write(GameId);
            w.Write(player.ClientId);
            w.Write(Host.ClientId);
            w.Write((int)reason);
            w.EndMessage();
            if (npi != null)
            {
                w.StartMessage(5);
                w.Write(GameId);
                w.StartMessage(5);
                w.WritePacked(npi.NetId);
                w.EndMessage();
                w.EndMessage();
            }
            Broadcast(w);
            w.Recycle();

        }
        public void OnPlayerJoin(Player player)
        {
            if (ipBans.Contains(player.connection.EndPoint.Address.ToString()))
            {
                InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.Banned);
                return;
            }
            if (gameState == GameStates.Started)
            {
                InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.GameStarted);
                return;
            }
            if (GameOptions.MaxPlayers == Clients.Count)
            {
                InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.GameFull);
                return;
            }
            if (expireTimer == null)
            {
                expireTimer = new Timer((_) =>
                {
                    var obj = allObjects.FirstOrDefault(x => x as LobbyBehaviour != null) as LobbyBehaviour;
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(5);
                    w.Write(GameId);
                    w.StartMessage(2);
                    w.WritePacked(obj.NetId);
                    w.Write((byte)RpcCalls.LobbyTimeExpiring);
                    w.WritePacked(60);
                    w.Write(false);
                    w.EndMessage();
                    w.EndMessage();
                    Broadcast(w);
                    w.Recycle();
                    Console.WriteLine("creating final lobby expire timer");
                    finalExpireTimer = new Timer((_) =>
                    {
                        foreach (var player in Clients.ToList())
                        {
                            InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.LobbyInactivity);
                        }
                    }, null, 61000, -1);

                }, null, 60000 * 9, -1);
            }
            Console.WriteLine($"player {player.PlayerName} joining {GameCodeParser.IntToGameName(GameId)}");
            player.currentGame = this;
            player.InScene = false;
            Clients.Add(player);
            player.limboState = LimboStates.PreSpawn;
            if (Host == null)
            {
                Host = player;
            }
            var w = MessageWriter.Get(SendOption.Reliable);
            w.StartMessage(1);
            w.Write(GameId);
            w.Write(player.ClientId);
            w.Write(Host.ClientId);
            w.Write(player.PlayerName);
            player.PSD.Serialize(w);
            w.WritePacked(420U);
            w.Write("idk");
            w.Write(player.FriendCode);
            w.EndMessage();

            Broadcast(w);

            w.Recycle();
            player.limboState = LimboStates.NotLimbo;
            if (gameState == GameStates.Ended)
            {
                if (player != Host)
                {
                    player.limboState = LimboStates.WaitingForHost;
                    w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(12);
                    w.Write(GameId);
                    w.Write(player.ClientId);
                    w.EndMessage();
                    InnerNetServer.Instance.SendTo(w, player);
                    w.Recycle();
                    return;
                }
                else
                {
                    gameState = GameStates.NotStarted;
                    foreach (var plr in Clients)
                    {
                        w = MessageWriter.Get(SendOption.Reliable);
                        w.StartMessage(7);
                        w.Write(GameId);
                        w.Write(plr.ClientId);
                        w.Write(Host.ClientId);
                        w.WritePacked(Clients.Count - 1);
                        foreach (var plr2 in Clients)
                        {
                            w.WritePacked(plr2.ClientId);
                            w.Write(plr2.PlayerName);
                            plr2.PSD.Serialize(w);
                            w.WritePacked(420U);
                            w.Write("");
                            w.Write(plr2.FriendCode);
                        }
                        w.EndMessage();
                        InnerNetServer.Instance.SendTo(w, plr);
                        w.Recycle();
                    }
                    return;
                }
            }
            w = MessageWriter.Get(SendOption.Reliable);
            w.StartMessage(7);
            w.Write(GameId);
            w.Write(player.ClientId);
            w.Write(Host.ClientId);
            w.WritePacked(Clients.Count - 1);
            foreach (var plr in Clients)
            {
                w.WritePacked(plr.ClientId);
                w.Write(plr.PlayerName);
                plr.PSD.Serialize(w);
                w.WritePacked(plr.PlayerProgress.Level);
                w.Write("");
                w.Write(plr.FriendCode);
            }
            w.EndMessage();
            InnerNetServer.Instance.SendTo(w, player);
            w.Recycle();
        }
        public void OnGameEnd(MessageReader reader)
        {
            var clients = Clients;
            lock (clients)
            {
                foreach (var player in Clients)
                {
                    var playerProgress = player.PlayerProgress;

                    var oldXp = playerProgress.XP;
                    var grantedXp = (int)(1 + Math.Clamp((DateTime.Now - StartedTime).TotalSeconds / 10, 1, 150) + playerProgress.AttemptKillsInGame / 2);
                    var oldLevel = playerProgress.Level;
                    var newXp = oldXp + grantedXp;
                    var newLevel = (int)(oldLevel + (newXp / playerProgress.RequiredXpToLevelUp));
                    var maxLevel = 100;
                    var pod = "";
                    var requiredXpToLevelUp = playerProgress.RequiredXpToLevelUp;
                    var levelledUp = oldLevel != newLevel;
                    playerProgress.XP = newXp;
                    playerProgress.Level = newLevel;
                    if (levelledUp)
                    {
                        playerProgress.XP -= requiredXpToLevelUp;
                    }
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(8);
                    w.Write(GameId);
                    w.Write(reader.ReadByte());
                    w.Write(reader.ReadBoolean());
                    w.StartMessage(1);
                    w.Write(oldXp);
                    w.Write(grantedXp);
                    w.Write(requiredXpToLevelUp);
                    w.Write(0);
                    w.Write(oldLevel - 1);
                    w.Write(newLevel - 1);
                    w.Write(maxLevel - 1);
                    w.Write(pod);
                    w.Write(0);
                    w.Write(69);
                    w.Write(0);
                    w.Write(69);
                    w.Write(levelledUp);
                    if (levelledUp)
                    {
                        w.Write(new Random().Next(0, 2) == 1 ? 420.69f : -420.69f);
                        w.Write(new Random().Next(0, 2) == 1 ? 420.69f : -420.69f);
                        w.Write(playerProgress.RequiredXpToLevelUp);
                    }
                    w.EndMessage();
                    w.EndMessage();
                    InnerNetServer.Instance.SendTo(w, player);
                    w.Recycle();
                }
            }
            gameState = GameStates.Ended;
            allObjects.Clear();
            AllPlayers.Clear();
            Clients.Clear();
        }
        public void SendInitialData(Player player)
        {
            var w = MessageWriter.Get(SendOption.Reliable);
            w.StartMessage(6);
            w.Write(GameId);
            w.WritePacked(player.ClientId);
            foreach (var npi in AllPlayers)
            {
                w.StartMessage(4);
                w.WritePacked(npi.SpawnId);
                w.WritePacked(-4);
                w.Write((byte)0);
                w.WritePacked(1);

                w.WritePacked(npi.NetId);
                w.StartMessage(1);
                npi.Serialize(w, true);
                w.EndMessage();

                w.EndMessage();
            }
            w.EndMessage();
            InnerNetServer.Instance.SendTo(w, player);
            w.Recycle();
        }
        public void AddPlayer(Player player)
        {
            var npi = new NetworkedPlayerInfo();
            npi.ClientId = player.ClientId;
            npi.PlayerId = NextPlayerId;
            npi.FriendCode = player.FriendCode;
            npi.NetId = ++PlayerInfoNetIdCnt;
            var playerName = player.PlayerName;
            bool flag = AllPlayers.Any((NetworkedPlayerInfo i) => i.PlayerId != npi.PlayerId && i.PlayerName.Equals(playerName, StringComparison.OrdinalIgnoreCase));
            if (flag)
            {
                for (int k = 1; k < 100; k++)
                {
                    string text = playerName + " " + k.ToString();
                    flag = false;
                    for (int j = 0; j < AllPlayers.Count; j++)
                    {
                        if (AllPlayers[j].PlayerId != npi.PlayerId && AllPlayers[j].PlayerName.Equals(text, StringComparison.OrdinalIgnoreCase))
                        {
                            flag = true;
                            break;
                        }
                    }
                    if (!flag)
                    {
                        playerName = text;
                        break;
                    }
                }
            }
            npi.PlayerName = playerName;
            var w = MessageWriter.Get(SendOption.Reliable);
            w.StartMessage(5);
            w.Write(GameId);

            w.StartMessage(4);
            w.WritePacked(npi.SpawnId);
            w.WritePacked(-4);
            w.Write((byte)0);
            w.WritePacked(1);

            w.WritePacked(npi.NetId);
            w.StartMessage(1);
            npi.Serialize(w, true);
            w.EndMessage();

            w.EndMessage();

            w.EndMessage();
            Broadcast(w);
            w.Recycle();
            allObjects.Add(npi);
            AllPlayers.Add(npi);
        }
        bool RpcAntiCheatCheck(Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, InnerNetObject netObj, Player sendTarget, out bool shouldWrite)
        {
            shouldWrite = true;
            var reader = MessageReader.Get(innerReader);
            var rpcCall = (RpcCalls)callId;
            var isOwner = netObj.OwnerId == source.ClientId;
            var isHost = Host == source;
            if (sendOption == SendOption.None && rpcCall != RpcCalls.PlayAnimation) return true;
            if (netObj as PlayerControl != null)
            {
                var obj = netObj as PlayerControl;
                //non host
                if (rpcCall == RpcCalls.PlayAnimation)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                    try
                    {
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.CompleteTask)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                    try
                    {
                        reader.ReadPackedUInt32();
                    }
                    catch
                    {
                        return true;
                    }
                }

                if (rpcCall == RpcCalls.Exiled)
                {
                    return true;
                }
                if (rpcCall == RpcCalls.CheckName)
                {
                    if (!isOwner) return true;
                    if (parentTag == 5) return true;
                    try
                    {
                        var name = reader.ReadString();
                        if (name != source.PlayerName) return true;
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.CheckColor)
                {
                    if (!isOwner) return true;
                    if (parentTag == 5) return true;
                    var colorId = reader.ReadByte();
                    if (colorId < 0 || colorId > 17) return true;
                }
                if (rpcCall == RpcCalls.ReportDeadBody)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                    var deadPlayerId = reader.ReadByte();
                    var deadData = AllPlayers.FirstOrDefault(x => x.ClientId == source.ClientId)!;
                    if (deadData != null)
                    {
                        if (!deadData.IsDead) return true;
                    }
                }
                if (rpcCall == RpcCalls.SendChat)
                {
                    if (!isOwner) return true;
                    try
                    {
                        var msg = reader.ReadString();
                        if (msg.Length >= 120) return true;
                        if (msg.Contains("[") || msg.Contains("]") || msg.Contains("<") || msg.Contains(">")) return true;
                    }
                    catch (Exception ex)
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.SetScanner)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                    try
                    {
                        reader.ReadBoolean();
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.SendQuickChat)
                {
                    if (!isOwner) return true;
                }
                if (rpcCall == RpcCalls.SetLevel)
                {
                    if (!isOwner) return true;
                }
                if (rpcCall == RpcCalls.SetHatStr)
                {
                    if (!isOwner) return true;
                    try
                    {
                        reader.ReadString();
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.SetSkinStr)
                {
                    if (!isOwner) return true;
                    try
                    {
                        reader.ReadString();
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.SetPetStr)
                {
                    if (!isOwner) return true;
                    try
                    {
                        reader.ReadString();
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.SetVisorStr)
                {
                    if (!isOwner) return true;
                    try
                    {
                        reader.ReadString();
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.SetNamePlateStr)
                {
                    if (!isOwner) return true;
                    try
                    {
                        reader.ReadString();
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.CheckMurder)
                {
                    if (!isOwner) return true;
                    if (reader.Position == reader.Length) return true;
                    if (gameState != GameStates.Started) return true;
                    shouldWrite = false;
                    var targetId = reader.ReadPackedUInt32();
                    var target = (allObjects.FirstOrDefault(x => x.NetId == targetId) as PlayerControl)!;
                    var murderResult = MurderResultFlags.Succeeded;
                    if (!obj.Data.IsImpostor || obj.Data.IsDead || target.Data.IsDead)
                        murderResult = MurderResultFlags.FailedError;
                    if (target.IsProtected)
                        murderResult = MurderResultFlags.FailedProtected;
                    if (murderResult == MurderResultFlags.Succeeded || murderResult == MurderResultFlags.FailedProtected)
                        source.PlayerProgress.AttemptKillsInGame++;
                    if (murderResult == MurderResultFlags.Succeeded)
                    {
                        target.Data.IsDead = true;
                        if (GameOptions.GameMode == GameModes.Normal || GameOptions.GameMode == GameModes.NormalFools)
                        {
                            var gameOptions = (GameOptions as NormalGameOptionsV12)!;
                            obj.SetKillCooldown(gameOptions.KillCooldown);
                        }
                        if (GameOptions.GameMode == GameModes.HideNSeek || GameOptions.GameMode == GameModes.SeekFools)
                        {
                            var gameOptions = GameOptions as HideNSeekGameOptionsV12;
                            obj.SetKillCooldown(1f);
                        }
                    }
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(5);
                    w.Write(GameId);
                    w.StartMessage(2);
                    w.WritePacked(obj.NetId);
                    w.Write((byte)RpcCalls.MurderPlayer);
                    w.WritePacked(targetId);
                    w.Write((byte)murderResult);
                    w.EndMessage();
                    w.EndMessage();
                    Broadcast(w);
                    w.Recycle();
                }
                if (rpcCall == RpcCalls.CheckProtect)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                }
                if (rpcCall == RpcCalls.CheckShapeshift)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                }

                if (rpcCall == RpcCalls.CheckZipline)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                    try
                    {
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.CheckSpore)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                    if (GameOptions.MapId != (byte)MapTypes.Fungle) return true;
                    try
                    {
                        reader.ReadPackedInt32();
                    }
                    catch
                    {
                        return true;
                    }
                }
                //host only

                if (rpcCall == RpcCalls.SyncSettings)
                {
                    if (!isHost) return true;
                    var gameOptions = GameOptionsFactory.FromNetworkMessageWithSize(reader);
                    if (gameOptions.GameMode == GameModes.HideNSeek || gameOptions.GameMode == GameModes.SeekFools)
                    {
                        var hnsOptions = (gameOptions as HideNSeekGameOptionsV12)!;
                        if (hnsOptions.PlayerSpeedMod <= 0) return true;
                    }
                    if (gameOptions.GameMode == GameModes.Normal || gameOptions.GameMode == GameModes.NormalFools)
                    {
                        var normalOptions = (gameOptions as NormalGameOptionsV12)!;
                        if (normalOptions.PlayerSpeedMod <= 0) return true;
                    }
                    GameOptions = gameOptions;
                }
                if (rpcCall == RpcCalls.SetInfected)
                {
                    if (!isHost) return true;
                }
                if (rpcCall == RpcCalls.SetName)
                {
                    if (!isHost) return true;
                    if (reader.Position == reader.Length) return true;
                    shouldWrite = false;
                    var npi = AllPlayers.FirstOrDefault(x => x.ClientId == obj.OwnerId)!;
                    npi.DefaultOutfit.PlayerName = npi.PlayerName;
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(5);
                    w.Write(GameId);
                    w.StartMessage(2);
                    w.WritePacked(obj.NetId);
                    w.Write((byte)RpcCalls.SetName);
                    w.Write(0);
                    w.Write(npi.PlayerName);
                    w.EndMessage();
                    w.EndMessage();
                    Broadcast(w);
                    w.Recycle();
                }
                if (rpcCall == RpcCalls.SetColor)
                {
                    if (!isHost) return true;
                    reader.ReadUInt32();
                    var colorId = reader.ReadByte();
                }
                if (rpcCall == RpcCalls.MurderPlayer)
                {
                    if (!isHost) return true;
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                }
                if (rpcCall == RpcCalls.StartMeeting)
                {
                    if (!isHost) return true;
                    if (reader.Position == reader.Length) return true;
                }
                if (rpcCall == RpcCalls.SendChatNote)
                {
                    if (!isHost) return true;
                    try
                    {
                        reader.ReadByte();
                        reader.ReadByte();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.SetStartCounter)
                {
                    try
                    {
                        reader.ReadPackedInt32();
                        var secs = reader.ReadSByte();
                        if (secs != 1)
                        {
                            if (!isHost) return true;
                        }
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.SetRole)
                {
                    if (!isHost) return true;
                    try
                    {
                        reader.ReadUInt16();
                        reader.ReadBoolean();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.ProtectPlayer)
                {
                    if (!isHost) return true;
                    if (gameState != GameStates.Started) return true;
                    var targetId = reader.ReadPackedUInt32();
                    var target = (allObjects.FirstOrDefault(x => x.NetId == targetId) as PlayerControl)!;
                    target.IsProtected = true;
                    try
                    {
                        target.Data.Role.SetCooldown((GameOptions as NormalGameOptionsV12)!.roleOptions.GetRoleOption<GuardianAngelRoleOptionsV12>().GuardianAngelCooldown);
                    }
                    catch { }
                }
                if (rpcCall == RpcCalls.TriggerSpores)
                {
                    if (!isHost) return true;
                }
                if (rpcCall == RpcCalls.Shapeshift)
                {
                    if (!isHost) return true;
                    if (gameState != GameStates.Started) return true;
                }
                //server authority checks
                if (rpcCall == RpcCalls.CheckVanish)
                {
                    shouldWrite = false;
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                    try
                    {
                        reader.ReadSingle();
                    }
                    catch
                    {
                        return true;
                    }
                    if (obj.Data.RoleType != RoleTypes.Phantom) return true;
                    if (obj.cooldowns.Vanish) return true;
                    var phantomRole = (obj.Data.Role as PhantomRole)!;
                    if (phantomRole.IsInvisible) return true;
                    phantomRole.IsInvisible = true;
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(5);
                    w.Write(GameId);
                    w.StartMessage(2);
                    w.WritePacked(obj.NetId);
                    w.Write((byte)RpcCalls.StartVanish);
                    w.EndMessage();
                    w.EndMessage();
                    Broadcast(w);
                    w.Recycle();
                }
                if (rpcCall == RpcCalls.CheckAppear)
                {
                    shouldWrite = false;
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;

                    if (obj.Data.RoleType != RoleTypes.Phantom) return true;
                    var phantomRole = obj.Data.Role as PhantomRole;
                    if (!phantomRole.IsInvisible) return true;
                    phantomRole.IsInvisible = false;
                    float cooldown = 1f;
                    {
                        if (GameOptions.GameMode == GameModes.Normal || GameOptions.GameMode == GameModes.NormalFools)
                        {
                            cooldown = (GameOptions as NormalGameOptionsV12).roleOptions.GetRoleOption<PhantomRoleOptionsV12>().PhantomCooldown; //((GameOptions as NormalGameOptionsV12)!.roleOptions.roles[RoleTypes.Phantom].RoleOptions as PhantomRoleOptionsV12)!.PhantomCooldown;
                        }
                    }
                    phantomRole.SetCooldown(cooldown); // phantom cooldown here
                    try
                    {
                        var animate = reader.ReadBoolean();
                        var w = MessageWriter.Get(SendOption.Reliable);
                        w.StartMessage(5);
                        w.Write(GameId);
                        w.StartMessage(2);
                        w.WritePacked(obj.NetId);
                        w.Write((byte)RpcCalls.StartAppear);
                        w.Write(animate);
                        w.EndMessage();
                        w.EndMessage();
                        Broadcast(w);
                        w.Recycle();
                    }
                    catch
                    {
                        return true;
                    }
                }

                // server authority only
                if (rpcCall == RpcCalls.UseZipline || rpcCall == RpcCalls.StartVanish || rpcCall == RpcCalls.StartAppear)
                {
                    return true;
                }
            }
            else if (netObj as PlayerPhysics != null)
            {
                var obj = netObj as PlayerPhysics;
                if (rpcCall == RpcCalls.EnterVent || rpcCall == RpcCalls.ExitVent)
                {
                    if (!isOwner) return true;
                    if (gameState != GameStates.Started) return true;
                    try
                    {
                        reader.ReadPackedInt32();
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.Pet || rpcCall == RpcCalls.CancelPet)
                {
                    if (!isOwner) return true;
                }
            }
            else if (netObj as CustomNetworkTransform != null)
            {
                var obj = netObj as CustomNetworkTransform;
                if (rpcCall == RpcCalls.SnapTo)
                {
                    if (!isOwner) return true;
                }
            }
            else if (netObj as VoteBanSystem != null)
            {
                var obj = netObj as VoteBanSystem;
                if (rpcCall == RpcCalls.AddVote)
                {
                    if (reader.Position == reader.Length) return true;
                    var srcId = reader.ReadInt32();
                    if (srcId != source.ClientId) return true;
                }
            }
            else if (netObj as NetworkedPlayerInfo != null)
            {
                var obj = netObj as NetworkedPlayerInfo;
                if (rpcCall == RpcCalls.SetTasks)
                {
                    if (!isHost) return true;
                }
            }
            else if (netObj as LobbyBehaviour != null)
            {
                var obj = netObj as LobbyBehaviour;
                if (rpcCall == RpcCalls.LobbyTimeExpiring)
                {
                    return true;
                }
                if (rpcCall == RpcCalls.ExtendLobbyTimer)
                {
                    shouldWrite = false;
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(6);
                    w.Write(GameId);
                    w.StartMessage(2);
                    w.WritePacked(obj.NetId);
                    w.Write((byte)RpcCalls.ExtendLobbyTimer);
                    w.WritePacked(0);
                    w.Write(false);
                    w.Write((byte)ExtensionFailureReasons.OutOfExtensionThreshold);
                    w.EndMessage();
                    w.EndMessage();
                    Broadcast(w, source);
                    w.Recycle();
                }
            }
            else if (netObj as MeetingHud != null)
            {
                var obj = netObj as MeetingHud;
                if (rpcCall == RpcCalls.CastVote || rpcCall == RpcCalls.QueueOverruleVotes)
                {
                    try
                    {
                        var srcPlayerId = reader.ReadByte();
                        var srcPlayerInfo = AllPlayers.FirstOrDefault(x => x.ClientId == source.ClientId)!;
                        if (srcPlayerInfo != null)
                        {
                            if (srcPlayerId != srcPlayerInfo.PlayerId)
                            {
                                return true;
                            }
                        }
                        var plrVoteArea = obj.playerStates.FirstOrDefault(x => x.PlayerId == srcPlayerId);
                        if (plrVoteArea != null)
                        {
                            if (plrVoteArea.DidVote)
                            {
                                return true;
                            }
                        }
                        if (rpcCall == RpcCalls.QueueOverruleVotes)
                        {
                            var targetPlrId = reader.ReadByte();
                            if (targetPlrId == srcPlayerId) return true;
                            var overruleNonce = reader.ReadUInt16();
                            var judgeRole = (srcPlayerInfo.Role as JudgeRole)!;
                            if (overruleNonce <= judgeRole.OverruleNonce) return true;
                            judgeRole.OverruleNonce = overruleNonce;
                            shouldWrite = false;
                            var w = MessageWriter.Get(SendOption.Reliable);
                            w.StartMessage(5);
                            w.Write(GameId);
                            w.StartMessage(2);
                            w.WritePacked(obj.NetId);
                            w.Write((byte)RpcCalls.QueueOverruleVotes);
                            w.Write(srcPlayerId);
                            w.Write(targetPlrId);
                            w.Write(overruleNonce);
                            w.EndMessage();
                            w.EndMessage();
                            Broadcast(w);
                            w.Recycle();
                        }
                    }
                    catch
                    {
                        return true;
                    }
                }
                if (rpcCall == RpcCalls.ClearVote || rpcCall == RpcCalls.VotingComplete || rpcCall == RpcCalls.CloseMeeting)
                {
                    if (!isHost) return true;
                }
            }
            return false;
        }
        public int GetMaxMessagePackingLimit(Player player)
        {
            int num = 0;
            if (player == Host)
            {
                num = 30;
            }
            return 10 + num;
        }
        public void KickPlayer(Player player, bool ban, DisconnectReason reason)
        {
            if (ban)
            {
                ipBans.Add(player.connection.EndPoint.Address.ToString());
            }
            var w = MessageWriter.Get(SendOption.Reliable);
            w.StartMessage(11);
            w.Write(GameId);
            w.WritePacked(player.ClientId);
            w.Write(ban);
            w.Write((byte)reason);
            w.EndMessage();
            Broadcast(w);
            w.Recycle();
            OnPlayerLeft(player, reason);
        }
        public MessageWriter HandleGameData(Player player, SendOption sendOption, byte parentTag, MessageReader reader, Player sendTarget)
        {
            var result = MessageWriter.Get();
            var shouldWrite = false;
            var succeed = true;
            var count = 0;
            var maxMessagePacking = GetMaxMessagePackingLimit(player);
            while (reader.Position < reader.Length)
            {
                count++;
                if (count > maxMessagePacking)
                {
                    KickPlayer(player, true, DisconnectReason.Hacking);
                    shouldWrite = false;
                    succeed = false;
                    break;
                }
                MessageReader innerReader = null;
                try
                {
                    shouldWrite = true;
                    innerReader = reader.ReadMessage();
                    var tag = innerReader.Tag;
                    if ((tag < 1 || tag == 3 || tag > 7) && tag != 207)
                    {
                        KickPlayer(player, true, DisconnectReason.Hacking);
                        shouldWrite = false;
                        succeed = false;
                        break;
                    }
                    if (tag == 1)
                    {
                        var netId = innerReader.ReadPackedUInt32();
                        var netObj = allObjects.FirstOrDefault(x => x.NetId == netId);
                        if (netObj != null)
                        {
                            if (sendOption == SendOption.None && netObj as CustomNetworkTransform == null)
                            {
                                Console.WriteLine(sendOption == SendOption.None && netObj as CustomNetworkTransform == null);
                                Console.WriteLine(netObj.GetType());
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }

                            if (Host != player && netObj.OwnerId != player.ClientId)
                            {
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }
                            if (netObj as PlayerControl != null || netObj as NetworkedPlayerInfo != null)
                            {
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }
                        }
                    }
                    if (tag == 2)
                    {
                        var netId = innerReader.ReadPackedUInt32();
                        var netObj = allObjects.FirstOrDefault(x => x.NetId == netId);
                        if (netObj == null)
                        {
                            shouldWrite = false;
                            continue;
                        }
                        var callId = innerReader.ReadByte();
                        if (RpcAntiCheatCheck(player, sendOption, parentTag, innerReader, callId, netObj, sendTarget, out shouldWrite))
                        {
                            Console.WriteLine($"{player.PlayerName} hacking! (rpc {(RpcCalls)callId})");
                            KickPlayer(player, true, DisconnectReason.Hacking);
                            shouldWrite = false;
                            succeed = false;
                            break;
                        }
                        netObj.HandleRpc(callId, innerReader);
                    }
                    if (tag == 4)
                    {
                        if (Host != player)
                        {
                            KickPlayer(player, true, DisconnectReason.Hacking);
                            shouldWrite = false;
                            succeed = false;
                            break;
                        }
                        try
                        {
                            var spawnId = innerReader.ReadPackedUInt32();
                            var ownerId = innerReader.ReadPackedInt32();
                            innerReader.ReadByte(); // who cares about spawn flags
                            var length = innerReader.ReadPackedInt32();
                            int realLength = 1;
                            if (spawnId == 0U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new SkeldShipStatus();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 1U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new MeetingHud();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 2U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new LobbyBehaviour();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 4U)
                            {
                                realLength = 3;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new PlayerControl();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                obj.MyPhysics.NetId = innerReader.ReadPackedUInt32();
                                obj.MyPhysics.OwnerId = ownerId;
                                obj.MyPhysics.Deserialize(innerReader.ReadMessage(), true);
                                obj.NetTransform.NetId = innerReader.ReadPackedUInt32();
                                obj.NetTransform.OwnerId = ownerId;
                                obj.NetTransform.Deserialize(innerReader.ReadMessage(), true);

                                obj.Data = AllPlayers.FirstOrDefault(x => x.ClientId == ownerId)!;
                                obj.PlayerId = obj.Data.PlayerId;

                                Clients.FirstOrDefault(x => x.ClientId == ownerId)!.Character = obj;
                                allObjects.AddRange([obj, obj.NetTransform, obj.MyPhysics]);
                            }
                            else if (spawnId == 5U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new MiraShipStatus();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 6U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new PolusShipStatus();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 8U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new AirshipStatus();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 9U || spawnId == 10U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new NullNetObject(); // who cares tbh i'll do ts later
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 12U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new VoteBanSystem();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 11U)
                            {
                                shouldWrite = false;
                                succeed = false;
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                Console.WriteLine($"{player.PlayerName} hacking! (spawnId {spawnId})");
                                break;
                            }
                            else if (spawnId == 13U)
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var obj = new FungleShipStatus();
                                obj.NetId = innerReader.ReadPackedUInt32();
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else
                            {
                                for (int i = 0; i < length; i++)
                                {
                                    var obj = new NullNetObject();
                                    obj.NetId = innerReader.ReadPackedUInt32();
                                    obj.OwnerId = ownerId;
                                    obj.Deserialize(innerReader.ReadMessage(), true);
                                    allObjects.Add(obj);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine(ex);
                        }
                    }
                    if (tag == 5)
                    {
                        var targetId = innerReader.ReadPackedUInt32();
                        var netObj = allObjects.FirstOrDefault(x => x.NetId == targetId);

                        if (netObj as NetworkedPlayerInfo != null)
                        {
                            KickPlayer(player, true, DisconnectReason.Hacking);
                            shouldWrite = false;
                            succeed = false;
                            break;
                        }
                        if (netObj as PlayerControl != null)
                        {
                            var playerControl = (netObj as PlayerControl)!;
                            if (!playerControl.Data.Disconnected)
                            {
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }
                        }
                        if (Host != player)
                        {
                            shouldWrite = false;
                            if (netObj != null)
                            {
                                var isOwner = netObj.OwnerId == player.ClientId;
                                if (isOwner)
                                {
                                    shouldWrite = true;
                                }
                                else
                                {
                                    continue;
                                }
                            }
                            else
                            {
                                continue;
                            }
                        }
                        if (netObj != null)
                        {
                            allObjects.Remove(netObj);
                        }
                    }
                    if (tag == 6)
                    {
                        try
                        {
                            var theirClientIdAllegedly = innerReader.ReadPackedInt32();
                            if (theirClientIdAllegedly != player.ClientId)
                            {
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }
                            var sceneName = innerReader.ReadString();
                            if (sceneName == "OnlineGame")
                            {
                                if (player.InScene)
                                {
                                    KickPlayer(player, true, DisconnectReason.Hacking);
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                player.InScene = true;
                                SendInitialData(player);
                                AddPlayer(player);
                            }
                            else
                            {
                                shouldWrite = false;
                                continue;
                            }
                        }
                        catch
                        {
                            KickPlayer(player, true, DisconnectReason.Hacking);
                            shouldWrite = false;
                            succeed = false;
                            break;
                        }
                    }
                    if (tag == 7)
                    {
                        try
                        {
                            if (gameState != GameStates.Started)
                            {
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }
                            var srcClientId = innerReader.ReadPackedInt32();
                            if (srcClientId != player.ClientId)
                            {
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine(ex);
                            KickPlayer(player, true, DisconnectReason.Hacking);
                            shouldWrite = false;
                            succeed = false;
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    //Console.WriteLine(ex);
                    shouldWrite = false;
                    succeed = false;
                    break;
                }
                finally
                {
                    if (innerReader != null)
                    {
                        if (shouldWrite)
                        {
                            result.CopyFrom(innerReader);
                        }
                        if (!succeed)
                        {
                            Console.WriteLine($"didnt succeed, last tag {innerReader.Tag}");
                        }
                    }
                }
            }
            if (!succeed)
            {
                result.Recycle();
                return null;
            }
            return result;
        }
        public void Dispose()
        {
            Console.WriteLine($"shutting down {GameCodeParser.IntToGameName(GameId)}");
            Host = null;
            GameId = 0;
            allObjects.Clear();
            AllPlayers.Clear();
            var clients = Clients;
            lock (clients)
            {
                foreach (var plr in Clients.ToArray())
                {
                    InnerNetServer.Instance?.DisconnectPlayer(plr, DisconnectReason.Custom, "server shutdowning!");
                }
            }
            InnerNetServer.Instance.games.Remove(this);
            GC.SuppressFinalize(this);
        }
        public List<string> ipBans = new();
        public IGameOptions GameOptions;
        public uint NetIdCnt = 0U;
        public uint PlayerInfoNetIdCnt = 100000U;
        public int GameId;
        public Player Host;
        public byte NextPlayerId
        {
            get
            {
                byte id = 0;
                while (true)
                {
                    if (AllPlayers.FirstOrDefault(x => x.PlayerId == id) != null) id++; else break;
                }
                return id;
            }
        }
        public GameStates gameState = GameStates.NotStarted;
        public List<Player> Clients = new();
        public List<InnerNetObject> allObjects = new();
        public List<NetworkedPlayerInfo> AllPlayers = new();
    }
    public void Start()
    {
        Instance = this;
        listener = new(new(IPAddress.Parse(Settings.ServerIp), Settings.Port), IPMode.IPv4, new ConsoleLogger(true));
        listener.NewConnection += OnNewConnection;
        listener.OnInternalError += delegate
        {
            Console.WriteLine("massive error!! oh noes!");
        };
        listener.Start();
        Console.WriteLine($"innernetserver listening to {listener.EndPoint.Address.ToString()}:{listener.EndPoint.Port}");
    }
    private static void SendIncorrectVersion(Connection connection)
    {
        var w = MessageWriter.Get(SendOption.Reliable);
        w.StartMessage(1);
        w.Write(5);
        w.EndMessage();
        connection.Send(w);
        w.Recycle();
    }
    void HandleClientMessage(Player player, DataReceivedEventArgs args)
    {
        var message = args.Message;

        player.MessagesPerMinute++;
        var omg = new Timer((__) =>
        {
            player.MessagesPerMinute--;
        }, null, 30000, -1);
        if (message.Length > 1203)
        {
            DisconnectPlayer(player, DisconnectReason.Hacking);
            message.Recycle();
            return;
        }
        if (player.MessagesPerMinute >= 500)
        {
            DisconnectPlayer(player, DisconnectReason.Hacking);
            message.Recycle();
            return;
        }
        try
        {
            var msgNum = 0;
            while (message.Position < message.Length)
            {
                msgNum++;
                if (msgNum > 1)
                {
                    DisconnectPlayer(player, DisconnectReason.Hacking);
                    break;
                }
                var reader = message.ReadMessage();
                var tag = reader.Tag;
                if (args.SendOption == SendOption.None && !(tag == 5 || tag == 6))
                {
                    DisconnectPlayer(player, DisconnectReason.Hacking);
                    continue;
                }
                if (tag == 0)
                {
                    var newGameId = GameCodeParser.GenerateCode(6);
                    var w = MessageWriter.Get(SendOption.Reliable);

                    var gameOptions = GameOptionsFactory.FromNetworkMessageWithSize(reader);
                    if (gameOptions.MaxPlayers < 1 || gameOptions.MaxPlayers > 15)
                    {
                        DisconnectPlayer(player, DisconnectReason.Hacking, "");
                        continue;
                    }
                    var newGame = new Game(newGameId);
                    games.Add(newGame);
                    w.StartMessage(0);
                    w.Write(newGameId);
                    w.EndMessage();
                    InnerNetServer.Instance.SendTo(w, player);
                    w.Recycle();
                    newGame.GameOptions = gameOptions;
                }
                if (tag == 1)
                {
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.GameNotFound);
                        continue;
                    }

                    game.OnPlayerJoin(player);
                }
                if (tag == 2)
                {
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        continue;
                    }
                    if (game.Clients.FirstOrDefault(x => x == player) == null) continue;
                    if (player != game.Host)
                    {
                        game.KickPlayer(player, true, DisconnectReason.Hacking);
                        continue;
                    }
                    //game.Dispose();
                    if (game.expireTimer != null)
                    {
                        game.expireTimer.Dispose();
                        game.expireTimer = null;
                    }
                    if (game.finalExpireTimer != null)
                    {
                        game.finalExpireTimer.Dispose();
                        game.finalExpireTimer = null;
                    }
                    game.StartedTime = DateTime.Now;
                    game.gameState = GameStates.Started;
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(2);
                    w.Write(gameId);
                    w.EndMessage();
                    game.Broadcast(w);
                    w.Recycle();
                }
                if (tag == 4)
                {
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        continue;
                    }
                    if (game.Clients.FirstOrDefault(x => x == player) == null) continue;
                    if (game.Host != player)
                    {
                        game.KickPlayer(player, true, DisconnectReason.Hacking);
                        continue;
                    }
                    var targetId = reader.ReadPackedInt32();
                    var target = game.Clients.FirstOrDefault(x => x.ClientId == targetId)!;
                    var reason = (DisconnectReason)reader.ReadByte();
                    if (game.gameState != GameStates.Started)
                    {
                        if (reason == DisconnectReason.Error)
                        {
                            if (target.Character != null)
                            {
                                game.KickPlayer(player, true, DisconnectReason.Hacking);
                                continue;
                            }
                        }
                        else
                        {
                            game.KickPlayer(player, true, DisconnectReason.Hacking);
                            continue;
                        }
                    }
                    else
                    {
                        if (reason != DisconnectReason.ClientTimeout)
                        {
                            game.KickPlayer(player, true, DisconnectReason.Hacking);
                            continue;
                        }
                    }
                    DisconnectPlayer(player, reason);
                }
                if (tag == 5 || tag == 6)
                {
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        continue;
                    }
                    if (game.Clients.FirstOrDefault(x => x == player) == null) continue;
                    Player target = null!;
                    if (tag == 6)
                    {
                        var targetId = reader.ReadPackedInt32();
                        target = game.Clients.FirstOrDefault(x => x.ClientId == targetId)!;
                        if (target == null) continue;
                    }
                    var w = MessageWriter.Get(args.SendOption);
                    w.StartMessage(tag);
                    w.Write(gameId);
                    if (tag == 6)
                    {
                        w.WritePacked(target.ClientId);
                    }
                    var result = game.HandleGameData(player, args.SendOption, tag, reader, target);
                    if (result != null)
                    {
                        w.Write(result, false);
                        w.EndMessage();
                        try
                        {
                            if (tag == 5)
                            {
                                game.Broadcast(w, player);
                            }
                            else
                            {
                                SendTo(w, target);
                            }

                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine(ex);
                        }
                        result.Recycle();
                    }
                    w.Recycle();
                }
                if (tag == 7)
                {
                    DisconnectPlayer(player, DisconnectReason.Hacking);
                    continue;
                }
                if (tag == 8)
                {
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        continue;
                    }
                    if (game.Clients.FirstOrDefault(x => x == player) == null) continue;
                    if (player != game.Host)
                    {
                        continue;
                    }
                    if (game.gameState != GameStates.Started) continue;
                    if (game.allObjects.FirstOrDefault(x => (x as ShipStatus) != null) == null)
                    {
                        continue;
                    }
                    game.OnGameEnd(reader);
                }
                if (tag == 10)
                {
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        continue;
                    }
                    if (game.Clients.FirstOrDefault(x => x == player) == null) continue;
                    var alterTag = reader.ReadByte();
                    if (alterTag == 1)
                    {
                        var isPublic = reader.ReadBoolean();
                        game.IsPublic = true;
                        var w = MessageWriter.Get(SendOption.Reliable);
                        w.StartMessage(10);
                        w.Write(gameId);
                        w.Write(alterTag);
                        w.Write(isPublic);
                        w.EndMessage();
                        game.Broadcast(w);
                        w.Recycle();
                    }
                }
                if (tag == 11)
                {
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        continue;
                    }
                    if (game.Clients.FirstOrDefault(x => x == player) == null) continue;
                    var targetId = reader.ReadPackedInt32();
                    var target = game.Clients.FirstOrDefault(x => x.ClientId == targetId)!;
                    var ban = reader.ReadBoolean();
                    game.KickPlayer(target, ban, ban ? DisconnectReason.Banned : DisconnectReason.Kicked);
                    DisconnectPlayer(target, ban ? DisconnectReason.Banned : DisconnectReason.Kicked);
                }
                if (tag == 16)
                {
                    DisconnectPlayer(player, DisconnectReason.Custom, $"this feature is disabled! its incomplete bc innersloth is weird\ninstead, go to this <link=\"{Settings.realaddressomg}gameList\">site</link>");
                    continue;
                    //Console.WriteLine("request game list!!");
                    //var w = MessageWriter.Get(SendOption.Reliable);
                    //w.StartMessage(16);
                    //var gameArray = games.ToArray();
                    //Random.Shared.Shuffle(gameArray);
                    //w.StartMessage(0);
                    //foreach (var game in gameArray)
                    //{
                    //    if (!game.IsPublic) continue;
                    //    w.StartMessage(0);
                    //    var gameListing = new GameListing()
                    //    {
                    //        GameId = game.GameId,
                    //        HostName = game.Host.PlayerName,
                    //        PlayerCount = (byte)game.Clients.Count,
                    //        Age = game.Age,
                    //        MapId = game.GameOptions.MapId,
                    //        NumImpostors = game.GameOptions.NumImpostors,
                    //        MaxPlayers = game.GameOptions.MaxPlayers,
                    //        Platform = (Platforms)game.Host.PSD.Platform,
                    //        HostPlatformName = game.Host.PSD.PlatformName,
                    //        Language = (uint)Language.English,
                    //    };
                    //    Console.WriteLine($"game code {GameCodeParser.IntToGameName(game.GameId)} players {gameListing.PlayerCount}/{gameListing.MaxPlayers}");
                    //    gameListing.SerializeV2(w);
                    //    w.EndMessage();
                    //}
                    //w.EndMessage();
                    //w.EndMessage();
                    //SendTo(null, w, player);
                    //w.Recycle();
                }
                if (tag == 17)
                {
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        continue;
                    }
                    if (game.Clients.FirstOrDefault(x => x == player) == null) continue;

                    var targetId = reader.ReadPackedInt32();

                    var reportReason = (ReportReasons)reader.ReadByte();

                    Player target = allClients.FirstOrDefault(x => x.ClientId == targetId)!;
                    var reportOutcome = ReportOutcome.Reported;
                    var reportedPlayerName = "";
                    if (target == null) reportOutcome = ReportOutcome.NotReportedNotFound;
                    player.ReportsPerMinute++;
                    new Timer((_) => player.ReportsPerMinute--, null, 60000, -1);
                    if (player.ReportsPerMinute > 10) reportOutcome = ReportOutcome.NotReportedRateLimit;
                    if (reportOutcome == ReportOutcome.Reported)
                    {
                        reportedPlayerName = target.PlayerName;
                        AdminManager.Instance.ReportPlayer(player.PlayerName, player.connection.EndPoint.Address.ToString(), reportedPlayerName, target.connection.EndPoint.Address.ToString(), reportReason);
                    }
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(17);
                    w.WritePacked(targetId);
                    w.Write((int)reportReason);
                    w.Write((byte)reportOutcome);
                    w.Write(reportedPlayerName);
                    w.EndMessage();
                    SendTo(w, player);
                    w.Recycle();
                }
                if (tag == 18 || tag == 19)
                {
                    DisconnectPlayer(player, DisconnectReason.QuickmatchDisabled);
                }
            }
        }
        finally
        {
            message.Recycle();
        }

    }
    void ClientDisconnect(Player player, DisconnectedEventArgs args)
    {
        var game = player.currentGame;
        if (game != null)
        {
            game.OnPlayerLeft(player, DisconnectReason.ExitGame);
        }
        player.Dispose();

    }
    void SendTo(MessageWriter writer, Player target)
    {
        target.connection.Send(writer);
    }
    void OnNewConnection(NewConnectionEventArgs args)
    {
        Player player = null;
        MessageReader handshakeData = args.HandshakeData;
        try
        {
            if (args.HandshakeData.Length < 5)
            {
                InnerNetServer.SendIncorrectVersion(args.Connection);
                return;
            }
            if (handshakeData.ReadInt32() < 50663600)
            {
                InnerNetServer.SendIncorrectVersion(args.Connection);
                return;
            }
            string playerName = handshakeData.ReadString();
            var nonce = handshakeData.ReadUInt32();

            handshakeData.ReadUInt32();
            handshakeData.ReadByte();

            var psd = new PlatformSpecificData();
            psd.Deserialize(handshakeData.ReadMessage());
            handshakeData.ReadString();
            handshakeData.ReadUInt32();
            player = new Player(args.Connection, playerName);
            player.PSD = psd;
            var address = args.Connection.EndPoint.Address.ToString();
            player.PlayerProgress = ProgressionManager.Instance.GetPlayerProgressFromAddress(address);
            if (AuthManager.Instance != null)
            {
                var plrAuth = AuthManager.Instance.loggedAuths.FirstOrDefault(x => x.Nonce == nonce);
                if (plrAuth == null)
                {
                    DisconnectPlayer(player, DisconnectReason.Custom, "error! connect to auth first!!! <link=\"https://www.youtube.com/watch?v=dQw4w9WgXcQ\">click here for more info</link>");
                    return;
                }
                player.FriendCode = plrAuth.FriendCode;
                AuthManager.Instance.loggedAuths.Remove(plrAuth);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
        if (player == null)
        {
            return;
        }

        var udpConnection = (UdpConnection)args.Connection;
        udpConnection.KeepAliveInterval = 1500;
        udpConnection.DisconnectTimeoutMs = 6000;
        udpConnection.ResendPingMultiplier = 1.5f;
        udpConnection.DataReceived += delegate (DataReceivedEventArgs e)
        {
            this.HandleClientMessage(player, e);
        };
        udpConnection.Disconnected += delegate (object o, DisconnectedEventArgs e)
        {
            this.ClientDisconnect(player, e);
        };
        allClients.Add(player);
    }
    void DisconnectPlayer(Player player, DisconnectReason reason, string customReason = "")
    {
        if (player.currentGame != null)
        {
            player.currentGame.OnPlayerLeft(player, reason);
        }
        var w = MessageWriter.Get();
        w.Write((byte)1);
        w.StartMessage(0);
        w.Write((byte)reason);
        if (customReason != "")
        {
            w.Write(customReason);
        }
        w.EndMessage();
        player.connection.Disconnect(customReason, w);
        w.Recycle();
    }
    public List<Timer> timersToDispose = new();
    public UdpConnectionListener listener;
    public List<Game> games = new();
    public List<Player> allClients = new();
    public static int ClientIdCount = 0;
    public static InnerNetServer Instance;
}

public enum ReportReasons
{
    None = -1,
    InappropriateName,
    InappropriateChat,
    Cheating_Hacking,
    Harassment_Misconduct
}
public enum ReportOutcome
{
    NotReportedUnknown,
    NotReportedNoAccount,
    NotReportedNotFound,
    NotReportedRateLimit,
    Reported
}
public enum ExtensionFailureReasons : byte
{
    Invalid,
    WrongGameState,
    OutOfExtensionThreshold,
    NoExtensionAvailable,
    WrongExtensionId,
    ExtensionAlreadyRequested
}