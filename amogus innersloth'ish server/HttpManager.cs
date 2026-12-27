using Impostor.Api.Innersloth;
using Impostor.Api.Net;
using Microsoft.VisualBasic;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq.Expressions;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.WebSockets;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Web;

public static class HttpManager 
{
    class AddressTotalRequests
    {
        public AddressTotalRequests(string address)
        {
            Address = address;
        }
        public void AddUp()
        {
            RequestsPerMinute++;
            DelayedTask.Do(60f, () => {
                RequestsPerMinute--;
            });
        }
        public string Address;
        public ulong RequestsPerMinute = 0;
        public bool IsRatelimited => RequestsPerMinute >= 50;
        public static List<AddressTotalRequests> erm = new();
    }
    public static async Task HandleRequest(HttpListenerContext context, HttpListenerRequest request, HttpListenerResponse response)
    {
        try {
            var address = request.RemoteEndPoint.Address.ToString();
            void FinishResponse(string responseStr, int status = 200)
            {
                byte[] buffer = System.Text.Encoding.UTF8.GetBytes(responseStr);
                response.ContentLength64 = buffer.Length;
                response.StatusCode = status;
                Stream output = response.OutputStream;
                output.Write(buffer, 0, buffer.Length);
                output.Close();
            }
            void RateLimit()
            {
                FinishResponse("too many requests", 429);
            }
            var thing = AddressTotalRequests.erm.FirstOrDefault(x => x.Address == address);
            if (thing == null)
            {
                thing = new(address);
                AddressTotalRequests.erm.Add(thing);
            }
            if (thing.IsRatelimited)
            {
                RateLimit();
                return;
            }
            
            thing.AddUp();
            var url = request.RawUrl!;
            var method = request.HttpMethod;
            if (url.StartsWith("/admin") && method == "GET")
            {
                string responseString;

                if (url.StartsWith("/admin/reports"))
                {
                    var ending = url.Replace("/admin/reports", "");
                    if (ending.StartsWith("/id/"))
                    {
                        var idStr = ending.Replace("/id/", "");
                        var didParse = ulong.TryParse(idStr, out var parsedId);

                        if (!didParse)
                        {
                            FinishResponse("bad request", 400);
                            return;
                        }

                        responseString = File.ReadAllText("Pages\\reportIndexPage.html");

                        FinishResponse(responseString);
                        return;
                    }
                    responseString = File.ReadAllText("Pages\\reportPage.html");

                    FinishResponse(responseString);
                }
                else
                {
                    FinishResponse("404 not found omg!", 404);
                }
            }
            else if (url == "/api/reports" && method == "GET")
            {
                var authorization = request.Headers["Authorization"]!;
                if (authorization == null)
                {
                    FinishResponse("bad request", 400);
                    return;
                }
                var account = AdminManager.Instance.AdminAccounts.FirstOrDefault(x => x.Base64ed == authorization);
                if (account == null)
                {
                    FinishResponse("forbidden", 403);
                    return;
                }

                FinishResponse(JsonSerializer.Serialize(AdminManager.Instance.Reports, new JsonSerializerOptions { IncludeFields = true }));
                return;
            }
            else if (url.StartsWith("/api/report/") && method == "GET")
            {
                var authorization = request.Headers["Authorization"]!;
                if (authorization == null)
                {
                    FinishResponse("bad request", 400);
                    return;
                }
                var account = AdminManager.Instance.AdminAccounts.FirstOrDefault(x => x.Base64ed == authorization);
                if (account == null)
                {
                    FinishResponse("forbidden", 403);
                    return;
                }
                var succeed = uint.TryParse(url.Replace("/api/report/", "").Replace("/", ""), out var id);
                if (!succeed)
                {
                    FinishResponse("bad request", 400);
                    return;
                }
                var report = AdminManager.Instance.Reports.FirstOrDefault(x => x.Id == id);
                if (report != null)
                {
                    FinishResponse(JsonSerializer.Serialize(report, new JsonSerializerOptions { IncludeFields = true }));
                }
                return;
            }
            else if (url.StartsWith("/api/ban") && method == "POST")
            {
                var authorization = request.Headers["Authorization"]!;
                if (authorization == null)
                {
                    FinishResponse("bad request", 400);
                    return;
                }
                var account = AdminManager.Instance.AdminAccounts.FirstOrDefault(x => x.Base64ed == authorization);
                if (account == null)
                {
                    FinishResponse("forbidden", 403);
                    return;
                }
                
                var reader = new StreamReader(request.InputStream, request.ContentEncoding);
                var json = JsonObject.Parse(reader.ReadToEnd());
                var addresstoban = (string)json["Address"]!;
                var banreason = (string)json["Reason"]!;
                var days_parseSucceed = uint.TryParse((string)json["Duration"]!, out var daysDuration);
                if (!days_parseSucceed)
                {
                    Console.WriteLine("couldnt parse");
                    FinishResponse("bad request", 400);
                    return;
                }
                if (AdminManager.Instance.PlayersBanned.FirstOrDefault(x => x.Address == addresstoban) != null) AdminManager.Instance.PlayersBanned.Remove(AdminManager.Instance.PlayersBanned.FirstOrDefault(x => x.Address == addresstoban));
                var ban = new AdminManager.BannedPlayer(addresstoban, banreason, DateTime.UtcNow.AddDays(daysDuration));
                AdminManager.Instance.PlayersBanned.Add(ban);
                FinishResponse("banned!", 200);
                return;
            }
            else if (url == "/")
            {
                string responseString = """
            Impostor is running, please configure your Among Us to connect to a game
            To generate a region file, go to https://impostor.github.io/Impostor
            """; //:trolley:

                byte[] buffer = System.Text.Encoding.UTF8.GetBytes(responseString);
                response.ContentLength64 = buffer.Length;
                Stream output = response.OutputStream;
                output.Write(buffer, 0, buffer.Length);
                output.Close();
            }
            else if (url == "/gameList" && method == "GET")
            {
                string responseString = File.ReadAllText("Pages\\gameList.html");
                FinishResponse(responseString);
            }
            else if (url == "/login" && method == "GET")
            {
                string responseString = File.ReadAllText("Pages\\login.html");
                FinishResponse(responseString);
            }
            else if (url == "/api/login" && method == "GET")
            {
                if (thing.RequestsPerMinute > 15)
                {
                    RateLimit();
                    return;
                }
                var credentials = request.Headers["Credentials"];
                if (string.IsNullOrWhiteSpace(credentials))
                {
                    FinishResponse("bad request", 400);
                    return;
                }
                var credentialsJson = JsonObject.Parse(credentials)!;
                var username = (string)credentialsJson["Username"]!;
                var password = (string)credentialsJson["Password"]!;
                if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
                {
                    FinishResponse("bad request", 400);
                    return;
                }
                if (username.Length > 120 || password.Length > 120)
                {
                    FinishResponse("bad request", 400);
                    return;
                }
                var account = AdminManager.Instance.AdminAccounts.FirstOrDefault(x => x.Username == username);
                if (account == null || account.Password != password)
                {
                    FinishResponse("incorrect username or password", 403);
                    return;
                }
                FinishResponse(account.Base64ed, 200);
            }
            else if (url.StartsWith("/api/gameList/") && method == "GET")
            {
                var gameMode = url.EndsWith("classic") ? "classic" : url.EndsWith("hideNSeek") ? "hideNSeek" : "";
                if (gameMode == "")
                {
                    FinishResponse("bad request", 400);
                    return;
                }
                try
                {
                    var gameList = InnerNetServer.Instance.games.FindAll(x => x.IsPublic && x.GameState == GameStates.NotStarted && (gameMode == "classic" && x.GameOptions.GameMode == GameModes.Normal || x.GameOptions.GameMode == GameModes.NormalFools) || (gameMode == "hideNSeek" && x.GameOptions.GameMode == GameModes.HideNSeek || x.GameOptions.GameMode == GameModes.SeekFools));
                    var gameListingList = new List<GameListing>();
                    foreach (var game in gameList)
                    {
                        var gameListing = new GameListing()
                        {
                            GameId = game.GameId,
                            HostName = game.Host.PlayerName,
                            TrueHostName = game.Host.PlayerName,
                            PlayerCount = (byte)game.Clients.Count,
                            Age = game.Age,
                            MapId = game.GameOptions.MapId,
                            NumImpostors = game.GameOptions.NumImpostors,
                            MaxPlayers = game.GameOptions.MaxPlayers,
                            Platform = (Platforms)game.Host.PSD.Platform,
                            HostPlatformName = game.Host.PSD.PlatformName,
                            Language = (uint)Language.English,
                        };
                        gameListingList.Add(gameListing);

                    }
                    var options = new JsonSerializerOptions
                    {
                        IncludeFields = true
                    };
                    var json = JsonSerializer.Serialize(gameListingList.ToArray().Take(10), options);
                    FinishResponse(json);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex.Message);
                }
            }
            else
            {
                string responseString = "404 not found omg!";
                response.StatusCode = 404;
                byte[] buffer = System.Text.Encoding.UTF8.GetBytes(responseString);
                response.ContentLength64 = buffer.Length;
                Stream output = response.OutputStream;
                output.Write(buffer, 0, buffer.Length);
                output.Close();
            }
        }
        catch(Exception ex)
        {
            Console.WriteLine(ex.Message);
        }
    }
    public static void Start()
    {
        AdminManager.Start();
        listener = new();
        listener.Prefixes.Add(Settings.HttpPrefix);

        listener.Start();
        while (true)
        {
            HttpListenerContext context = listener.GetContext();
            HttpListenerRequest request = context.Request;
            HttpListenerResponse response = context.Response;

            HandleRequest(context, request, response);
        }
    }
    public static HttpListener listener;
    public static List<string> rateLimitedAddresses = new();
}

