using Hazel;
using Hazel.Dtls;
using System;
using System.Collections.Generic;
using System.Net;
using System.Reflection.Metadata.Ecma335;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

public class AuthManager // wip forever bc i dont think i will get how to make this work
{
    public AuthManager()
    {
        Instance = this;
        Start();
    }
    public class PlayerAuth
    {
        public PlayerAuth(uint nonce, string friendCode)
        {
            Nonce = nonce;
            FriendCode = friendCode;
        }
        public uint Nonce;
        public string FriendCode;
    }
    public void Start()
    {
        Instance = this;
        listener = new(1024, new(IPAddress.Parse("127.0.0.1"), 22023 + 2), new ConsoleLogger(true));
        listener.NewConnection += OnNewConnection;
        listener.OnInternalError += delegate
        {
            Console.WriteLine("massive error!! oh noes!");
        };
        listener.Start();
        Console.WriteLine($"authmanager listening to {listener.EndPoint.Address.ToString()}:{listener.EndPoint.Port}");
    }
    public void OnNewConnection(NewConnectionEventArgs args)
    {
        Console.WriteLine("auth manager connection!!!");
        var data = args.HandshakeData;
        data.ReadInt32();
        data.ReadByte();
        data.ReadString();
        var friendCode = data.ReadString();
        var nonce = (uint)new System.Random().Next(int.MinValue, int.MaxValue);
        var w = MessageWriter.Get(SendOption.Reliable);
        w.StartMessage(1);
        w.Write(nonce);
        w.EndMessage();
        args.Connection.Send(w);
        w.Recycle();
        loggedAuths.Add(new(nonce, friendCode));
    }
    public DtlsConnectionListener listener;
    public List<PlayerAuth> loggedAuths = new();
    public static AuthManager Instance;
}
