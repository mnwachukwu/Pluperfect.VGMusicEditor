using System.Buffers.Binary;
using System.Text;

namespace Pluperfect.VGMusicEditor.Audio;

/// <summary>Reads RIFF WAVE files holding integer PCM of 8, 16, 24, or 32 bits, or 32- or 64-bit float.</summary>
public static class WavFile
{
    private const ushort Pcm = 1;
    private const ushort Float = 3;
    private const ushort Extensible = 0xFFFE;

    public static PcmAudio Read(string path) => Read(File.ReadAllBytes(path));

    public static PcmAudio Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < 12 || Tag(file, 0) != "RIFF" || Tag(file, 8) != "WAVE")
            throw new InvalidDataException("The file is not a WAV.");

        ushort format = 0, channels = 0, bits = 0;
        int rate = 0;
        ReadOnlySpan<byte> data = default;
        bool haveFormat = false, haveData = false;

        for (int at = 12; at + 8 <= file.Length;)
        {
            string id = Tag(file, at);
            int size = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(file[(at + 4)..]), (uint)(file.Length - at - 8));
            var body = file.Slice(at + 8, size);

            if (id == "fmt " && size >= 16)
            {
                format = BinaryPrimitives.ReadUInt16LittleEndian(body);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(body[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
                bits = BinaryPrimitives.ReadUInt16LittleEndian(body[14..]);
                // The subformat GUID's first two bytes are the format code.
                if (format == Extensible && size >= 26) format = BinaryPrimitives.ReadUInt16LittleEndian(body[24..]);
                haveFormat = true;
            }
            else if (id == "data")
            {
                data = body;
                haveData = true;
            }

            // Chunks are padded to an even length.
            at += 8 + size + (size & 1);
        }

        if (!haveFormat || !haveData) throw new InvalidDataException("The WAV has no format or no audio.");
        return new PcmAudio(Decode(data, format, bits), channels, rate);
    }

    private static float[] Decode(ReadOnlySpan<byte> data, ushort format, ushort bits)
    {
        int width = bits / 8;
        if (width == 0 || bits % 8 != 0) throw new InvalidDataException($"A WAV of {bits}-bit samples is not supported.");

        var samples = new float[data.Length / width];
        for (int i = 0; i < samples.Length; i++)
        {
            var s = data.Slice(i * width, width);
            samples[i] = (format, bits) switch
            {
                (Pcm, 8) => (s[0] - 128) / 128f,
                (Pcm, 16) => BinaryPrimitives.ReadInt16LittleEndian(s) / 32768f,
                (Pcm, 24) => ((s[0] << 8 | s[1] << 16 | s[2] << 24) >> 8) / 8388608f,
                (Pcm, 32) => BinaryPrimitives.ReadInt32LittleEndian(s) / 2147483648f,
                (Float, 32) => BinaryPrimitives.ReadSingleLittleEndian(s),
                (Float, 64) => (float)BinaryPrimitives.ReadDoubleLittleEndian(s),
                _ => throw new InvalidDataException($"A WAV of format {format} with {bits}-bit samples is not supported."),
            };
        }

        return samples;
    }

    private static string Tag(ReadOnlySpan<byte> file, int at) => Encoding.ASCII.GetString(file.Slice(at, 4));
}
