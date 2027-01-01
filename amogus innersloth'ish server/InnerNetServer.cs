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
            ClientId = -1;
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
        public DelayedTask expireTimer = null!;
        public DelayedTask finalExpireTimer = null!;
        public bool ExtensionAvailable = true;
        public int ExtensionId = 0;
        public int CreatorId;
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
        public List<Player> recentClients = new();
        public Dictionary<string, string> chatLogs = new();
        public Game(int gameId, int creatorId)
        {
            GameId = gameId;
            CreatorId = creatorId;
            DelayedTask.Do(60f, () => {
                if (Host == null)
                {
                    Dispose();
                }
            });
        }
        public void Broadcast(MessageWriter writer, Player source = null)
        {
            foreach (var player in Clients)
            {
                if (source == player) continue;
                InnerNetServer.Instance.SendTo(writer, player);
            }
        }
        public void SetupLobbyExpire(float seconds, bool extensionAvailable = true)
        {
            expireTimer = DelayedTask.Do(seconds, () => {
                var obj = allObjects.FirstOrDefault(x => x as LobbyBehaviour != null) as LobbyBehaviour;
                var w = MessageWriter.Get(SendOption.Reliable);
                w.StartMessage(5);
                w.Write(GameId);
                w.StartMessage(2);
                w.WritePacked(obj.NetId);
                w.Write((byte)RpcCalls.LobbyTimeExpiring);
                w.WritePacked(60);
                w.Write(extensionAvailable);
                if (extensionAvailable)
                {
                    w.WritePacked(Host.ClientId);
                    w.WritePacked(ExtensionId);
                    w.WritePacked(3 * 60);
                }
                w.EndMessage();
                w.EndMessage();
                Broadcast(w);
                w.Recycle();
                finalExpireTimer = DelayedTask.Do(61f, () => {
                    foreach (var player in Clients.ToList())
                    {
                        InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.LobbyInactivity);
                    }
                });
            });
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
                        Host = Clients.OrderBy(x => npi.PlayerId).ToArray()[0];
                    }
                    else
                    {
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
            w.Write((byte)reason);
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
            player.ClientId = -1;
        }
        public void OnPlayerJoin(Player player)
        {
            if (ipBans.Contains(player.connection.EndPoint.Address.ToString()))
            {
                InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.Banned);
                return;
            }
            if (GameState == GameStates.Started)
            {
                InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.GameStarted);
                return;
            }
            if (GameOptions.MaxPlayers == Clients.Count)
            {
                InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.GameFull);
                return;
            }
            if (Clients.Contains(player))
            {
                InnerNetServer.Instance.DisconnectPlayer(player, DisconnectReason.DuplicateConnectionDetected);
                return;
            }
            if (expireTimer == null)
            {
                SetupLobbyExpire(9f * 60f);
            }
            Console.WriteLine($"player {player.PlayerName} joining {GameCodeParser.IntToGameName(GameId)}");
            player.currentGame = this;
            player.InScene = false;
            Clients.Add(player);
            recentClients.Add(player);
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
            w.WritePacked(player.PlayerProgress.Level);
            w.Write("idk");
            w.Write(player.FriendCode);
            w.EndMessage();

            Broadcast(w);

            w.Recycle();

            player.limboState = LimboStates.NotLimbo;
            if (GameState == GameStates.Ended)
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
                    GameState = GameStates.NotStarted;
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
                    var random = new Random().Next(0, 2) == 1;
                    var mult = random ? 420f : -420f;
                    w.Write(0);
                    w.Write((int)(69 * (levelledUp ? mult : 1)));
                    w.Write(0);
                    w.Write((int)(69 * (levelledUp ? mult : 1)));
                    w.Write(levelledUp);
                    if (levelledUp)
                    {
                        w.Write(mult);
                        w.Write(mult);
                        w.Write(playerProgress.RequiredXpToLevelUp);
                    }
                    w.EndMessage();
                    w.EndMessage();
                    InnerNetServer.Instance.SendTo(w, player);
                    w.Recycle();
                }
            }
            GameState = GameStates.Ended;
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
        bool RpcAntiCheatCheck(Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, InnerNetObject netObj, Player sendTarget, out bool shouldWrite, MessageWriter result)
        {
            if (netObj.Anticheat != null)
            {
                return netObj.Anticheat.RpcAntiCheatCheck(this, source, sendOption, parentTag, innerReader, callId, sendTarget, out shouldWrite, result);
            }
            shouldWrite = true;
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
#if DEBUG
            if (reason == DisconnectReason.Hacking)
            {
                if (new Random().Next(0, 6) == 5)
                {
                    OnPlayerLeft(player, reason);
                    reason = DisconnectReason.Custom;
                    var customReason = "You were banned for hacking\n\n<link=\"roblox://\">Go exploit on roblox instead stinky</link>";
                    InnerNetServer.Instance.DisconnectPlayer(player, reason, customReason); //hehe~
                    return;
                }
            }
#endif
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
                MessageReader innerReader2 = null;
                try
                {
                    shouldWrite = true;
                    innerReader = reader.ReadMessage();
                    innerReader2 = MessageReader.Get(innerReader);
                    var tag = innerReader2.Tag;
                    if ((tag < 1 || tag == 3 || tag > 7) && tag != 207)
                    {
                        KickPlayer(player, true, DisconnectReason.Hacking);
                        shouldWrite = false;
                        succeed = false;
                        break;
                    }
                    if (tag == 1)
                    {
                        var netId = innerReader2.ReadPackedUInt32();
                        var netObj = allObjects.FirstOrDefault(x => x.NetId == netId);
                        if (netObj != null)
                        {
                            if (sendOption == SendOption.None && netObj as CustomNetworkTransform == null)
                            {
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
                        var netId = innerReader2.ReadPackedUInt32();
                        var netObj = allObjects.FirstOrDefault(x => x.NetId == netId);
                        if (netObj == null)
                        {
                            shouldWrite = false;
                            continue;
                        }
                        var callId = innerReader2.ReadByte();
                        if (RpcAntiCheatCheck(player, sendOption, parentTag, innerReader2, callId, netObj, sendTarget, out shouldWrite, result))
                        {
                            KickPlayer(player, true, DisconnectReason.Hacking);
                            shouldWrite = false;
                            succeed = false;
                            break;
                        }
                        netObj.HandleRpc(callId, innerReader2);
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
                            bool check(uint id, uint spawnId)
                            {
                                var obj = allObjects.FirstOrDefault(x => x.NetId == id);
                                if (obj != null)
                                {
                                    if (obj.SpawnId != spawnId)
                                    {
                                        KickPlayer(player, true, DisconnectReason.Hacking);
                                        shouldWrite = false;
                                        succeed = false;
                                        return true;
                                    }
                                }
                                return false;
                            }
                            var spawnId = innerReader2.ReadPackedUInt32();
                            var ownerId = innerReader2.ReadPackedInt32();
                            innerReader2.ReadByte(); // who cares about spawn flags
                            var length = innerReader2.ReadPackedInt32();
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new SkeldShipStatus();
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new MeetingHud();

                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new LobbyBehaviour();
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new PlayerControl();

                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
                                netId = innerReader2.ReadPackedUInt32();
                                obj.MyPhysics.NetId = netId;
                                obj.MyPhysics.OwnerId = ownerId;
                                obj.MyPhysics.Deserialize(innerReader2.ReadMessage(), true);
                                netId = innerReader2.ReadPackedUInt32();
                                obj.NetTransform.NetId = netId;
                                obj.NetTransform.OwnerId = ownerId;
                                obj.NetTransform.Deserialize(innerReader2.ReadMessage(), true);

                                obj.Data = AllPlayers.FirstOrDefault(x => x.ClientId == ownerId)!;
                                obj.PlayerId = obj.Data.PlayerId;

                                var plr = Clients.FirstOrDefault(x => x.ClientId == ownerId)!;
                                plr.Character = obj;
                                allObjects.AddRange([obj, obj.MyPhysics, obj.NetTransform]);
                                DelayedTask.Do(15f, () =>
                                {
                                    var anticheat = (obj.Anticheat as PlayerControlAnticheat)!;
                                    if (!(anticheat.HasSentSetColor || anticheat.HasSentSetName || anticheat.HasSentSetHatStr || anticheat.HasSentSetSkinStr || anticheat.HasSentSetVisorStr || anticheat.HasSentSetPetStr || anticheat.HasSentSetNamePlateStr))
                                    {
                                        InnerNetServer.Instance.DisconnectPlayer(plr, DisconnectReason.Hacking);
                                    }
                                });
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new MiraShipStatus();
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new PolusShipStatus();
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new AirshipStatus();
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                GameManager obj = spawnId == 9U ? new HnSGameManager() : new NormalGameManager();
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new VoteBanSystem();
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else if (spawnId == 11U)
                            {
                                shouldWrite = false;
                                succeed = false;
                                KickPlayer(player, true, DisconnectReason.Hacking);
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
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new FungleShipStatus();
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                            else
                            {
                                realLength = 1;
                                if (length != realLength)
                                {
                                    shouldWrite = false;
                                    succeed = false;
                                    break;
                                }
                                var netId = innerReader2.ReadPackedUInt32();
                                if (check(netId, spawnId)) break;
                                if (allObjects.FirstOrDefault(x => x.NetId == netId) != null) continue;
                                var obj = new NullNetObject(spawnId);
                                obj.NetId = netId;
                                obj.OwnerId = ownerId;
                                obj.Deserialize(innerReader2.ReadMessage(), true);
                                allObjects.Add(obj);
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine(ex.Message);
                        }
                    }
                    if (tag == 5)
                    {
                        var targetId = innerReader2.ReadPackedUInt32();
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
                            var theirClientIdAllegedly = innerReader2.ReadPackedInt32();
                            if (theirClientIdAllegedly != player.ClientId)
                            {
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }
                            var sceneName = innerReader2.ReadString();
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
                            if (GameState != GameStates.Started)
                            {
                                KickPlayer(player, true, DisconnectReason.Hacking);
                                shouldWrite = false;
                                succeed = false;
                                break;
                            }
                            var srcClientId = innerReader2.ReadPackedInt32();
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
                            Console.WriteLine(ex.Message);
                            KickPlayer(player, true, DisconnectReason.Hacking);
                            shouldWrite = false;
                            succeed = false;
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    //Console.WriteLine(ex.Message);
                    shouldWrite = false;
                    succeed = false;
                    break;
                }
                finally
                {
                    if (innerReader2 != null)
                    {
                        if (shouldWrite)
                        {
                            result.CopyFrom(innerReader2);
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

            foreach (var plr in Clients.ToArray())
            {
                InnerNetServer.Instance?.DisconnectPlayer(plr, DisconnectReason.ServerRequest);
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
        public GameStates GameState = GameStates.NotStarted;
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
        DelayedTask.Do(60f, () =>
        {
            player.MessagesPerMinute--;
        });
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
                    if (player.ClientId < 0 || player.currentGame != null) continue;
                    if (games.FindAll(x => x.CreatorId == player.ClientId).Count > 3)
                    {
                        DisconnectPlayer(player, DisconnectReason.ServerFull);
                        break;
                    }
                    var newGameId = GameCodeParser.GenerateCode(6);

                    var gameOptions = GameOptionsFactory.FromNetworkMessageWithSize(reader);
                    if (gameOptions.MaxPlayers > 15)
                    {
                        DisconnectPlayer(player, DisconnectReason.Hacking, "");
                        continue;
                    }
                    var newGame = new Game(newGameId, player.ClientId);
                    newGame.GameOptions = gameOptions;
                    games.Add(newGame);
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(0);
                    w.Write(newGameId);
                    w.EndMessage();
                    InnerNetServer.Instance.SendTo(w, player);
                    w.Recycle();
                }
                if (tag == 1)
                {
                    if (player.ClientId < 0) continue;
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
                    if (player.ClientId < 0) continue;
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
                    game.GameState = GameStates.Started;
                    var w = MessageWriter.Get(SendOption.Reliable);
                    w.StartMessage(2);
                    w.Write(gameId);
                    w.EndMessage();
                    game.Broadcast(w);
                    w.Recycle();
                }
                if (tag == 4)
                {
                    if (player.ClientId < 0) continue;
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
                    if (game.GameState != GameStates.Started)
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
                    if (player.ClientId < 0) continue;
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
                            Console.WriteLine(ex.Message);
                        }
                        result.Recycle();
                    }
                    w.Recycle();
                }
                if (tag == 7)
                {
                    if (player.ClientId < 0) continue;
                    DisconnectPlayer(player, DisconnectReason.Hacking);
                    continue;
                }
                if (tag == 8)
                {
                    if (player.ClientId < 0) continue;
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
                    if (game.GameState != GameStates.Started) continue;
                    if (game.allObjects.FirstOrDefault(x => (x as ShipStatus) != null) == null)
                    {
                        continue;
                    }
                    game.OnGameEnd(reader);
                }
                if (tag == 10)
                {
                    if (player.ClientId < 0) continue;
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
                        game.IsPublic = isPublic;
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
                    if (player.ClientId < 0) continue;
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
                    if (player.ClientId < 0) continue;
                    var gameId = reader.ReadInt32();

                    var game = games.FirstOrDefault(g => g.GameId == gameId);
                    if (game == null)
                    {
                        continue;
                    }
                    if (game.Clients.FirstOrDefault(x => x == player) == null) continue;

                    var targetId = reader.ReadPackedInt32();

                    var reportReason = (ReportReasons)reader.ReadByte();

                    Player target = game.recentClients.FirstOrDefault(x => x.ClientId == targetId)!;
                    var reportOutcome = ReportOutcome.Reported;
                    var reportedPlayerName = "";
                    if (target == null) reportOutcome = ReportOutcome.NotReportedNotFound;
                    if (player.ReportsPerMinute > 10) reportOutcome = ReportOutcome.NotReportedRateLimit;
                    if (reportOutcome != ReportOutcome.NotReportedNotFound && reportOutcome != ReportOutcome.NotReportedUnknown)
                    {
                        player.ReportsPerMinute++;
                        DelayedTask.Do(60f, () => player.ReportsPerMinute--);
                    }
                    if (reportOutcome == ReportOutcome.Reported)
                    {
                        reportedPlayerName = target.PlayerName;
                        AdminManager.Instance.ReportPlayer(player.PlayerName, player.connection.EndPoint.Address.ToString(), reportedPlayerName, target.connection.EndPoint.Address.ToString(), reportReason, game.chatLogs);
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
    public void SendTo(MessageWriter writer, Player target)
    {
        target.connection.Send(writer);
    }
    void OnNewConnection(NewConnectionEventArgs args)
    {
        Player player = null;
        MessageReader handshakeData = args.HandshakeData;
        var address = args.Connection.EndPoint.Address.ToString();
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
            player.PlayerProgress = ProgressionManager.Instance.GetPlayerProgressFromAddress(address);
            if (AuthManager.Instance != null)
            {
                var plrAuth = AuthManager.Instance.loggedAuths.FirstOrDefault(x => x.Nonce == nonce);
                if (plrAuth == null)
                {
                    DisconnectPlayer(player, DisconnectReason.ErrorAuthNonceFailure);
                    return;
                }
                player.FriendCode = plrAuth.FriendCode;
                AuthManager.Instance.loggedAuths.Remove(plrAuth);
            }
            var banThing = AdminManager.Instance.PlayersBanned.FirstOrDefault(x => !x.Expired && x.Address == address);
            if (banThing != null)
            {
                DisconnectPlayer(player, DisconnectReason.Custom, $"Due to {banThing.Reason}, your account has been banned {(banThing.ExpireDate == DateTime.MaxValue ? "permanently" : $"until {banThing.ExpireDate.ToShortDateString()}\nPlease take this time to reflect and remember our <link=\"https://www.innersloth.com/code-of-conduct/\">Code of Conduct</link>")}");
                return;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }
        if (player == null)
        {
            return;
        }
        var count = allClients.FindAll(x => address == x.connection.EndPoint.Address.ToString()).Count;
        if (count > 20)
        {
            DisconnectPlayer(player, DisconnectReason.ConnectionLimit);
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
        udpConnection.Disconnected += (object? _, DisconnectedEventArgs e) => this.ClientDisconnect(player, e);
        allClients.Add(player);
    }
    public void DisconnectPlayer(Player player, DisconnectReason reason, string customReason = "")
    {
        if (player.currentGame != null)
        {
            try
            {
                player.currentGame.OnPlayerLeft(player, reason);
            }
            catch { }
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