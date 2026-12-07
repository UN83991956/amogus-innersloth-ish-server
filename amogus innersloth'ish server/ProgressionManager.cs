using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

public class ProgressionManager
{
    public ProgressionManager()
    {
        Instance = this;
        Start();
    }
    public void Start()
    {
        Console.WriteLine("ProgressionManager.Start()");
        string jsonString = "";
        try
        {
            jsonString = File.ReadAllText("playerProgress.json");
        }
        catch
        {
            Console.WriteLine("playerProgress.json not found");
        }
        if (jsonString == "")
        {
            jsonString = SaveToFile();
        }
        var list = JsonSerializer.Deserialize<List<PlayerProgress>>(jsonString, new JsonSerializerOptions { IncludeFields = true })!;
        playerProgresses = list;
    }
    public string SaveToFile()
    {
        var json = JsonSerializer.Serialize(playerProgresses, new JsonSerializerOptions { IncludeFields = true });
        File.WriteAllText("playerProgress.json", json);
        return json;
    }
    public PlayerProgress GetPlayerProgressFromAddress(string address)
    {
        var playerProgress = playerProgresses.FirstOrDefault(p => p.Address == address);
        if (playerProgress == null)
        {
            playerProgress = new PlayerProgress(address);
            playerProgresses.Add(playerProgress);
        }
        return playerProgress;
    }
    public List<PlayerProgress> playerProgresses = new();
    public static ProgressionManager Instance;
}
