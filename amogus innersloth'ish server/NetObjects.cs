using Hazel;
using Impostor.Api.Innersloth;
using Impostor.Api.Innersloth.Customization;
using Impostor.Api.Net;
using Impostor.Api.Net.Inner;
using Impostor.Api.Unity;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using static InnerNetServer;
public abstract class InnerNetObject
{
    public abstract void Deserialize(MessageReader reader, bool initialState);
    public abstract void Serialize(MessageWriter writer, bool initialState);
    public abstract void HandleRpc(byte callId, MessageReader reader);
    public uint SpawnId;
    public int OwnerId;
    public uint NetId;
    public NetObjectAnticheat Anticheat;
}
public class NullNetObject : InnerNetObject
{
    public NullNetObject()
    {
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
    }
    public new uint SpawnId = uint.MaxValue;
}
public class LobbyBehaviour : InnerNetObject
{
    public LobbyBehaviour()
    {
        Anticheat = new LobbyBehaviourAnticheat(this);
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
    }
    public new uint SpawnId = 2;
}
public class PlayerControl : InnerNetObject
{
    public PlayerControl()
    {
        MyPhysics = new();
        NetTransform = new(this);
        Anticheat = new PlayerControlAnticheat(this);
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
        if (initialState)
        {
            writer.Write(true);
        }
        writer.Write(PlayerId);
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
        if (initialState) reader.ReadBoolean();
        PlayerId = reader.ReadByte();
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
        var rpcCall = (RpcCalls)callId;
        if (rpcCall == RpcCalls.SetLevel)
        {
            Data.PlayerLevel = reader.ReadPackedUInt32();
        }
        if (rpcCall == RpcCalls.SetHatStr)
        {
            var str = reader.ReadString();
            Data.DefaultOutfit.HatId = str;
            reader.ReadByte();
        }
        if (rpcCall == RpcCalls.SetSkinStr)
        {
            var str = reader.ReadString();
            Data.DefaultOutfit.SkinId = str;
            reader.ReadByte();
        }
        if (rpcCall == RpcCalls.SetPetStr)
        {
            var str = reader.ReadString();
            Data.DefaultOutfit.PetId = str;
            reader.ReadByte();
        }
        if (rpcCall == RpcCalls.SetVisorStr)
        {
            var str = reader.ReadString();
            Data.DefaultOutfit.VisorId = str;
            reader.ReadByte();
        }
        if (rpcCall == RpcCalls.SetNamePlateStr)
        {
            var str = reader.ReadString();
            Data.DefaultOutfit.NamePlateId = str;
            reader.ReadByte();
        }
        if (rpcCall == RpcCalls.SetColor)
        {
            reader.ReadUInt32();
            var colorId = reader.ReadByte();
            Data.DefaultOutfit.ColorId = colorId;
        }
        if (rpcCall == RpcCalls.SetRole)
        {
            var roleType = reader.ReadUInt16();
            reader.ReadBoolean();
            Data.RoleType = (RoleTypes)roleType;
            if ((RoleTypes)roleType == RoleTypes.Phantom)
            {
                var role = new PhantomRole(this);
                Data.Role = role;
            }
            if ((RoleTypes)roleType == RoleTypes.GuardianAngel)
            {
                var role = new GuardianAngelRole(this);
                Data.Role = role;
            }
        }
    }
    public void SetKillCooldown(float cooldown)
    {
        cooldowns.Murder = true;
        DelayedTask.Do(cooldown / 1.1f, () => cooldowns.Murder = false);
    }
    public bool IsProtected = false;
    public struct Cooldowns
    {
        public Cooldowns() { }
        public bool Vanish = false;
        public bool Murder = false;
        public bool Protect = false;
    }
    public Cooldowns cooldowns = new();
    public byte PlayerId = byte.MaxValue;
    public NetworkedPlayerInfo Data;
    public PlayerPhysics MyPhysics;
    public CustomNetworkTransform NetTransform;
    public new uint SpawnId = 4;
}
public class NetworkedPlayerInfo : InnerNetObject
{
    public NetworkedPlayerInfo()
    {
        Anticheat = new NetworkedPlayerInfoAnticheat(this);
    }
    public class PlayerOutfit
    {
        public bool IsIncomplete
        {
            get
            {
                return string.IsNullOrEmpty(PlayerName) || ColorId == -1 || HatId == "missing" || PetId == "missing" || SkinId == "missing" || VisorId == "missing" || NamePlateId == "missing";
            }
        }

