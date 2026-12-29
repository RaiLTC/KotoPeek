using System.Buffers.Binary;
using System.Text;
using Concentus.Structs;

namespace KotoPeek.Voice;

/// <summary>Decodes short Ogg Opus files, such as the words of Jiten.</summary>
public static class OggOpus
{
    private const int Rate = 48000;
    private const int LongestFrame = Rate * 120 / 1000;

    public static Sound Decode(byte[] file)
    {
        List<byte[]> packets = PacketsOf(file);
        if (packets.Count < 3 || !packets[0].AsSpan().StartsWith("OpusHead"u8)) throw new InvalidDataException("This is not an Opus file");
        int channels = packets[0][9], skip = BinaryPrimitives.ReadUInt16LittleEndian(packets[0].AsSpan(10));
#pragma warning disable CS0618 // the suggested factory looks for a native library first
        var decoder = new OpusDecoder(Rate, channels);
#pragma warning restore CS0618
        var samples = new List<short>();
        var frame = new short[LongestFrame * channels];
        foreach (byte[] packet in packets.Skip(2)) // the second one has the title
        {
            int count = decoder.Decode(packet, frame, LongestFrame, false);
            samples.AddRange(new ArraySegment<short>(frame, 0, count * channels));
        }
        return new Sound(samples.Skip(skip * channels).SelectMany(BitConverter.GetBytes).ToArray(), Rate, channels);
    }

    // A page has up to 255 pieces of up to 255 bytes. A piece that is shorter ends its packet.
    private static List<byte[]> PacketsOf(byte[] file)
    {
        var packets = new List<byte[]>();
        var packet = new List<byte>();
        for (int at = 0; at + 27 <= file.Length && Encoding.ASCII.GetString(file, at, 4) == "OggS";)
        {
            int pieces = file[at + 26], data = at + 27 + pieces;
            for (int i = 0; i < pieces && data <= file.Length; i++)
            {
                int size = Math.Min(file[at + 27 + i], file.Length - data);
                packet.AddRange(new ArraySegment<byte>(file, data, size));
                data += size;
                if (file[at + 27 + i] == 255) continue;
                packets.Add(packet.ToArray());
                packet.Clear();
            }
            at = data;
        }
        return packets;
    }
}
