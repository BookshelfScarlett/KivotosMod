using System;

namespace KivotosMod.Content.Skills.BlackHole;

// All cues below use the source movie clock in ticks, including its trimmed frames.
internal readonly record struct MikaMovie(int Start, int Trim, int WhiteStart, int RainStart,
    int Release, int NightFade, int RainEnd, int MusicFade, int MusicEnd)
{
    internal static readonly MikaMovie Original = new(18, 14, 540, 570, 600, 810, 960, 870, 1020);
    internal static readonly MikaMovie Brief = new(16, 0, 300, 310, 330, 520, 700, 580, 760);
    internal int Strike => Release + 2; // 30 fps: 10:01 or 5:16.
    internal float Shake(int tick) => tick < Strike ? 0 : 4 * MikaExState.Fade(tick, Strike, Strike + 120);
    internal int FadeEnd => Release + 60;
    internal float RainRate(int t) => t < RainStart || t >= RainEnd ? 0 : t < NightFade
        ? 14 + 3 * MikaExState.Fade(t, RainStart, NightFade)
        : 14 * MikaExState.Fade(t, NightFade, RainEnd);
    internal float White(int t) => (1 - MikaExState.Fade(t, WhiteStart, WhiteStart + 30)) *
        MikaExState.Fade(t, Release, FadeEnd);
}

// Advance once per movie tick. Clients replay skipped ticks to maintain the
// server's lane and random sequence without replaying old sounds or impacts.
internal struct MikaRainClock
{
    private float _credit;
    internal bool Advance(MikaMovie movie, int tick)
    {
        if (tick < movie.RainStart || tick >= movie.RainEnd) return false;
        if (tick == movie.RainStart) _credit = 1f;
        bool spawn = _credit >= 1f;
        if (spawn) _credit -= 1f;
        _credit += movie.RainRate(tick) / 60f;
        return spawn;
    }
}

internal sealed class MikaExState
{
    internal const int MaxCharge = 400;
    internal const int StoreInterval = 30 * 60;
    internal const int MaxDomainTime = 3 * StoreInterval;
    internal const int BananaTime = 80 * 60;
    internal const int ScatterTick = 154;
    internal const int ImpactTick = 194;
    internal const int ResonanceDuration = 600;
    internal const int PulseInterval = 6;
    internal const int LastPulseTick = 306;
    internal const int StarfallTick = 320;
    internal const int StarStart = 2 * (4*30 + 11);
    internal const int StarTimeout = StarStart + 10*60;
    internal bool Short;
    internal MikaMovie Movie => Short ? MikaMovie.Brief : MikaMovie.Original;
    internal static int PlaybackDay(DateTime localTime) => DateOnly.FromDateTime(localTime.AddHours(-4)).DayNumber;
    internal const int ManualCooldown = 7*60;
    internal const int ManualCutoff = 82*60;
    internal const int OpeningDuration = 240;
    internal const int OpeningCapture = 234;
    internal const int OpeningEnd = 345;

    internal int Charge;
    internal int DomainTime;
    // Only the domain gauge jumps. Resonance, cooldowns and stars use elapsed game ticks.
    internal int TimerOffset;
    internal int EffectTime => DomainTime - TimerOffset;
    internal int ResonanceStart = -1;
    internal int Power;
    internal bool Active;
    internal int Reserve;
    internal bool Final;
    internal int TransitionStart = -1;
    internal int FinalTick => Final ? DomainTime - MaxDomainTime : -1;
    internal int StarTick => FinalTick - StarStart;
    internal int TransitionTick => TransitionStart < 0 ? -1 : FinalTick - TransitionStart;
    internal int MovieTick => TransitionTick < Movie.Start ? -1 : TransitionTick - Movie.Start + Movie.Trim;
    internal bool Waiting => StarTick >= 0 && TransitionStart < 0;
    internal bool Protected => Final && MovieTick < Movie.Release;
    internal bool Frozen => Protected && StarTick >= 0;
    internal int FinalDamage => 200000 + 300000 * (Power - 1);
    internal float VideoOpacity => Fade(MovieTick, Movie.Release, Movie.FadeEnd);
    internal float Night => MovieTick < Movie.Release ? 0 : Fade(MovieTick, Movie.NightFade, Movie.RainEnd);
    internal float MusicVolume => Fade(MovieTick, Movie.MusicFade, Movie.MusicEnd);
    internal static float Fade(int t, int start, int end) => Math.Clamp((end - t)/(float)(end - start),0,1);
    internal static float FlashEnvelope(int frame, int start, int peak, int end) =>
        frame < peak ? 1 - Fade(frame, start, peak) : Fade(frame, peak, end);
    internal bool Continue()
    {
        if (!Waiting) return false;
        TransitionStart = FinalTick;
        return true;
    }