public class AdminManager
{
    public class AdminAccount
    {
        public AdminAccount(string username, string password)
        {
            Username = username;
            Password = password;
        }
        [JsonIgnore]
        public string Base64ed
        {
            get
            {
                return Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this, new JsonSerializerOptions { IncludeFields = true })));
            }
        }
        public string Username;
        public string Password;
    }
    public class Report
    {
        public class ChatLog()
        {
            public string PlayerName;
            public string Message;
        }
        public Report(ulong id, string sourceAddress, string sourcePlayerName, string targetAddress, string targetPlayerName, ReportReasons reason, Dictionary<string, string> chatLogs, string[] rpcLogs = null)
        {
            Id = id;
            SourceAddress = sourceAddress;
            SourcePlayerName = sourcePlayerName;
            TargetAddress = targetAddress;
            TargetPlayerName = targetPlayerName;
            _reason = reason;
            var list = new List<ChatLog>();
            foreach (var log in chatLogs)
            {
                list.Add(new() { PlayerName = log.Key, Message = log.Value });
            }
            this.chatLogs = list;
            StringDateTime = StringDateTime = CreatedTime.ToUniversalTime().ToString();
            Reason = _reason.ToString();
        }
        public ulong Id;
        public string SourceAddress;
        public string SourcePlayerName;
        public string TargetAddress;
        public string TargetPlayerName;
        public string Reason = "";
        public string StringDateTime;
        public List<ChatLog> chatLogs;
        [JsonIgnore]
        public ReportReasons _reason;
        [JsonIgnore]
        public DateTime CreatedTime = DateTime.Now;
    }
    public class BannedPlayer
    {
        public BannedPlayer(string address, string reason, DateTime expireDate)
        {
            Address = address;
            Reason = reason;
            ExpireDate = expireDate;
        }
        public string Address;
        public string Reason;
        [JsonIgnore]
        public long ExpireTimestamp => ExpireDate.Ticks;
        [JsonIgnore]
        public bool Expired => ExpireDate.Ticks < DateTime.Now.Ticks;
        public DateTime ExpireDate;
    }
    public static void Start()
    {
        string adminStuffJson = "";
        try
        {
            adminStuffJson = File.ReadAllText("adminstuff.json");
        }
        catch
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("server.adminstuff.json");
            if (stream != null)
            {
                var memoryStream = new MemoryStream();
                stream.CopyTo(memoryStream);
                var str = Encoding.UTF8.GetString(memoryStream.ToArray());
                File.WriteAllText("adminstuff.json", str);
                adminStuffJson = str;
            }
            else
            {
                Console.WriteLine("why");
            }
        }
        
        Instance = JsonSerializer.Deserialize<AdminManager>(adminStuffJson, new JsonSerializerOptions { IncludeFields = true })!;
    }
    public void ReportPlayer(string sourceName, string sourceAddress, string targetName, string targetAddress, ReportReasons reportReason, Dictionary<string, string> chatLogs = null)
    {
        var id = 0ul;
        var lastReport = Reports.LastOrDefault();
        if (lastReport != null) id = lastReport.Id;
        id++;
        var report = new Report(id, sourceAddress, sourceName, targetAddress, targetName, reportReason, chatLogs);
        Reports.Add(report);
    }
    public void SaveToFile()
    {
        foreach (var plr in PlayersBanned.ToArray())
        {
            if (plr.Expired)
            {
                PlayersBanned.Remove(plr);
            }
        } 
        File.WriteAllText("adminstuff.json", JsonSerializer.Serialize(this, new JsonSerializerOptions { IncludeFields = true }));
    }
    public List<AdminAccount> AdminAccounts = new();
    public List<BannedPlayer> PlayersBanned = new();
    [JsonIgnore]
    public List<Report> Reports = new();
    public static AdminManager Instance;
}