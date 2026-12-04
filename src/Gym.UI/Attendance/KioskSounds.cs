using System.IO;
using System.Runtime.InteropServices;

namespace Gym.UI.Attendance;

/// <summary>
/// The kiosk's sounds, made like the Reception check-in tones (mono 16-bit WAV, generated): a bright double beep for a
/// punch, two even beeps for "already recorded" or a card that was not read, a low falling buzz for an unknown card, an
/// inactive employee or an error. Built once in memory and played asynchronously by Windows.
/// </summary>
public static class KioskSounds
{
    public const int SampleRate = 22050;

    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;

    private static readonly Lazy<IntPtr> Ok = new(() => Pin(KioskSound.Ok));
    private static readonly Lazy<IntPtr> Warning = new(() => Pin(KioskSound.Warning));
    private static readonly Lazy<IntPtr> Denied = new(() => Pin(KioskSound.Denied));

    public static void Play(KioskSound sound)
    {
        var pointer = sound switch
        {
            KioskSound.Ok => Ok.Value,
            KioskSound.Warning => Warning.Value,
            KioskSound.Denied => Denied.Value,
            _ => IntPtr.Zero,
        };

        if (pointer != IntPtr.Zero)
        {
            _ = PlaySound(pointer, IntPtr.Zero, SndAsync | SndMemory | SndNoDefault);
        }
    }

    /// <summary>The WAV file of a sound (empty for <see cref="KioskSound.None"/>).</summary>
    public static byte[] Wav(KioskSound sound)
    {
        var samples = new List<short>();
        switch (sound)
        {
            case KioskSound.Ok:
                Tone(samples, 1320, 1320, 0.09, 0.033);
                Silence(samples, 0.01);
                Tone(samples, 1760, 1760, 0.18, 0.052);
                break;
            case KioskSound.Warning:
                Tone(samples, 880, 880, 0.13, 0.04);
                Silence(samples, 0.07);
                Tone(samples, 880, 880, 0.13, 0.04);
                break;
            case KioskSound.Denied:
                Tone(samples, 370, 370, 0.18, 0.06);
                Silence(samples, 0.04);
                Tone(samples, 300, 230, 0.33, 0.1);
                break;
            default:
                return [];
        }

        return ToWav(samples);
    }

    /// <summary>A sine from <paramref name="fromHz"/> to <paramref name="toHz"/>, a 3 ms attack and an exponential decay.</summary>
    private static void Tone(List<short> samples, double fromHz, double toHz, double seconds, double decaySeconds)
    {
        var count = (int)(seconds * SampleRate);
        var phase = 0.0;
        for (var i = 0; i < count; i++)
        {
            var t = (double)i / SampleRate;
            var hz = fromHz + ((toHz - fromHz) * i / count);
            phase += 2 * Math.PI * hz / SampleRate;
            var attack = Math.Min(1.0, t / 0.003);
            var level = 15000 * attack * Math.Exp(-t / decaySeconds);
            samples.Add((short)Math.Round(level * Math.Sin(phase)));
        }
    }

    private static void Silence(List<short> samples, double seconds) => samples.AddRange(Enumerable.Repeat((short)0, (int)(seconds * SampleRate)));

    private static byte[] ToWav(List<short> samples)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            var dataBytes = samples.Count * 2;
            writer.Write("RIFF"u8);
            writer.Write(36 + dataBytes);
            writer.Write("WAVE"u8);
            writer.Write("fmt "u8);
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // mono
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(dataBytes);
            foreach (var sample in samples)
            {
                writer.Write(sample);
            }
        }

        return stream.ToArray();
    }

    // Windows reads the sound from memory while it plays: the bytes stay pinned for the life of the app (3 small sounds).
    private static IntPtr Pin(KioskSound sound) => GCHandle.Alloc(Wav(sound), GCHandleType.Pinned).AddrOfPinnedObject();

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);
}