        public override string ToString()
        {
            return string.Format("name={0},color={1},hat={2},pet={3},skin={4},visor={5},nameplate={6}", new object[]
            {
                PlayerName,
                ColorId,
                HatId,
                PetId,
                SkinId,
                VisorId,
                NamePlateId
            });
        }

        public void Serialize(MessageWriter writer)
        {
            writer.Write(PlayerName);
            writer.WritePacked(ColorId);
            writer.Write(HatId);
            writer.Write(PetId);
            writer.Write(SkinId);
            writer.Write(VisorId);
            writer.Write(NamePlateId);
            writer.Write(HatSequenceId);
            writer.Write(PetSequenceId);
            writer.Write(SkinSequenceId);
            writer.Write(VisorSequenceId);
            writer.Write(NamePlateSequenceId);
        }

        public void Deserialize(MessageReader reader)
        {
            PlayerName = reader.ReadString();
            ColorId = reader.ReadPackedInt32();
            HatId = reader.ReadString();
            PetId = reader.ReadString();
            SkinId = reader.ReadString();
            VisorId = reader.ReadString();
            NamePlateId = reader.ReadString();
            HatSequenceId = reader.ReadByte();
            PetSequenceId = reader.ReadByte();
            SkinSequenceId = reader.ReadByte();
            VisorSequenceId = reader.ReadByte();
            NamePlateSequenceId = reader.ReadByte();
        }

        public int ColorId = 0;

        public string HatId = "missing";

        public string PetId = "missing";

        public string SkinId = "missing";

        public string VisorId = "missing";

        public string NamePlateId = "missing";

        public string PlayerName = string.Empty;

        public byte HatSequenceId;

        public byte PetSequenceId;

        public byte SkinSequenceId;

        public byte VisorSequenceId;

        public byte NamePlateSequenceId;
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
        PlayerId = reader.ReadByte();
        ClientId = reader.ReadPackedInt32();
        byte b = reader.ReadByte();
        Outfits.Clear();
        for (int i = 0; i < (int)b; i++)
        {
            PlayerOutfitType key = (PlayerOutfitType)reader.ReadByte();
            NetworkedPlayerInfo.PlayerOutfit playerOutfit = new NetworkedPlayerInfo.PlayerOutfit();
            playerOutfit.Deserialize(reader);
            Outfits[key] = playerOutfit;
        }
        PlayerLevel = reader.ReadPackedUInt32();
        byte b2 = reader.ReadByte();
        Disconnected = ((b2 & 1) > 0);
        IsDead = ((b2 & 4) > 0);
        RoleType = (RoleTypes)reader.ReadUInt16();
        if (reader.ReadBoolean())
        {
            RoleWhenAlive = new RoleTypes?((RoleTypes)reader.ReadUInt16());
        }
        byte tasksCount = reader.ReadByte();
        for (int j = 0; j < (int)tasksCount; j++)
        {
            reader.ReadPackedInt32();
            reader.ReadBoolean();
        }
        FriendCode = reader.ReadString();
        Puid = reader.ReadString();
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
        writer.Write(PlayerId);
        writer.WritePacked(ClientId);
        writer.Write((byte)Outfits.Count);
        foreach (var outfit in Outfits)
        {
            writer.Write((byte)outfit.Key);
            outfit.Value.Serialize(writer);
        }
        writer.WritePacked(PlayerLevel);
        byte b = 0;
        if (Disconnected)
        {
            b |= 1;
        }
        if (IsDead)
        {
            b |= 4;
        }
        writer.Write(b);
        writer.Write((ushort)RoleType);
        writer.Write((ushort)RoleType);
        if (RoleWhenAlive != null)
        {
            writer.Write((ushort)RoleWhenAlive.Value);
        }

        writer.Write(0);
        
        writer.Write(FriendCode ?? string.Empty);
        writer.Write(Puid ?? string.Empty);
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
    }
    public string PlayerName;
    public byte PlayerId;

    public int ClientId;

    public string FriendCode;

    public string Puid;

    public RoleTypes? RoleWhenAlive;
    public bool IsImpostor
    {
        get
        {
            return RoleType == RoleTypes.Impostor || RoleType == RoleTypes.Shapeshifter || RoleType == RoleTypes.Phantom || RoleType == RoleTypes.Viper || RoleType == RoleTypes.ImpostorGhost;
        }
    }

