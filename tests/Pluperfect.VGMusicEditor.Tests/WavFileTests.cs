using System.Buffers.Binary;
using System.Text;
using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Tests;

[TestFixture]
public class WavFileTests
{
    private static byte[] Wav(ushort format, ushort channels, int rate, ushort bits, byte[] data, bool extensible = false,
                              byte[]? before = null)
    {
        using var stream = new MemoryStream();
        void Ascii(string s) => stream.Write(Encoding.ASCII.GetBytes(s));
        void U16(ushort v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16LittleEndian(b, v); stream.Write(b); }
        void U32(uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, v); stream.Write(b); }

        Ascii("RIFF");
        U32(0);
        Ascii("WAVE");
        if (before is not null)
        {
            Ascii("LIST");
            U32((uint)before.Length);
            stream.Write(before);
            if (before.Length % 2 == 1) stream.WriteByte(0);
        }

        Ascii("fmt ");
        U32(extensible ? 40u : 16u);
        U16(extensible ? (ushort)0xFFFE : format);
        U16(channels);
        U32((uint)rate);
        U32((uint)(rate * channels * bits / 8));
        U16((ushort)(channels * bits / 8));
        U16(bits);
        if (extensible)
        {
            U16(22);
            U16(bits);
            U32(0);
            U16(format);
            stream.Write(new byte[14]);
        }

        Ascii("data");
        U32((uint)data.Length);
        stream.Write(data);
        return stream.ToArray();
    }

    [Test]
    public void SixteenBitStereo_IsReadAsInterleavedSamples()
    {
        var data = new byte[8];
        BinaryPrimitives.WriteInt16LittleEndian(data, 16384);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(2), -32768);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(4), 0);
        BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(6), -16384);

        var audio = WavFile.Read(Wav(1, 2, 22050, 16, data));

        Assert.Multiple(() =>
        {
            Assert.That(audio.Channels, Is.EqualTo(2));
            Assert.That(audio.SampleRate, Is.EqualTo(22050));
            Assert.That(audio.Frames, Is.EqualTo(2));
            Assert.That(audio.Samples, Is.EqualTo(new[] { 0.5f, -1f, 0f, -0.5f }));
        });
    }

    [Test]
    public void EightTwentyFourAndThirtyTwoBit_AndFloat_AreScaledToOne()
    {
        var eight = WavFile.Read(Wav(1, 1, 8000, 8, [0, 128, 192]));
        var twentyFour = WavFile.Read(Wav(1, 1, 8000, 24, [0x00, 0x00, 0x80, 0x00, 0x00, 0x40]));
        var thirtyTwo = WavFile.Read(Wav(1, 1, 8000, 32, BitConverter.GetBytes(int.MinValue)));
        var single = WavFile.Read(Wav(3, 1, 8000, 32, BitConverter.GetBytes(0.25f)));

        Assert.Multiple(() =>
        {
            Assert.That(eight.Samples, Is.EqualTo(new[] { -1f, 0f, 0.5f }));
            Assert.That(twentyFour.Samples, Is.EqualTo(new[] { -1f, 0.5f }));
            Assert.That(thirtyTwo.Samples, Is.EqualTo(new[] { -1f }));
            Assert.That(single.Samples, Is.EqualTo(new[] { 0.25f }));
        });
    }

    [Test]
    public void AnExtensibleFormat_AndAChunkBeforeTheFormat_AreRead()
    {
        var data = new byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(data, 16384);

        var audio = WavFile.Read(Wav(1, 1, 48000, 16, data, extensible: true, before: [1, 2, 3]));

        Assert.That(audio.Samples, Is.EqualTo(new[] { 0.5f }));
    }

    [Test]
    public void AFileThatIsNotAWav_IsRefused()
    {
        Assert.Throws<InvalidDataException>(() => WavFile.Read(Encoding.ASCII.GetBytes("ID3 not a wave file at all")));
    }

    [Test]
    public void MoreThanTwoChannels_IsRefused()
    {
        Assert.Throws<InvalidDataException>(() => WavFile.Read(Wav(1, 6, 48000, 16, new byte[12])));
    }
}
