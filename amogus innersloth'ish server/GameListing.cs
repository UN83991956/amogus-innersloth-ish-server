using Hazel;
using Impostor.Api.Innersloth;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Threading.Tasks;
public struct GameListing
{
    public void SerializeV2(MessageWriter writer)
    {
        writer.Write(IP);
        writer.Write(Port);
        writer.Write(GameId);
        writer.Write(HostName);
        writer.Write(PlayerCount);
        writer.WritePacked(Age);
        writer.Write(MapId);
        writer.Write((byte)NumImpostors);
        writer.Write((byte)MaxPlayers);
        writer.Write((byte)Platform);
        writer.Write(HostPlatformName);
        writer.Write(Language);
    }
    

    public uint IP { 
        get
        {
            uint ip = 0;
            if (Settings.ServerIp == "0.0.0.0")
            {
                var ipaddress = IPAddress.Parse(Settings.realaddressomg.Replace("/", "").Replace(":", "").Replace("http", "").Replace("s", ""));
                ip = (uint)ipaddress.Address;
            }
            else
            {
                ip = (uint)InnerNetServer.Instance.listener.EndPoint.Address.Address;
            }
            return ip;
        }
    }

    public ushort Port
    {
        get
        {
            return Settings.Port;
        }
    }

    public int GameId;

    public byte PlayerCount;

    public string HostName;

    public string TrueHostName;

    public string HostPlatformName;

    public QuickChatModes QuickChat;

    public Platforms Platform;

    public int Age;

    public int MaxPlayers;

    public int NumImpostors;

    public byte MapId;

    public uint Language;
    public string GameName
    {
        get
        {
            return GameCodeParser.IntToGameName(GameId);
        }
    }
}