using Hazel;
using Impostor.Api.Unity;
using System.Numerics;
class FloatRange
{
    public float Width
    {
        get
        {
            return this.max - this.min;
        }
    }

    public FloatRange(float min, float max)
    {
        this.min = min;
        this.max = max;
    }
    public float Lerp(float v)
    {
        return Mathf.Lerp(this.min, this.max, v);
    }

    internal float ReverseLerp(float t)
    {
        float width = this.Width;
        if (width == 0f)
        {
            return 0f;
        }
        return Mathf.Clamp((t - this.min) / width, 0f, 1f);
    }
    public float min;
    public float max;
}

public static class NetHelpers
{
    public static bool SidGreaterThan(ushort newSid, ushort prevSid)
    {
        ushort num = (ushort)(prevSid + 32767);
        if (prevSid < num)
        {
            return newSid > prevSid && newSid <= num;
        }
        return newSid > prevSid || newSid <= num;
    }

    public static bool SidGreaterThan(byte newSid, byte prevSid)
    {
        var b = (byte)(prevSid + 127);
        if (prevSid < b)
        {
            return newSid > prevSid && newSid <= b;
        }
        return newSid > prevSid || newSid <= b;
    }

    public static void WriteVector2(Vector2 vec, MessageWriter writer)
    {
        
        ushort value = (ushort)(NetHelpers.XRange.ReverseLerp(vec.X) * 65535f);
        ushort value2 = (ushort)(NetHelpers.YRange.ReverseLerp(vec.Y) * 65535f);
        writer.Write(value);
        writer.Write(value2);
    }

    public static Vector2 ReadVector2(MessageReader reader)
    {
        float v = (float)reader.ReadUInt16() / 65535f;
        float v2 = (float)reader.ReadUInt16() / 65535f;
        return new Vector2(NetHelpers.XRange.Lerp(v), NetHelpers.YRange.Lerp(v2));
    }
    private static readonly FloatRange XRange = new FloatRange(-50f, 50f);

    private static readonly FloatRange YRange = new FloatRange(-50f, 50f);
}