    public Dictionary<PlayerOutfitType, NetworkedPlayerInfo.PlayerOutfit> Outfits = new ()
    {
        {
            PlayerOutfitType.Default,
            new NetworkedPlayerInfo.PlayerOutfit()
        }
    };
    public PlayerOutfit DefaultOutfit
    {
        get
        {
            return Outfits[PlayerOutfitType.Default];
        }
    }
    public uint PlayerLevel = uint.MaxValue;
    public bool Disconnected;
    public RoleBehaviour Role;
    public RoleTypes RoleType;
    public bool IsDead;
    public bool WasEjected;
    private PlayerControl _object;
    public new uint SpawnId = 11;
}
public class PlayerPhysics : InnerNetObject
{
    public PlayerPhysics()
    {
        Anticheat = new PlayerPhysicsAnticheat(this);
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
        
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
        
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
        
    }
    public new uint SpawnId = 4;
}
public class CustomNetworkTransform : InnerNetObject
{
    public CustomNetworkTransform(PlayerControl pc)
    {
        myPlayer = pc;
        Anticheat = new CustomNetworkTransformAnticheat(this);
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
        if (callId == 21)
        {
            Vector2 position = NetHelpers.ReadVector2(reader);
            ushort minSid = reader.ReadUInt16();

        }
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
        if (initialState)
        {
            writer.Write(lastSequenceId);
            NetHelpers.WriteVector2(position, writer);
            return;
        }
        if (sendQueue.Count == 0)
        {
            sendQueue.Enqueue(lastPosSent);
        }
        lastSequenceId += 1;
        writer.Write(lastSequenceId);
        ushort num = (ushort)sendQueue.Count;
        writer.WritePacked((int)num);
        foreach (Vector2 vec in sendQueue)
        {
            NetHelpers.WriteVector2(vec, writer);
            lastPosSent = vec;
        }
        sendQueue.Clear();
        lastSequenceId += (ushort)(num - 1);
        return;
    }

    public override void Deserialize(MessageReader reader, bool initialState)
    {
        incomingPosQueue.Clear();
        if (initialState)
        {
            lastSequenceId = reader.ReadUInt16();
            incomingPosQueue.Enqueue(position);
            return;
        }
        ushort num = reader.ReadUInt16();
        int num2 = reader.ReadPackedInt32();
        Vector2 value;
        if (incomingPosQueue.Count > 0)
        {
            value = incomingPosQueue.Last<Vector2>();
        }
        else
        {
            value = position;
        }
        for (int i = 0; i < num2; i++)
        {
            ushort newSid = (ushort)((int)num + i);
            Vector2 vector = NetHelpers.ReadVector2(reader);
            if (NetHelpers.SidGreaterThan(newSid, lastSequenceId))
            {
                lastSequenceId = newSid;
                //incomingPosQueue.Enqueue(vector);
                value = vector;
            }
        }
        position = value;

    }

    private PlayerControl myPlayer;

    private Queue<Vector2> sendQueue = new Queue<Vector2>();

    private Queue<Vector2> incomingPosQueue = new Queue<Vector2>();



    private ushort lastSequenceId = 0;

    private Vector2 lastPosition;

    private Vector2 lastPosSent;

