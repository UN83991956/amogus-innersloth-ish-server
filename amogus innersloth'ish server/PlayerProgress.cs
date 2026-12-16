using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

public class PlayerProgress
{
    public PlayerProgress(string address)
    {
        Address = address;
    }
    public static PlayerProgress? DeserializeJson(string jsonString)
    {
        var result = JsonSerializer.Deserialize<PlayerProgress>(jsonString);
        if (result == null)
        {
            Console.WriteLine("error while deserializing PlayerProgress");
            return null;
        }
        return result;
    }
    public string SerializeJson()
    {
        return JsonSerializer.Serialize(this, new JsonSerializerOptions()
        {
            IncludeFields = true,
        });
    }
    public int Level = 1;
    public int XP = 0;
    public string Address = "";
    [JsonIgnore]
    public int RequiredXpToLevelUp
    {
        get
        {
            return 100 + (35 * (Level - 1) - (1 * ((Level - 1) % 5))); //i dont really know if theres a better way and more accurate for this pls help
        }
    }

    [JsonIgnore]
    public uint AttemptKillsInGame = 0;

    [JsonIgnore]
    public InnerNetServer.Player Player;
}