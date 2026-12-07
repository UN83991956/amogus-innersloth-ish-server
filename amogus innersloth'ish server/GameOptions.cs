using Hazel;
using Impostor.Api.Innersloth;
using Impostor.Api.Innersloth.GameOptions.RoleOptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;

public interface IGameOptions
{
    GameModes GameMode { get; }
    byte Version { get; }
    int MaxPlayers { get; }
    byte MapId { get; }
    int NumImpostors { get; }
    bool IsDefaults { get; }
}
public interface IRoleOptionsCollection
{
}

public class NormalGameOptionsV12 : IGameOptions
{
    public GameModes GameMode { get; private set; } = GameModes.Normal;
    public byte Version { 
        get
        {
            return 12;
        }
    }
    public int MaxPlayers { get; set; } = 10;

    public byte MapId { get; set; }
    public int NumImpostors { get; set; } = 1;
    public bool IsDefaults { get; set; } = true;
    public float PlayerSpeedMod = 1f;
	public bool AnonymousVotes;
	public bool VisualTasks = true;
	public bool ConfirmImpostor = true;
	public int VotingTime = 120;
	public int DiscussionTime = 15;
	public int KillDistance = 1;
	public float KillCooldown = 15f;
    public RoleOptionsCollectionV12 roleOptions;
    public static NormalGameOptionsV12 Deserialize(MessageReader reader, bool isAprilFoolsMode)
    {
        try
        {
            NormalGameOptionsV12 normalGameOptions = new();
            reader.ReadByte();
            reader.ReadByte();
            normalGameOptions.MaxPlayers = reader.ReadByte();
            reader.ReadUInt32();
            normalGameOptions.MapId = reader.ReadByte();
            normalGameOptions.PlayerSpeedMod = reader.ReadSingle();
            reader.ReadSingle();
            reader.ReadSingle();
            normalGameOptions.KillCooldown = reader.ReadSingle();
            reader.ReadByte();
            reader.ReadByte();
            reader.ReadByte();
            reader.ReadInt32();
            normalGameOptions.NumImpostors = reader.ReadByte();
            normalGameOptions.KillDistance = reader.ReadByte();
            normalGameOptions.DiscussionTime = reader.ReadInt32();
            normalGameOptions.VotingTime = reader.ReadInt32();
            normalGameOptions.IsDefaults = reader.ReadBoolean();
            reader.ReadByte();
            normalGameOptions.ConfirmImpostor = reader.ReadBoolean();
            normalGameOptions.VisualTasks = reader.ReadBoolean();
            normalGameOptions.AnonymousVotes = reader.ReadBoolean();
            reader.ReadByte();
            reader.ReadByte();
            normalGameOptions.roleOptions = RoleOptionsCollectionV12.Deserialize(reader);
            return normalGameOptions;
        }
        catch (Exception ex)
        {
        }
        return null;
    }
}
public class HideNSeekGameOptionsV12 : IGameOptions
{
    public byte Version
    {
        get
        {
            return 12;
        }
    }
    public GameModes GameMode { get; private set; } = GameModes.HideNSeek;
    public int MaxPlayers { get; set; } = 15;
    public byte MapId { get; set; }
    public bool IsDefaults { get; set; } = true;
    public int NumImpostors { get; private set; } = 1;
	public float PlayerSpeedMod = 1f;
	public float EscapeTime = 200f;
	public float FinalCountdownTime = 50f;
	public int CrewmateVentUses = 1;
    public static HideNSeekGameOptionsV12 Deserialize(MessageReader reader, bool isAprilFoolsMode)
    {
        try
        {
            HideNSeekGameOptionsV12 hideNSeekGameOptionsV = new();
            reader.ReadByte();
            reader.ReadByte();
            hideNSeekGameOptionsV.MaxPlayers = (int)reader.ReadByte();
            reader.ReadUInt32();
            hideNSeekGameOptionsV.MapId = reader.ReadByte();
            hideNSeekGameOptionsV.PlayerSpeedMod = reader.ReadSingle();
            reader.ReadSingle();
            reader.ReadSingle();
            reader.ReadByte();
            reader.ReadByte();
            reader.ReadByte();
            hideNSeekGameOptionsV.IsDefaults = reader.ReadBoolean();
            hideNSeekGameOptionsV.CrewmateVentUses = reader.ReadInt32();
            hideNSeekGameOptionsV.EscapeTime = reader.ReadSingle();
            reader.ReadSingle();
            reader.ReadSingle();
            reader.ReadBoolean();
            reader.ReadBoolean();
            hideNSeekGameOptionsV.FinalCountdownTime = reader.ReadSingle();
            reader.ReadSingle();
            reader.ReadBoolean();
            reader.ReadBoolean();
            reader.ReadInt32();
            reader.ReadSingle();
            reader.ReadSingle();
            reader.ReadByte();
            return hideNSeekGameOptionsV;
        }
        catch (Exception ex)
        {
        }
        return null;
    }
}
public static class GameOptionsFactory
{
    public static IGameOptions FromNetworkMessageWithSize(MessageReader reader)
    {
        int num = (int)reader.ReadPackedUInt32();
        byte b = reader.ReadByte();
        IGameOptions result = DeserializeByVersion(reader, b);
        if (b < 7)
        {
            reader.Position = reader.Position + num - 1;
        }
        return result;
    }
    private static IGameOptions DeserializeByVersion(MessageReader reader, byte version)
    {   
        if (version < 7)
        {
            return null;
        }
        return DeserializeModularByVersion(reader, version);
    }

