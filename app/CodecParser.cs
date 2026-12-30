namespace S40;

public readonly record struct AudioFormat(string Codec, int Hz, int Channels);

// Lê o formato no próprio pacote de áudio: assim funciona mesmo quando o som já estava tocando.
public static class CodecParser
{
    const int RtpHeader = 12;

    static readonly int[] AacRates = [96000, 88200, 64000, 48000, 44100, 32000, 24000, 22050, 16000, 12000, 11025, 8000, 7350];
    static readonly int[] LdacRates = [44100, 48000, 88200, 96000];
    static readonly int[] SbcRates = [16000, 32000, 44100, 48000];

    public static bool IsRtp(ReadOnlySpan<byte> packet) => packet.Length > RtpHeader && packet[0] == 0x80 && (packet[1] & 0x7F) >= 96;

    public static AudioFormat? Parse(ReadOnlySpan<byte> packet)
    {
        if (!IsRtp(packet)) return null;
        var body = packet[RtpHeader..];
        // Com proteção de cópia (SCMS-T) entra um byte antes do áudio.
        return Framed(body) ?? Framed(body[1..]) ?? Aac(body) ?? Aac(body[1..]);
    }

    // SBC e LDAC: um byte com a contagem de quadros e depois o primeiro quadro, que começa com um byte fixo.
    static AudioFormat? Framed(ReadOnlySpan<byte> b)
    {
        if (b.Length < 4) return null;
        if (b[1] == 0x9C) return new("SBC", SbcRates[b[2] >> 6], (b[2] >> 2 & 3) == 0 ? 1 : 2);
        if (b[1] == 0xAA && b[2] >> 5 < LdacRates.Length) return new("LDAC", LdacRates[b[2] >> 5], (b[2] >> 3 & 3) == 0 ? 1 : 2);
        return null;
    }

    // AAC viaja em LATM (ISO 14496-3): StreamMuxConfig e, dentro dele, AudioSpecificConfig.
    static AudioFormat? Aac(ReadOnlySpan<byte> b)
    {
        if (b.Length < 16) return null;
        var bits = new BitReader(b);
        if (bits.Read(1) != 0) return null;
        var version = bits.Read(1);
        if (version == 1)
        {
            if (bits.Read(1) != 0) return null;
            LatmValue(ref bits);
        }
        if (bits.Read(1) != 1) return null;
        bits.Read(6);
        if (bits.Read(4) != 0 || bits.Read(3) != 0) return null;
        if (version == 1) LatmValue(ref bits);
        var type = bits.Read(5);
        var rate = bits.Read(4);
        var channels = bits.Read(4);
        if (type is not (2 or 5 or 29) || rate >= AacRates.Length || channels is not (1 or 2)) return null;
        return new("AAC", AacRates[rate], channels);
    }

    static void LatmValue(ref BitReader bits)
    {
        for (var n = bits.Read(2); n >= 0; n--) bits.Read(8);
    }

    ref struct BitReader(ReadOnlySpan<byte> data)
    {
        readonly ReadOnlySpan<byte> _data = data;
        int _at;

        public int Read(int count)
        {
            var v = 0;
            for (; count > 0; count--, _at++) v = v << 1 | (_at / 8 < _data.Length ? _data[_at / 8] >> (7 - _at % 8) & 1 : 0);
            return v;
        }
    }
}
