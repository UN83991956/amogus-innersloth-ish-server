using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.Marshalling;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

public static class Settings
{
    static Settings()
    {
        string address = _cachedAddress;
        if (address == "")
        {
            Task.Run(async () =>
            {
                using (HttpClient client = new HttpClient())
                {
                    try
                    {
                        Console.WriteLine($"ip {realaddressomg}");
                        var response = await client.GetAsync("https://api.ipify.org?format=json");

                        string jsonResponse = await response.Content.ReadAsStringAsync();
                        var jsonObject = JsonObject.Parse(jsonResponse);

                        _cachedAddress = "http://"+jsonObject["ip"].ToString() + "/";
                        Console.WriteLine($"public ip {realaddressomg}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("Error: " + ex.Message);
                    }
                }
            });
        }
    }
    public static string HttpPrefix = "";
    static string _cachedAddress = "";
    public static string realaddressomg
    {
        get
        {
            if (HttpPrefix.StartsWith("http://+"))
                return _cachedAddress;
            return HttpPrefix;
        }
    }
    public static string ServerIp = "";
    public static ushort Port = 22023;
}