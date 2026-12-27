using Impostor.Api.Innersloth;
using System.Net.WebSockets;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

class Program
{
    static bool _onExit = false;
    static void OnExit()
    {
        if (_onExit) return;
        _onExit = true;
        foreach (var game in InnerNetServer.Instance.games.ToArray())
        {
            try
            {
                game.Dispose();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                Thread.Sleep(4000);
            }
        }
        
        ProgressionManager.Instance.SaveToFile();
        AdminManager.Instance.SaveToFile();
        Console.WriteLine("bye bye");
        Thread.Sleep(1000);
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
        Settings.Port = rootElement.GetProperty("Port").GetUInt16();
        Settings.HttpPrefix = rootElement.GetProperty("HttpPrefix").GetString()!;
        Console.WriteLine($"Server Ip: {Settings.ServerIp}\nHttp Prefix: {Settings.HttpPrefix}\nPort: {Settings.Port}");
        //new AuthManager();
        new InnerNetServer();
        new ProgressionManager();
        HttpManager.Start();
    }
}