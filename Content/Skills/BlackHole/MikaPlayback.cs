using System;
using System.IO;
using KivotosMod.Globals.Configs;
using Terraria;
using Terraria.ModLoader;

namespace KivotosMod.Content.Skills.BlackHole;

// One daily choice per local tModLoader profile, shared between worlds and characters.
// The server only receives the resulting choice. The caster owns the local calendar.
internal static class MikaPlayback
{
    private static int _played = -1;
    private static string Record => Path.Combine(Main.SavePath, "KivotosMod", "MikaExDay.txt");
    private static MikaExVersion Mode => KivotosClientConfig.Instance?.MikaExAnimation ?? MikaExVersion.Original;
    internal static bool Short => Mode == MikaExVersion.Short ||
        Mode == MikaExVersion.Daily && _played == MikaExState.PlaybackDay(DateTime.Now);

    internal static void Load(Mod mod)
    {
        _played = -1;
        try
        {
            if (File.Exists(Record) && int.TryParse(File.ReadAllText(Record), out int day)) _played = day;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { mod.Logger.Warn("Reading Mika daily playback history failed", e); }
    }

    internal static void Started(Mod mod)
    {
        if (Mode != MikaExVersion.Daily || MikaExDomain.State.Short) return;
        _played = MikaExState.PlaybackDay(DateTime.Now);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Record));
            File.WriteAllText(Record + ".tmp", _played.ToString());
            File.Move(Record + ".tmp", Record, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { mod.Logger.Warn("Saving Mika daily playback history failed", e); }
    }
}