    private static IGameOptions DeserializeModularByVersion(MessageReader reader, byte version)
    {
        MessageReader messageReader = reader.ReadMessage();
        GameModes gameModes = (GameModes)messageReader.ReadByte();
        bool isAprilFoolsMode = gameModes == GameModes.NormalFools || gameModes == GameModes.SeekFools;
        switch (gameModes)
        {
            case GameModes.Normal:
            case GameModes.NormalFools:
                return NormalGameOptionsV12.Deserialize(messageReader, isAprilFoolsMode);
            case GameModes.HideNSeek:
            case GameModes.SeekFools:
                return HideNSeekGameOptionsV12.Deserialize(messageReader, isAprilFoolsMode);
            default:
                return null;
        }
    }
}
// im a lazy fat fuck im not doing allat

public interface IRoleOptions
{
    RoleTypes Type { get; }

    void Serialize(MessageWriter writer);

    void Deserialize(MessageReader reader);
}
public class ScientistRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Scientist;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)ScientistCooldown);
        writer.Write((byte)ScientistBatteryCharge);
    }

    public void Deserialize(MessageReader reader)
    {
        this.ScientistCooldown = (float)reader.ReadByte();
        this.ScientistBatteryCharge = (float)reader.ReadByte();
    }
    public float ScientistCooldown = 15f;

    public float ScientistBatteryCharge = 5f;
}
public class EngineerRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Engineer;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)EngineerCooldown);
        writer.Write((byte)EngineerInVentMaxTime);
    }

    public void Deserialize(MessageReader reader)
    {
        this.EngineerCooldown = reader.ReadByte();
        this.EngineerInVentMaxTime = reader.ReadByte();
    }

    public float EngineerCooldown = 30f;

    public float EngineerInVentMaxTime = 15f;
}
public class GuardianAngelRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.GuardianAngel;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)this.GuardianAngelCooldown);
        writer.Write((byte)this.ProtectionDurationSeconds);
        writer.Write(this.ImpostorsCanSeeProtect);
    }

    public void Deserialize(MessageReader reader)
    {
        this.GuardianAngelCooldown = (float)reader.ReadByte();
        this.ProtectionDurationSeconds = (float)reader.ReadByte();
        this.ImpostorsCanSeeProtect = reader.ReadBoolean();
    }
    public float GuardianAngelCooldown = 60f;

    public float ProtectionDurationSeconds = 10f;

    public bool ImpostorsCanSeeProtect;
}
public class ShapeshifterRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Shapeshifter;

    public void Serialize(MessageWriter writer)
    {
        writer.Write(ShapeshifterLeaveSkin);
        writer.Write((byte)ShapeshifterCooldown);
        writer.Write((byte)ShapeshifterDuration);
    }

    public void Deserialize(MessageReader reader)
    {
        ShapeshifterLeaveSkin = reader.ReadBoolean();
        ShapeshifterCooldown = (float)reader.ReadByte();
        ShapeshifterDuration = (float)reader.ReadByte();
    }
    public bool ShapeshifterLeaveSkin;

    public float ShapeshifterCooldown = 10f;

    public float ShapeshifterDuration = 8f;
}
public class NoisemakerRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Noisemaker;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)this.NoisemakerAlertDuration);
        writer.Write(this.NoisemakerImpostorAlert);
    }

    public void Deserialize(MessageReader reader)
    {
        this.NoisemakerAlertDuration = (float)reader.ReadByte();
        this.NoisemakerImpostorAlert = reader.ReadBoolean();
    }
    public bool NoisemakerImpostorAlert = true;

    public float NoisemakerAlertDuration = 10f;
}
public class PhantomRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Phantom;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)this.PhantomCooldown);
        writer.Write((byte)this.PhantomDuration);
    }

    public void Deserialize(MessageReader reader)
    {
        this.PhantomCooldown = (float)reader.ReadByte();
        this.PhantomDuration = (float)reader.ReadByte();
    }

    public float PhantomCooldown = 15f;

    public float PhantomDuration = 30f;
}
public class TrackerRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Tracker;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)this.TrackerCooldown);
        writer.Write((byte)this.TrackerDuration);
        writer.Write((byte)this.TrackerDelay);
    }

    public void Deserialize(MessageReader reader)
    {
        this.TrackerCooldown = (float)reader.ReadByte();
        this.TrackerDuration = (float)reader.ReadByte();
        this.TrackerDelay = (float)reader.ReadByte();
    }
    public float TrackerCooldown = 15f;

    public float TrackerDuration = 30f;

    public float TrackerDelay = 1f;
}
public class DetectiveRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Detective;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)this.DetectiveSuspectLimit);
    }

    public void Deserialize(MessageReader reader)
    {
        this.DetectiveSuspectLimit = (float)reader.ReadByte();
    }
    public float DetectiveSuspectLimit = 3f;
}
public class ViperRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Viper;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)this.ViperDissolveTime);
    }

    public void Deserialize(MessageReader reader)
    {
        this.ViperDissolveTime = (float)reader.ReadByte();
    }
    public float ViperDissolveTime = 15f;
}
public class JudgeRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.Judge;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)this.JudgeTaskRequirementPercentage);
    }

    public void Deserialize(MessageReader reader)
    {
        this.JudgeTaskRequirementPercentage = (float)reader.ReadByte();
    }
    public float JudgeTaskRequirementPercentage = 50f;
}
public class SpiritGuideRoleOptionsV12 : IRoleOptions
{
    public RoleTypes Type { get; } = RoleTypes.SpiritGuide;

