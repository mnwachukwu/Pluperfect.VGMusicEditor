using System.Runtime.InteropServices;
using Pluperfect.VGMusicEditor.Audio;

namespace Pluperfect.VGMusicEditor.Playback;

/// <summary>Plays a track's kept audio, from its trim start to its <see cref="TrackMarks.PlayEnd"/> less its cuts, through OpenAL, once or going round as PokéStory plays it.</summary>
internal sealed partial class OpenAlPlayer : IDisposable
{
    private IntPtr _device;
    private IntPtr _context;
    private uint _source;
    private uint _buffer;
    private TrackMarks? _marks;
    private bool _repeat;

    public bool IsPlaying => _source != 0 && GetSource(AL_SOURCE_STATE) == AL_PLAYING;

    /// <summary>Whether playing goes back to the loop start, or the trim start without a loop, instead of stopping.</summary>
    public bool Repeat
    {
        get => _repeat;
        set
        {
            _repeat = value;
            if (_buffer != 0) alSourcei(_source, AL_LOOPING, value ? 1 : 0);
        }
    }

    /// <summary>The frame of the source track playing now, or null when stopped.</summary>
    public long? Position => IsPlaying && _marks is not null ? _marks.ToSource(GetSource(AL_SAMPLE_OFFSET)) : null;

    /// <summary>Makes the kept audio of <paramref name="audio"/> the loaded sound, stopped.</summary>
    public void Load(PcmAudio audio, TrackMarks marks)
    {
        Open();
        alSourceStop(_source);
        alSourcei(_source, AL_BUFFER, 0);
        if (_buffer != 0) alDeleteBuffers(1, ref _buffer);
        alGenBuffers(1, out _buffer);

        var pcm = ToPcm16(audio, marks);
        alBufferData(_buffer, audio.Channels == 1 ? AL_FORMAT_MONO16 : AL_FORMAT_STEREO16, pcm, pcm.Length * sizeof(short), audio.SampleRate);

        // Loop points have to be set before the buffer is attached to a source.
        if (marks.LoopTags() is { } loop && LoopPointsEnum() is int points and not 0)
            alBufferiv(_buffer, points, [(int)loop.Start, (int)(loop.Start + loop.Length)]);

        alSourcei(_source, AL_BUFFER, (int)_buffer);
        alSourcei(_source, AL_LOOPING, _repeat ? 1 : 0);
        ThrowOnError();
        _marks = marks;
    }

    /// <summary>Plays the loaded sound from <paramref name="frame"/> of the source track.</summary>
    public void Play(long frame)
    {
        if (_buffer == 0 || _marks is null) return;
        long offset = Math.Clamp(_marks.ToKept(frame), 0, Math.Max(0, _marks.KeptLength - 1));
        alSourceStop(_source);
        alSourcei(_source, AL_SAMPLE_OFFSET, (int)offset);
        alSourcePlay(_source);
        ThrowOnError();
    }

    public void Stop()
    {
        if (_source != 0) alSourceStop(_source);
    }

    public void Dispose()
    {
        if (_context == IntPtr.Zero) return;
        alSourceStop(_source);
        alSourcei(_source, AL_BUFFER, 0);
        alDeleteSources(1, ref _source);
        if (_buffer != 0) alDeleteBuffers(1, ref _buffer);
        alcMakeContextCurrent(IntPtr.Zero);
        alcDestroyContext(_context);
        alcCloseDevice(_device);
        _context = _device = IntPtr.Zero;
        _source = _buffer = 0;
    }

    private static short[] ToPcm16(PcmAudio audio, TrackMarks marks)
    {
        var pcm = new short[checked((int)(marks.KeptLength * audio.Channels))];
        int i = 0;
        foreach (var (start, end) in marks.Kept())
        {
            for (long at = start * audio.Channels; at < end * audio.Channels; at++)
                pcm[i++] = (short)Math.Clamp((int)MathF.Round(audio.Samples[at] * short.MaxValue), short.MinValue, short.MaxValue);
        }

        return pcm;
    }

    private void Open()
    {
        if (_context != IntPtr.Zero) return;
        _device = alcOpenDevice(null);
        if (_device == IntPtr.Zero) throw new InvalidOperationException("No audio device could be opened.");
        _context = alcCreateContext(_device, IntPtr.Zero);
        if (_context == IntPtr.Zero || !alcMakeContextCurrent(_context))
        {
            alcCloseDevice(_device);
            _device = IntPtr.Zero;
            throw new InvalidOperationException("The audio device could not be used.");
        }

        alGenSources(1, out _source);
        ThrowOnError();
    }

    // Asked of the library, since the extension's header is not part of the package.
    private static int LoopPointsEnum() =>
        alIsExtensionPresent("AL_SOFT_loop_points") ? alGetEnumValue("AL_LOOP_POINTS_SOFT") : 0;

    private int GetSource(int param)
    {
        alGetSourcei(_source, param, out int value);
        return value;
    }

    private static void ThrowOnError()
    {
        int error = alGetError();
        if (error != AL_NO_ERROR) throw new InvalidOperationException($"OpenAL error 0x{error:X}.");
    }

    private const string Lib = "openal";
    private const int AL_NO_ERROR = 0;
    private const int AL_LOOPING = 0x1007;
    private const int AL_BUFFER = 0x1009;
    private const int AL_SOURCE_STATE = 0x1010;
    private const int AL_PLAYING = 0x1012;
    private const int AL_SAMPLE_OFFSET = 0x1025;
    private const int AL_FORMAT_MONO16 = 0x1101;
    private const int AL_FORMAT_STEREO16 = 0x1103;

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr alcOpenDevice(string? name);

    [LibraryImport(Lib)]
    private static partial IntPtr alcCreateContext(IntPtr device, IntPtr attributes);

    [LibraryImport(Lib)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool alcMakeContextCurrent(IntPtr context);

    [LibraryImport(Lib)]
    private static partial void alcDestroyContext(IntPtr context);

    [LibraryImport(Lib)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool alcCloseDevice(IntPtr device);

    [LibraryImport(Lib)]
    private static partial int alGetError();

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool alIsExtensionPresent(string name);

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int alGetEnumValue(string name);

    [LibraryImport(Lib)]
    private static partial void alGenSources(int n, out uint source);

    [LibraryImport(Lib)]
    private static partial void alDeleteSources(int n, ref uint source);

    [LibraryImport(Lib)]
    private static partial void alGenBuffers(int n, out uint buffer);

    [LibraryImport(Lib)]
    private static partial void alDeleteBuffers(int n, ref uint buffer);

    [LibraryImport(Lib)]
    private static partial void alBufferData(uint buffer, int format, short[] data, int size, int frequency);

    [LibraryImport(Lib)]
    private static partial void alBufferiv(uint buffer, int param, int[] values);

    [LibraryImport(Lib)]
    private static partial void alSourcei(uint source, int param, int value);

    [LibraryImport(Lib)]
    private static partial void alGetSourcei(uint source, int param, out int value);

    [LibraryImport(Lib)]
    private static partial void alSourcePlay(uint source);

    [LibraryImport(Lib)]
    private static partial void alSourceStop(uint source);
}
