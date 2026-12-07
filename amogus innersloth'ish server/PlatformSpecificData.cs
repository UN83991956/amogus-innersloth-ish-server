using Hazel;
using System;
using System.Collections.Generic;
using System.Text;

public class PlatformSpecificData
{
    public void Deserialize(MessageReader reader)
    {
        Platform = reader.Tag;
        PlatformName = reader.ReadString();
        if (Platform == 4 || Platform == 9 || Platform == 10)
        {
            reader.ReadUInt64();
        }
    }
    public void Serialize(MessageWriter writer)
    {
        writer.StartMessage(Platform);
        writer.Write(PlatformName);
        if (Platform == 4 || Platform == 9 || Platform == 10)
        {
            writer.Write((ulong)0);
        }
        writer.EndMessage();
    }
    public byte Platform;
    public string PlatformName = "";
}
