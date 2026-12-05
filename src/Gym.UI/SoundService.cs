using System.IO;
using System.Runtime.InteropServices;

namespace Gym.UI;

/// <summary>The sounds of the luxe design (owner-approved 2026-12-05): quiet, under 1.2 s, Reception and Cafeteria only.</summary>
public enum UiSound
{
    /// <summary>Access granted (also a repeat entry): two rising tones.</summary>
    Granted,

    /// <summary>Access denied or the subscription has ended: two soft falling tones.</summary>
    Denied,

    /// <summary>A sale went through: three quick gold tones.</summary>
    Sale,

    /// <summary>Something cannot be done (an item out of stock, an unknown barcode, a failed check-in): two low clicks.</summary>
    Error,

    /// <summary>The changes waiting on this PC reached the server: a light glass tone.</summary>
    SyncDone,
}

/// <summary>
/// Plays the five UI sounds (<c>Gym.UI/Sounds/*.wav</c>, embedded; 44.1 kHz stereo PCM) through Windows, asynchronously.
/// Only apps with <see cref="Shell.AppDefinition.HasSounds"/> (Reception, Cafeteria) turn it on; the Admin app has no
/// sounds. The Sound / Muted button in the header sets <see cref="IsMuted"/>, saved per PC as <c>soundMuted</c> in
/// station.json. Nothing is played in the smoke screenshots.
/// </summary>
public static class SoundService
{
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;

    private static readonly Dictionary<UiSound, IntPtr> Pinned = [];
    private static readonly object Gate = new();
    private static bool muted;

    /// <summary>Raised after <see cref="IsMuted"/> changed.</summary>
    public static event EventHandler? MutedChanged;

    /// <summary>Raised when a sound starts (not while muted or off): the Sound button's bars move with it.</summary>
    public static event EventHandler<UiSound>? Played;

    /// <summary>All five sounds.</summary>
    public static IReadOnlyList<UiSound> All { get; } = Enum.GetValues<UiSound>();

    /// <summary>This app plays sounds (Reception and Cafeteria on a real PC; never the Admin app or the smoke screenshots).</summary>
    public static bool IsEnabled { get; set; }

    /// <summary>The Sound / Muted button: no sound while true.</summary>
    public static bool IsMuted
    {
        get => muted;
        set
        {
            if (muted != value)
            {
                muted = value;
                MutedChanged?.Invoke(null, EventArgs.Empty);
            }
        }
    }

    /// <summary>Plays a sound (when on and not muted). Never throws.</summary>
    public static void Play(UiSound sound)
    {
        if (!IsEnabled || IsMuted)
        {
            return;
        }

        try
        {
            var pointer = PinnedSound(sound);
            if (pointer != IntPtr.Zero)
            {
                _ = PlaySound(pointer, IntPtr.Zero, SndAsync | SndMemory | SndNoDefault);
                Played?.Invoke(null, sound);
            }
        }
#pragma warning disable CA1031 // A sound must never break a check-in or a sale.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    /// <summary>The embedded file name: <c>granted.wav</c>, <c>sync-done.wav</c>.</summary>
    public static string FileName(UiSound sound) => sound switch
    {
        UiSound.Granted => "granted.wav",
        UiSound.Denied => "denied.wav",
        UiSound.Sale => "sale.wav",
        UiSound.Error => "error.wav",
        UiSound.SyncDone => "sync-done.wav",
        _ => throw new ArgumentOutOfRangeException(nameof(sound)),
    };

    /// <summary>The WAV bytes of a sound (the self-test and the unit tests read them; nothing is played).</summary>
    public static byte[] Read(UiSound sound)
    {
        var name = "Gym.UI.Sounds." + FileName(sound);
        using var stream = typeof(SoundService).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException("Embedded sound not found.", name);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>The length of a PCM WAV file in seconds (from its header); 0 when it is not one.</summary>
    public static double DurationSeconds(byte[] wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (wav.Length < 44 || wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F' || wav[8] != 'W' || wav[9] != 'A' || wav[10] != 'V' || wav[11] != 'E')
        {
            return 0;
        }

        var byteRate = 0;
        var position = 12;
        while (position + 8 <= wav.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(wav, position, 4);
            var size = BitConverter.ToInt32(wav, position + 4);
            if (id == "fmt " && position + 16 <= wav.Length)
            {
                byteRate = BitConverter.ToInt32(wav, position + 16);
            }
            else if (id == "data")
            {
                return byteRate > 0 ? (double)size / byteRate : 0;
            }

            position += 8 + size + (size % 2);
        }

        return 0;
    }

    // Windows reads the sound from memory while it plays: the bytes stay pinned for the life of the app (5 small files).
    private static IntPtr PinnedSound(UiSound sound)
    {
        lock (Gate)
        {
            if (!Pinned.TryGetValue(sound, out var pointer))
            {
                try
                {
                    pointer = GCHandle.Alloc(Read(sound), GCHandleType.Pinned).AddrOfPinnedObject();
                }
                catch (FileNotFoundException)
                {
                    pointer = IntPtr.Zero;
                }

                Pinned[sound] = pointer;
            }

            return pointer;
        }
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);
}