    Vector2 position = new();
    public new uint SpawnId = 4;
}
public class MeetingHud : InnerNetObject
{
    public MeetingHud()
    {
        Anticheat = new MeetingHudAnticheat(this);
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
        int num = reader.ReadPackedInt32();
        playerStates = new PlayerVoteArea[num];
        for (int i = 0; i < num; i++)
        {
            var msg = reader.ReadMessage();
            var playerVoteArea = new PlayerVoteArea(msg.Tag);
            
            playerStates[i] = playerVoteArea;
        }
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
        
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
        if (callId == (byte)RpcCalls.CastVote)
        {
            var srcPlayerId = reader.ReadByte();
            var plrVoteArea = playerStates.FirstOrDefault(x => x.PlayerId == srcPlayerId);
            if (plrVoteArea != null)
            {
                plrVoteArea.DidVote = true;
            }
        }
        if (callId == (byte)RpcCalls.ClearVote)
        {
            var voterId = reader.ReadByte();
            var plrVoteArea = playerStates.FirstOrDefault(x => x.PlayerId == voterId);
            if (plrVoteArea != null)
            {
                plrVoteArea.DidVote = false;
            }
        }
    }
    public class PlayerVoteArea
    {
        public PlayerVoteArea(byte playerId)
        {
            PlayerId = playerId;
        }
        public byte PlayerId;
        public bool DidVote = false;
    }
    public PlayerVoteArea[] playerStates = new PlayerVoteArea[0];
    public new uint SpawnId = 1;
}
public class VoteBanSystem : InnerNetObject
{
    public VoteBanSystem()
    {
        Anticheat = new VoteBanSystemAnticheat(this);
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
        
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
        
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
        
    }
    public new uint SpawnId = 12;
}
public class ShipStatus : InnerNetObject
{
    public ShipStatus() 
    {
        Anticheat = new ShipStatusAnticheat(this);
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
    }
    public new uint SpawnId = 0;
}
public class SkeldShipStatus : ShipStatus
{
    public SkeldShipStatus()
    {
        SpawnId = 0;
    }
}
public class MiraShipStatus : ShipStatus
{
    public MiraShipStatus()
    {
        SpawnId = 5;
    }
}
public class PolusShipStatus : ShipStatus
{
    public PolusShipStatus()
    {
        SpawnId = 6;
    }
}
public class AirshipStatus : ShipStatus
{
    public AirshipStatus()
    {
        SpawnId = 8;
    }
}
public class FungleShipStatus : ShipStatus
{
    public FungleShipStatus()
    {
        SpawnId = 13;
    }
}
public class GameManager : InnerNetObject
{
    public GameManager()
    {
    }
    public override void HandleRpc(byte rpcCall, MessageReader reader)
    {
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
    }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
    }
    public new uint SpawnId = 10;
}
public class HnSGameManager : GameManager
{
    public HnSGameManager()
    {
        SpawnId = 9;
    }
}
public class NormalGameManager : GameManager
{
    public NormalGameManager()
    {

    }
}
public abstract class NetObjectAnticheat
{
    public abstract bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result);
}
public class PlayerControlAnticheat : NetObjectAnticheat
{
    public PlayerControlAnticheat(PlayerControl obj)
    {
        _object = obj;
    }
    public override bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result)
    {
        shouldWrite = true;
        var reader = MessageReader.Get(innerReader);
        var rpcCall = (RpcCalls)callId;
        var isOwner = _object.OwnerId == source.ClientId;
        var isHost = game.Host == source;
        if (rpcCall == RpcCalls.PlayAnimation)
        {
            if (!isOwner) return true;
            if (game.GameState != GameStates.Started) return true;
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
            if (game.GameState != GameStates.Started) return true;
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
            if (!isHost)
            {
                HasSentSetName = true;
            }
        }
        if (rpcCall == RpcCalls.CheckColor)
        {
            if (!isOwner) return true;
            if (parentTag == 5) return true;
            var colorId = reader.ReadByte();
            if (colorId < 0 || colorId > 17) return true;
            if (!isHost)
            {
                HasSentSetColor = true;
            }
        }
        if (rpcCall == RpcCalls.SetName)
        {
            HasSentSetName = true;
        }
        if (rpcCall == RpcCalls.SetColor)
        {
            HasSentSetColor = true;
        }
        if (rpcCall == RpcCalls.ReportDeadBody)
        {
            if (!isOwner) return true;
            if (game.GameState != GameStates.Started) return true;
            var deadPlayerId = reader.ReadByte();
            var deadData = game.AllPlayers.FirstOrDefault(x => x.ClientId == source.ClientId)!;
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
                chatsIn3Seconds++;
                DelayedTask.Do(3f, () => chatsIn3Seconds--);
                if (chatsIn3Seconds > 6) return true;


                shouldWrite = false;

                var resultstr = msg;
                var numMatches = Regex.Matches(resultstr, @"\d");

                if (numMatches.Count > 5)
                {
                    resultstr = Regex.Replace(resultstr, @"\d", "*");
                }

                foreach (var str in censoredWords)
                {
                    resultstr = Regex.Replace(resultstr, $@"{str}", new string('*', str.Length), RegexOptions.IgnoreCase);
                }

                result.StartMessage(2);
                result.WritePacked(_object.NetId);
                result.Write((byte)RpcCalls.SendChat);
                result.Write(resultstr);
                result.EndMessage();

                game.chatLogs.Add(source.PlayerName, msg);
            }
            catch (Exception ex)
            {
                return true;
            }
        }
        if (rpcCall == RpcCalls.SetScanner)
        {
            if (!isOwner) return true;
            if (game.GameState != GameStates.Started) return true;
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
            chatsIn3Seconds++;
            DelayedTask.Do(3f, () => chatsIn3Seconds--);
            if (chatsIn3Seconds > 6) return true;

        }
        if (rpcCall == RpcCalls.SetLevel)
        {
            if (!isOwner) return true;
            HasSentSetLevel = true;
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
            HasSentSetHatStr = true;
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
            HasSentSetSkinStr = true;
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
            HasSentSetPetStr = true;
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
            HasSentSetVisorStr = true;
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
            HasSentSetNamePlateStr = true;
        }
        if (rpcCall == RpcCalls.CheckMurder)
        {
            if (!isOwner) return true;
            if (game.GameState != GameStates.Started) return true;
            shouldWrite = false;
            try 
            {
                var targetId = reader.ReadPackedUInt32();
                var target = (game.allObjects.FirstOrDefault(x => x.NetId == targetId) as PlayerControl)!;
                var murderResult = MurderResultFlags.Succeeded;
                if (!_object.Data.IsImpostor || _object.Data.IsDead || target.Data.IsDead)
                    murderResult = MurderResultFlags.FailedError;
                if (target.IsProtected)
                    murderResult = MurderResultFlags.FailedProtected;
                if (murderResult == MurderResultFlags.Succeeded || murderResult == MurderResultFlags.FailedProtected)
                    source.PlayerProgress.AttemptKillsInGame++;
                if (murderResult == MurderResultFlags.Succeeded)
                {
                    target.Data.IsDead = true;
                    if (game.GameOptions.GameMode == GameModes.Normal || game.GameOptions.GameMode == GameModes.NormalFools)
                    {
                        var gameOptions = (game.GameOptions as NormalGameOptionsV12)!;
                        _object.SetKillCooldown(gameOptions.KillCooldown);
                    }
                    if (game.GameOptions.GameMode == GameModes.HideNSeek || game.GameOptions.GameMode == GameModes.SeekFools)
                    {
                        var gameOptions = game.GameOptions as HideNSeekGameOptionsV12;
                        _object.SetKillCooldown(1f);
                    }
                }
                var w = MessageWriter.Get(SendOption.Reliable);
                w.StartMessage(5);
                w.Write(game.GameId);
                w.StartMessage(2);
                w.WritePacked(_object.NetId);
                w.Write((byte)RpcCalls.MurderPlayer);
                w.WritePacked(targetId);
                w.Write((byte)murderResult);
                w.EndMessage();
                w.EndMessage();
                game.Broadcast(w);
                w.Recycle();
            }
            catch
            {
                return true;
            }
        }
        if (rpcCall == RpcCalls.CheckProtect)
        {
            if (!isOwner) return true;
            if (game.GameState != GameStates.Started) return true;
            if (_object.Data.RoleType != RoleTypes.GuardianAngel)
            {
                shouldWrite = false;
            }
            var role = (_object.Data.Role as GuardianAngelRole)!;
            if (role.OnCooldown)
            {
                shouldWrite = false;
            }
        }
        if (rpcCall == RpcCalls.CheckShapeshift)
        {
            if (!isOwner) return true;
            if (game.GameState != GameStates.Started) return true;
        }
        if (rpcCall == RpcCalls.RejectShapeshift)
        {
            if (!isHost) return true;
            if (game.GameState != GameStates.Started) return true;
        }
        if (rpcCall == RpcCalls.CheckZipline)
        {
            if (!isOwner) return true;
            if (game.GameState != GameStates.Started) return true;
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
            if (game.GameState != GameStates.Started) return true;
            if (game.GameOptions.MapId != (byte)MapTypes.Fungle) return true;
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
            game.GameOptions = gameOptions;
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
            var npi = game.AllPlayers.FirstOrDefault(x => x.ClientId == _object.OwnerId)!;
            npi.DefaultOutfit.PlayerName = npi.PlayerName;
            var w = MessageWriter.Get(SendOption.Reliable);
            w.StartMessage(5);
            w.Write(game.GameId);
            w.StartMessage(2);
            w.WritePacked(_object.NetId);
            w.Write((byte)RpcCalls.SetName);
            w.Write(0);
            w.Write(npi.PlayerName);
            w.EndMessage();
            w.EndMessage();
            game.Broadcast(w);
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
            if (game.GameState != GameStates.Started) return true;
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
            if (game.GameState != GameStates.Started) return true;
            var role = (_object.Data.Role as GuardianAngelRole)!;
            var targetId = reader.ReadPackedUInt32();
            var target = (game.allObjects.FirstOrDefault(x => x.NetId == targetId) as PlayerControl)!;

            target.IsProtected = true;
            var roleOptions = (game.GameOptions as NormalGameOptionsV12)!.roleOptions.GetRoleOption<GuardianAngelRoleOptionsV12>();
            DelayedTask.Do(roleOptions.ProtectionDurationSeconds,
                () => target.IsProtected = false);
            try
            {
                role.SetCooldown(roleOptions.GuardianAngelCooldown);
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
            if (game.GameState != GameStates.Started) return true;
        }
        //server authority checks
        if (rpcCall == RpcCalls.CheckVanish)
        {
            shouldWrite = false;
            if (!isOwner) return true;
            try
            {
                reader.ReadSingle();
            }
            catch
            {
                return true;
            }
            if (_object.Data.RoleType != RoleTypes.Phantom) return true;
            var phantomRole = (_object.Data.Role as PhantomRole)!;
            if (phantomRole.OnCooldown) return true;
            if (phantomRole.IsInvisible) return true;
            phantomRole.IsInvisible = true;
            var w = MessageWriter.Get(SendOption.Reliable);
            w.StartMessage(5);
            w.Write(game.GameId);
            w.StartMessage(2);
            w.WritePacked(_object.NetId);
            w.Write((byte)RpcCalls.StartVanish);
            w.EndMessage();
            w.EndMessage();
            game.Broadcast(w);
            w.Recycle();
        }
        if (rpcCall == RpcCalls.CheckAppear)
        {
            shouldWrite = false;
            if (!isOwner) return true;

            if (_object.Data.RoleType != RoleTypes.Phantom) return true;
            var phantomRole = _object.Data.Role as PhantomRole;
            if (!phantomRole.IsInvisible) return true;
            phantomRole.IsInvisible = false;
            float cooldown = 1f;
            {
                if (game.GameOptions.GameMode == GameModes.Normal || game.GameOptions.GameMode == GameModes.NormalFools)
                {
                    cooldown = (game.GameOptions as NormalGameOptionsV12).roleOptions.GetRoleOption<PhantomRoleOptionsV12>().PhantomCooldown; //((GameOptions as NormalGameOptionsV12)!.roleOptions.roles[RoleTypes.Phantom].RoleOptions as PhantomRoleOptionsV12)!.PhantomCooldown;
                }
            }
            phantomRole.SetCooldown(cooldown);
            try
            {
                var animate = reader.ReadBoolean();
                var w = MessageWriter.Get(SendOption.Reliable);
                w.StartMessage(5);
                w.Write(game.GameId);
                w.StartMessage(2);
                w.WritePacked(_object.NetId);
                w.Write((byte)RpcCalls.StartAppear);
                w.Write(animate);
                w.EndMessage();
                w.EndMessage();
                game.Broadcast(w);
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
        return false;
    }
    public bool HasSentSetColor = false;
    public bool HasSentSetName = false;
    public bool HasSentSetLevel = false;
    public bool HasSentSetHatStr = false;
    public bool HasSentSetSkinStr = false;
    public bool HasSentSetVisorStr = false;
    public bool HasSentSetPetStr = false;
    public bool HasSentSetNamePlateStr = false;
    public int chatsIn3Seconds = 0;
    public PlayerControl _object;
    public string[] censoredWords = [ // pls someone add more for me i dont wanna do research for ts
        "nigger",
        "nigg",
        "faggot",
        "fag",
        "fg",
        "speed",
        "fuck",
        "fucking",
        "sex",
        "discord",
        ".com",
        ".net",
        ".xyz",
        ".org",
        ".gg",
        "kys",
        "dih",
        "dick",
        "pussy",
        ];
}
public class PlayerPhysicsAnticheat : NetObjectAnticheat
{
    public PlayerPhysicsAnticheat(PlayerPhysics obj)
    {
        _object = obj;
    }
    public override bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result)
    {
        shouldWrite = true;
        var reader = MessageReader.Get(innerReader);
        var rpcCall = (RpcCalls)callId;
        var isOwner = _object.OwnerId == source.ClientId;
        var isHost = game.Host == source;
        var obj = _object;
        if (rpcCall == RpcCalls.EnterVent || rpcCall == RpcCalls.ExitVent)
        {
            if (!isOwner) return true;
            if (game.GameState != GameStates.Started) return true;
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
        if (rpcCall == RpcCalls.BootFromVent)
        {
            if (!isHost) return true;
        }
        return false;
    }
    public PlayerPhysics _object;
}
public class CustomNetworkTransformAnticheat : NetObjectAnticheat
{
    public CustomNetworkTransformAnticheat(CustomNetworkTransform obj)
    {
        _object = obj;
    }
    public override bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result)
    {
        shouldWrite = true;
        var reader = MessageReader.Get(innerReader);
        var rpcCall = (RpcCalls)callId;
        var isOwner = _object.OwnerId == source.ClientId;
        var isHost = game.Host == source;
        var obj = _object;
        if (rpcCall == RpcCalls.SnapTo)
        {
            if (!isOwner) return true;
        }
        return false;
    }
    public CustomNetworkTransform _object;
}
public class VoteBanSystemAnticheat : NetObjectAnticheat
{
    public VoteBanSystemAnticheat(VoteBanSystem obj)
    {
        _object = obj;
    }
    public override bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result)
    {
        shouldWrite = true;
        var reader = MessageReader.Get(innerReader);
        var rpcCall = (RpcCalls)callId;
        var isOwner = _object.OwnerId == source.ClientId;
        var isHost = game.Host == source;
        var obj = _object;
        if (rpcCall == RpcCalls.AddVote)
        {
            if (reader.Position == reader.Length) return true;
            var srcId = reader.ReadInt32();
            if (srcId != source.ClientId) return true;
        }
        return false;
    }
    public VoteBanSystem _object;
}
public class NetworkedPlayerInfoAnticheat : NetObjectAnticheat
{
    public NetworkedPlayerInfoAnticheat(NetworkedPlayerInfo obj)
    {
        _object = obj;
    }
    public override bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result)
    {
        shouldWrite = true;
        var reader = MessageReader.Get(innerReader);
        var rpcCall = (RpcCalls)callId;
        var isOwner = _object.OwnerId == source.ClientId;
        var isHost = game.Host == source;
        var obj = _object;
        if (rpcCall == RpcCalls.SetTasks)
        {
            if (!isHost) return true;
        }
        return false;
    }
    public NetworkedPlayerInfo _object;
}
public class LobbyBehaviourAnticheat : NetObjectAnticheat
{
    public LobbyBehaviourAnticheat(LobbyBehaviour obj)
    {
        _object = obj;
    }
    public override bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result)
    {
        shouldWrite = true;
        var reader = MessageReader.Get(innerReader);
        var rpcCall = (RpcCalls)callId;
        var isOwner = _object.OwnerId == source.ClientId;
        var isHost = game.Host == source;
        var obj = _object;
        if (rpcCall == RpcCalls.LobbyTimeExpiring)
        {
            return true;
        }
        if (rpcCall == RpcCalls.ExtendLobbyTimer)
        {
            shouldWrite = false;
            var extensionId = reader.ReadPackedInt32();
            if (game.ExtensionAvailable)
            {
                if (game.finalExpireTimer == null)
                {
                    var w2 = MessageWriter.Get(SendOption.Reliable);
                    w2.StartMessage(6);
                    w2.Write(game.GameId);
                    w2.WritePacked(source.ClientId);
                    w2.StartMessage(2);
                    w2.WritePacked(obj.NetId);
                    w2.Write((byte)RpcCalls.ExtendLobbyTimer);
                    w2.WritePacked(extensionId);
                    w2.Write(false);
                    w2.Write((byte)ExtensionFailureReasons.OutOfExtensionThreshold);
                    w2.EndMessage();
                    w2.EndMessage();
                    InnerNetServer.Instance.SendTo(w2, source);
                    w2.Recycle();
                    return false;
                }
                if (extensionId < game.ExtensionId)
                {
                    var w3 = MessageWriter.Get(SendOption.Reliable);
                    w3.StartMessage(6);
                    w3.Write(game.GameId);
                    w3.WritePacked(source.ClientId);
                    w3.StartMessage(2);
                    w3.WritePacked(obj.NetId);
                    w3.Write((byte)RpcCalls.ExtendLobbyTimer);
                    w3.WritePacked(extensionId);
                    w3.Write(false);
                    w3.Write((byte)ExtensionFailureReasons.WrongExtensionId);
                    w3.EndMessage();
                    w3.EndMessage();
                    InnerNetServer.Instance.SendTo(w3, source);
                    w3.Recycle();
                    return false;
                }
                game.ExtensionAvailable = false;
                game.finalExpireTimer.Dispose();
                game.ExtensionId++;
                game.SetupLobbyExpire(3f * 60f, false);
                var w = MessageWriter.Get(SendOption.Reliable);
                w.StartMessage(5);
                w.Write(game.GameId);
                w.StartMessage(2);
                w.WritePacked(obj.NetId);
                w.Write((byte)RpcCalls.ExtendLobbyTimer);
                w.WritePacked(extensionId);
                w.Write(true);
                w.EndMessage();
                w.EndMessage();
                game.Broadcast(w);
                w.Recycle();
            }
            else
            {
                var w = MessageWriter.Get(SendOption.Reliable);
                w.StartMessage(6);
                w.Write(game.GameId);
                w.WritePacked(source.ClientId);
                w.StartMessage(2);
                w.WritePacked(obj.NetId);
                w.Write((byte)RpcCalls.ExtendLobbyTimer);
                w.WritePacked(extensionId);
                w.Write(false);
                w.Write((byte)ExtensionFailureReasons.NoExtensionAvailable);
                w.EndMessage();
                w.EndMessage();
                InnerNetServer.Instance.SendTo(w, source);
                w.Recycle();
            }
        }
        return false;
    }
    public LobbyBehaviour _object;
}
public class MeetingHudAnticheat : NetObjectAnticheat
{
    public MeetingHudAnticheat(MeetingHud obj)
    {
        _object = obj;
    }
    public override bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result)
    {
        shouldWrite = true;
        var reader = MessageReader.Get(innerReader);
        var rpcCall = (RpcCalls)callId;
        var isOwner = _object.OwnerId == source.ClientId;
        var isHost = game.Host == source;
        var obj = _object as MeetingHud;
        if (rpcCall == RpcCalls.CastVote || rpcCall == RpcCalls.QueueOverruleVotes)
        {
            try
            {
                var srcPlayerId = reader.ReadByte();
                var srcPlayerInfo = game.AllPlayers.FirstOrDefault(x => x.ClientId == source.ClientId)!;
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
                    w.Write(game.GameId);
                    w.StartMessage(2);
                    w.WritePacked(obj.NetId);
                    w.Write((byte)RpcCalls.QueueOverruleVotes);
                    w.Write(srcPlayerId);
                    w.Write(targetPlrId);
                    w.Write(overruleNonce);
                    w.EndMessage();
                    w.EndMessage();
                    game.Broadcast(w);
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
        return false;
    }
    public MeetingHud _object;
}
public class ShipStatusAnticheat : NetObjectAnticheat
{
    public ShipStatusAnticheat(ShipStatus obj)
    {
        _object = obj;
    }
    public override bool RpcAntiCheatCheck(Game game, Player source, SendOption sendOption, byte parentTag, MessageReader innerReader, byte callId, Player sendTarget, out bool shouldWrite, MessageWriter result)
    {
        shouldWrite = true;
        var reader = MessageReader.Get(innerReader);
        var rpcCall = (RpcCalls)callId;
        var isOwner = _object.OwnerId == source.ClientId;
        var isHost = game.Host == source;
        var obj = _object;
        if (rpcCall == RpcCalls.SpiritGuideMessage)
        {
            var playerControl = source.Character;
            var role = (playerControl.Data.Role as SpiritGuideRole)!;
            if (parentTag != 6) return true;
            if (role == null) return true;
            if (role.OnCooldown) return true;
            var array = reader.ReadBytesAndSize();
            if (array.Length < 1 || array.Length > 3) return true;
            role.SetCooldown((game.GameOptions as NormalGameOptionsV12)!.roleOptions.GetRoleOption<SpiritGuideRoleOptionsV12>().SpiritGuideCooldownSeconds);
        }
        return false;
    }
    public ShipStatus _object;
}