    // Only the same cast's short-mode owner can have an unacknowledged click.
    // A waiting snapshot can already be in flight at that point. Acknowledge
    // the server's start without rewinding the flash or predicting the thaw.
    internal void SyncTransition(int serverStart, int previousTime, bool sameFinal, bool localCaster)
    {
        if (!sameFinal) { TransitionStart = serverStart; return; }
        int serverTime = DomainTime;
        DomainTime = Math.Max(serverTime, previousTime);
        if (Short && localCaster && TransitionStart >= 0 && TransitionStart != serverStart)
        {
            if (serverStart < 0) return;
            int elapsed = previousTime - MaxDomainTime - TransitionStart;
            int lastFrozen = Movie.Start + Movie.Release - Movie.Trim - 1;
            if (elapsed >= 0 && elapsed <= lastFrozen)
            {
                int aligned = MaxDomainTime + serverStart + elapsed;
                DomainTime = Math.Max(serverTime, aligned);
            }
        }
        TransitionStart = serverStart;
    }
    internal int CrystalReadyAt;
    internal int ResonanceTime => ResonanceStart < 0 ? -1 : EffectTime - ResonanceStart;
    internal bool CanCast => Active && !Final && ResonanceTime < 0;
    internal bool CanCastManually => Active && !Final && DomainTime < ManualCutoff &&
        (ResonanceTime < 0 || ResonanceTime >= ManualCooldown);

    internal void Hit(int amount)
    {
        if (!Active)
            Charge = Math.Min(MaxCharge, Charge + amount);
    }

    internal bool Press()
    {
        if (!Active && Charge == MaxCharge)
        {
            Charge = 0;
            Active = true;
            return true;
        }
        if (!CanCastManually || Reserve == 0)
            return false;

        StartResonance(Reserve);
        Reserve = 0;
        return true;
    }

    internal bool UseBanana()
    {
        if (!Active || Final) return false;
        // Credit only milestones crossed by this jump, preserving any energy already spent.
        Reserve += BananaTime / StoreInterval - DomainTime / StoreInterval;
        TimerOffset += BananaTime - DomainTime;
        DomainTime = BananaTime;
        return true;
    }

    internal bool UseCrystal()
    {
        if (!CanCast || EffectTime < CrystalReadyAt) return false;
        CrystalReadyAt = EffectTime + ResonanceDuration;
        StartResonance(1);
        return true;
    }

    private void StartResonance(int power)
    {
        Power = power;
        ResonanceStart = EffectTime;
    }

    internal void Advance()
    {
        if (!Active) return;
        DomainTime++;
        if (!Final && DomainTime <= MaxDomainTime && DomainTime % StoreInterval == 0)
        {
            Reserve++;
            if (DomainTime == MaxDomainTime)
            {
                Final = true;
                Power = Reserve;
                ResonanceStart = -1;
                TransitionStart = -1;
                Reserve = 0;
            }
        }
        if (Final)
        {
            if (FinalTick >= StarTimeout && Waiting) Continue();
            if (MovieTick >= Movie.MusicEnd) Clear();
            return;
        }
        if (ResonanceTime >= ResonanceDuration)
            ResonanceStart = -1;
    }

    internal int DamageAt(int tick)
    {
        int multiplierTwice = 2 + 3 * (Power - 1);
        int elapsed = tick - ImpactTick;
        if (elapsed == 0)
            return 3500 * multiplierTwice;
        if (elapsed > 0 && tick <= LastPulseTick && elapsed % PulseInterval == 0)
            return 1000 * multiplierTwice;
        return 0;
    }

    internal void Clear()
    {
        Charge = DomainTime = TimerOffset = Power = 0;
        ResonanceStart = -1;
        Reserve = CrystalReadyAt = 0;
        TransitionStart = -1;
        Active = Final = Short = false;
    }
}

// Integer credit is in 1/(180 * 60) stars. Each wave owns its budget even if
// another resonance starts before the previous shower finishes.
internal sealed class MikaStarWave(int start, int count)
{
    private int _credit = 180 * 60;
    private readonly int _excess = Math.Max(0, count / 3 + 1 - 5);
    internal int Remaining { get; private set; } = count;
    internal int Rate180(int age) => 5 * 180 + _excess * Math.Clamp(180 - age, 0, 180);
    internal bool Advance(int time)
    {
        if (time < start || Remaining <= 0) return false;
        bool due = _credit >= 180 * 60;
        if (due)
        {
            _credit -= 180 * 60;
            // The last ramp step can carry a full tick of excess into the flat
            // segment. Anchor at the first launch there for exact 12-tick gaps.
            if (time - start >= 180) _credit = 0;
            Remaining--;
        }
        _credit += Rate180(time - start);
        return due;
    }
}
