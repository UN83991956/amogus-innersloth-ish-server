using System.Net.WebSockets;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

class Program
{
    static void OnExit()
    {
        var games = InnerNetServer.Instance.games;
        lock (games)
        {
            foreach (var game in InnerNetServer.Instance.games.ToArray())
            {
                game.Dispose();
            }
        }
        ProgressionManager.Instance.SaveToFile();
        AdminManager.Instance.SaveToFile();
    }
    static void Main()
    {
        Console.CancelKeyPress += (_, _) => OnExit();
        AppDomain.CurrentDomain.UnhandledException += (_, _) => OnExit();
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            OnExit();
        };
        try
        {
            File.Open("cfg.json", FileMode.Open).Close();
        }
        catch
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("server.cfg.json");
            if (stream != null)
            {
                var cfgFile = File.Create("cfg.json");
                stream.CopyTo(cfgFile);
                cfgFile.Close();
            }
            else
            {
                Console.WriteLine("error: no cfg!!");
            }
        }
        var json = JsonDocument.Parse(File.ReadAllText("cfg.json"));
        var rootElement = json.RootElement;
        Settings.ServerIp = rootElement.GetProperty("ServerIp").GetString()!;
        Settings.HttpPrefix = rootElement.GetProperty("HttpPrefix").GetString()!;
        Settings.Port = rootElement.GetProperty("Port").GetUInt16();
        Console.WriteLine($"Server Ip: {Settings.ServerIp}\nHttp Prefix: {Settings.HttpPrefix}\nPort: {Settings.Port}");
        //new AuthManager();
        new InnerNetServer();
        new ProgressionManager();
        HttpManager.Start();
    }
}