    public void Serialize(MessageWriter writer)
    {
        writer.Write((byte)this.SpiritGuideCooldownSeconds);
    }

    public void Deserialize(MessageReader reader)
    {
        this.SpiritGuideCooldownSeconds = (float)reader.ReadByte();
    }
    public float SpiritGuideCooldownSeconds = 20f;
}
public class RoleDataV12
{
    public RoleTypes Type { get; }

    public IRoleOptions RoleOptions { get; }

    public RoleRate Rate { get; set; }

    public RoleDataV12(IRoleOptions roleOptions, RoleRate rate)
    {
        this.Type = roleOptions.Type;
        this.RoleOptions = roleOptions;
        this.Rate = rate;
    }

    public RoleDataV12(RoleTypes type)
    {
        this.Type = type;
        switch (this.Type)
        {
            case RoleTypes.Scientist:
                this.RoleOptions = new ScientistRoleOptionsV12();
                return;
            case RoleTypes.Engineer:
                this.RoleOptions = new EngineerRoleOptionsV12();
                return;
            case RoleTypes.GuardianAngel:
                this.RoleOptions = new GuardianAngelRoleOptionsV12();
                return;
            case RoleTypes.Shapeshifter:
                this.RoleOptions = new ShapeshifterRoleOptionsV12();
                return;
            case RoleTypes.CrewmateGhost:
            case RoleTypes.ImpostorGhost:
            case (RoleTypes)11:
            case (RoleTypes)13:
            case (RoleTypes)14:
            case (RoleTypes)15:
            case (RoleTypes)16:
            case (RoleTypes)17:
            case (RoleTypes)20:
                break;
            case RoleTypes.Noisemaker:
                this.RoleOptions = new NoisemakerRoleOptionsV12();
                return;
            case RoleTypes.Phantom:
                this.RoleOptions = new PhantomRoleOptionsV12();
                return;
            case RoleTypes.Tracker:
                this.RoleOptions = new TrackerRoleOptionsV12();
                return;
            case RoleTypes.Detective:
                this.RoleOptions = new DetectiveRoleOptionsV12();
                return;
            case RoleTypes.Viper:
                this.RoleOptions = new ViperRoleOptionsV12();
                return;
            case RoleTypes.Judge:
                this.RoleOptions = new JudgeRoleOptionsV12();
                return;
            case RoleTypes.SpiritGuide:
                this.RoleOptions = new SpiritGuideRoleOptionsV12();
                break;
            default:
                return;
        }
    }
}
public class RoleOptionsCollectionV12 : IRoleOptionsCollection
{
    public static RoleOptionsCollectionV12 Deserialize(MessageReader reader)
    {
        RoleOptionsCollectionV12 roleOptionsCollection = new RoleOptionsCollectionV12();
        int num = reader.ReadPackedInt32();
        for (int i = 0; i < num; i++)
        {
            RoleTypes roleType = (RoleTypes)reader.ReadInt16();
            RoleRate rate = new RoleRate
            {
                MaxCount = reader.ReadByte(),
                Chance = reader.ReadByte()
            };
            RoleDataV12 roleData = new RoleDataV12(roleType);
            roleData.Rate = rate;
            MessageReader reader2 = reader.ReadMessage();
            IRoleOptions roleOptions = roleData.RoleOptions;
            if (roleOptions != null)
            {
                roleOptions.Deserialize(reader2);
            }
            roleOptionsCollection.roles[roleType] = roleData;
        }
        return roleOptionsCollection;
    }
    public T GetRoleOption<T>() where T : class
    {
        IRoleOptions roleOptions = null;
        foreach (var roleData in roles)
        {
            var roleOpt = roleData.Value.RoleOptions;
            if (roleOpt as T != null)
            {
                roleOptions = roleOpt;
                break;
            }
        }
        return roleOptions as T;
    }
    public readonly Dictionary<RoleTypes, RoleDataV12> roles = new Dictionary<RoleTypes, RoleDataV12>();
}