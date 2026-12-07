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
using static Impostor.Api.Net.Inner.Objects.IInnerMeetingHud;
public abstract class InnerNetObject
{
    public InnerNetObject(uint spawnId)
    {
        SpawnId = spawnId;
    }
    public abstract void Deserialize(MessageReader reader, bool initialState);
    public abstract void Serialize(MessageWriter writer, bool initialState);
    public abstract void HandleRpc(byte callId, MessageReader reader);
    public uint SpawnId;
    public int OwnerId;
    public uint NetId;
}
public class NullNetObject : InnerNetObject
{
    public NullNetObject() : base(uint.MaxValue)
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
}
public class LobbyBehaviour : InnerNetObject
{
    public LobbyBehaviour() : base(2)
    {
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
}
public class PlayerControl : InnerNetObject
{
    public PlayerControl() : base(4) 
    {
        MyPhysics = new();
        NetTransform = new(this);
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
            Console.WriteLine((RoleTypes)roleType);
        }
    }
    public void SetKillCooldown(float cooldown)
    {
        cooldowns.Murder = true;
        new Timer((_) => cooldowns.Murder = false, null, (int)(cooldown / 1.1f) * 1000, -1);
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
}
public class NetworkedPlayerInfo : InnerNetObject
{
    public NetworkedPlayerInfo() : base(11)
    {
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

        private const string MISSING_COSMETIC_ID = "missing";

        public int ColorId = -1;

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
}
public class PlayerPhysics : InnerNetObject
{
    public PlayerPhysics() : base(4)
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
}
public class CustomNetworkTransform : InnerNetObject
{
    public CustomNetworkTransform(PlayerControl pc) : base(4)
    {
        myPlayer = pc;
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
}
public class MeetingHud : InnerNetObject
{
    public MeetingHud() : base(1) { }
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
}
public class VoteBanSystem : InnerNetObject
{
    public VoteBanSystem() : base(12)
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
}
public class ShipStatus : InnerNetObject
{
    public ShipStatus() : base(0) { }
    public override void Deserialize(MessageReader reader, bool initialState)
    {
    }
    public override void HandleRpc(byte callId, MessageReader reader)
    {
    }
    public override void Serialize(MessageWriter writer, bool initialState)
    {
    }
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
    public GameManager() : base(10)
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