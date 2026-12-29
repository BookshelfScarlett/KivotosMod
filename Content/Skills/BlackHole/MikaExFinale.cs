using System;
using KivotosMod.Content.MeteorRain;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace KivotosMod.Content.Skills.BlackHole;

public sealed partial class MikaExDomain
{
    internal static Vector2 FinalCenter { get; private set; }
    private static Vector2 _halfScreen, _zoom, _rainCenter;
    private static float _lane;
    private static MikaRainClock _rainClock;
    private static UnifiedRandom _rainRandom;
    private static int _meteorDamage, _meteorCrit;

    // A dedicated server has no screen. Accept only P1's current bounded viewport, never target IDs or damage.
    internal static void SetViewport(int player, int serial, Vector2 half, Vector2 zoom)
    {
        if (!State.Final || State.MovieTick >= State.Movie.RainEnd || player != Owner || serial != Serial || !float.IsFinite(half.LengthSquared()) ||
            !float.IsFinite(zoom.LengthSquared())) return;
        _halfScreen = Vector2.Clamp(half, new Vector2(160,120), new Vector2(3840,2160));
        _zoom = Vector2.Clamp(zoom, new Vector2(.7f), new Vector2(4f));
    }

    internal static bool ContinueFinale(int player, int serial)
    {
        if (player != Owner || serial != Serial || !Participates(Main.player[player]) || !State.Continue()) return false;
        Sync();
        return true;
    }

    private static void UpdateFinale(Player host, bool entering)
    {
        if (entering)
        {
            FinalCenter = host.Center;
            _halfScreen = new(960,540);
            _zoom = Vector2.One;
            _rainCenter = host.Center;
            _rainClock = default;
            _rainRandom = new UnifiedRandom(Serial);
            _lane = 0;
            if (Main.netMode == NetmodeID.SinglePlayer) State.Short = MikaPlayback.Short;
            CaptureParticipants();
        }
        if (State.Protected && Participates(host)) FinalCenter = host.Center;
        var movie = State.Movie;
        int t = State.MovieTick;
        if (t == movie.RainStart)
        {
            Item staff = new(ModContent.ItemType<MeteorRainStaff>());
            _meteorDamage = host.active ? host.GetWeaponDamage(staff) : staff.damage;
            _meteorCrit = host.active ? host.GetWeaponCrit(staff) : 4;
        }
        if (t == movie.Release) ReturnEntities();
        if (t == movie.Strike)
            StrikeArea(host, FinalCenter, Radius, State.FinalDamage, finale: true);
        // Keep the one-off strike at the domain center. Only new launches follow
        // movement, retaining the last living position while the caster is dead.
        if (Participates(host) && !host.dead && !host.ghost) _rainCenter = host.Center;
        if (_rainClock.Advance(movie, t))
        {
            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                _halfScreen = Main.ScreenSize.ToVector2() / 2;
                _zoom = Main.GameViewMatrix.Zoom;
            }
            MeteorRainStaff.SpawnRain(host.GetSource_Misc("MikaEXRain"), Main.myPlayer, _rainCenter,
                _halfScreen, _zoom, ref _lane, _meteorDamage, _meteorCrit, finale: _rainRandom, height: host.height);
        }
        if (entering || State.FinalTick % 60 == 0 || State.StarTick == 0 || State.TransitionTick == 0 ||
            t == movie.RainStart || t == movie.Release || t == movie.Strike || t == movie.RainEnd) Sync();
    }

}
