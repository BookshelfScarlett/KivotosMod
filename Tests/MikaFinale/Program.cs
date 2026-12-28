using System;
using System.Diagnostics;
using System.IO;
using KivotosMod.Content.Skills.BlackHole;
using S = KivotosMod.Content.Skills.BlackHole.MikaExState;

int tests = 0;
void Check(bool ok, string text) { tests++; if (!ok) throw new InvalidDataException(text); }
for (int x = 0; x <= 65; ++x)
{
    var wave = new MikaStarWave(S.StarfallTick, x);
    Check(!wave.Advance(S.StarfallTick - 1), "no early stars");
    Check(wave.Rate180(0) == 180 * Math.Max(5, x / 3 + 1), "initial rate");
    Check(wave.Rate180(180) == 900 && wave.Rate180(360) == 900, "settle at 5/s");
    int total = 0, last = -1;
    for (int age = 0; age < 1000; age++)
    {
        Check(wave.Rate180(age) >= wave.Rate180(age + 1), "nonincreasing rate");
        if (!wave.Advance(S.StarfallTick + age)) continue;
        if (total == 0) Check(age == 0, "same first launch");
        else if (last >= 180 || x <= 14) Check(age - last == 12, $"5/s spacing x={x}, age={age}, last={last}");
        last = age;
        total++;
    }
    Check(wave.Remaining == 0 && total == x, "exact wave budget");
}
foreach (var m in new[]{MikaMovie.Original, MikaMovie.Brief})
{
    Check(m.Shake(m.Strike-1) == 0 && m.Shake(m.Strike) == 4, "shake starts on strike");
    for (int i=0; i<120; ++i) Check(m.Shake(m.Strike+i)>m.Shake(m.Strike+i+1), "shake decay");
    Check(m.Shake(m.Strike+120)==0,"two seconds");
}
var idle = new S { Charge = 81 };
Check(!idle.UseBanana() && idle.Charge == 81 && idle.DomainTime == 0, "banana outside a domain");
for (int time = 0; time < S.MaxDomainTime; time++)
{
    int earned = time / S.StoreInterval;
    for (int spent = 0; spent <= earned; spent++)
    {
        var s = new S { Active = true, DomainTime = time, Reserve = earned - spent };
        Check(s.UseBanana() && s.DomainTime == 4800 && s.EffectTime == time, "set gauge to 80s");
        Check(s.Reserve == 2 - spent && s.UseBanana() && s.Reserve == 2 - spent, "no double credit");
    }
}
foreach (int spent in new[] { 0, 1, 2 })
{
    var s = new S { Charge = S.MaxCharge };
    Check(s.Press(), "banana open");
    for (int i = 0; i < spent * S.StoreInterval; i++) s.Advance();
    Check(spent == 0 ? s.UseCrystal() : s.Press(), "begin resonance");
    for (int i = 0; i < 17; i++) s.Advance();
    Check(s.UseBanana() && s.ResonanceTime == 17 && !s.UseCrystal(), "preserve resonance and cooldown");
    for (int i = 0; i < 180; i++) s.Advance();
    Check(s.DomainTime == 83 * 60 && !s.CanCastManually && s.UseBanana() && s.DomainTime == 4800 &&
        s.ResonanceTime == 197 && s.Reserve == 2 - spent, "rewind without replaying the impact");
    for (int i = 1; i <= 600; i++)
    {
        s.Advance();
        Check(s.Final == (i == 600), "finale exactly ten seconds after last use");
        if (i == 403) Check(s.ResonanceTime == -1 && s.CanCast, "original resonance end");
    }
    Check(s.Power == 3 - spent && !s.UseBanana() && s.FinalTick == 0, "protect finale");
    s.Clear();
    Check(s.EffectTime == 0 && !s.UseBanana(), "clear timer offset");
}
var reset = new DateTime(2026,12,25,4,0,0);
// Round-trip snapshots can straddle a local click. Check the two packet orders,
// both directions of clock skew and the server-authoritative release barrier.
foreach(int skew in new[]{-12,-2,0,1,5,20})
foreach(int age in new[]{0,1,2,8,15,16,17,90,345})
{
    int click=S.StarStart+98, offset=S.MaxDomainTime+click;
    var c=new S{Short=true,Active=true,Final=true,DomainTime=offset};
    Check(c.Continue() && c.TransitionTick==0,"immediate flash");
    c.DomainTime=offset-3;
    c.SyncTransition(-1,offset+age,true,true);
    Check(c.TransitionTick==age && c.Frozen && !c.Waiting,"ignore snapshot sent before click");
    c.DomainTime=offset+skew;
    c.SyncTransition(click+skew,offset+age,true,true);
    Check(c.TransitionStart==click+skew && c.TransitionTick==age && c.Frozen,"acknowledge without flash rewind");
    int release=offset+skew+346;
    c.DomainTime=release;
    c.SyncTransition(click+skew,release-1,true,true);
    Check(!c.Frozen && c.MovieTick==330,"authoritative release");
    c.DomainTime=release+25;
    c.SyncTransition(click+skew,release+26,true,true);
    Check(c.MovieTick==356,"normal snapshots after release");
    c.SyncTransition(-1,release+26,false,true);
    Check(c.Waiting,"new cast clears prediction");
    c.TransitionStart=click;
    c.SyncTransition(-1,offset,true,false);
    Check(c.Waiting,"spectators follow server");
    c.Short=false;c.TransitionStart=click;
    c.SyncTransition(-1,offset,true,true);
    Check(c.Waiting,"original follows server");
}
Check(S.PlaybackDay(reset) == S.PlaybackDay(reset.AddTicks(-1))+1, "local 04:00 boundary");
Check(S.PlaybackDay(reset) == S.PlaybackDay(reset.AddHours(23)), "midnight does not reset");
foreach(var (a,b,c) in new[]{ (0,4,11), (2,6,18), (3,8,19) })
    Check(S.FlashEnvelope(a,a,b,c)==0 && S.FlashEnvelope(b,a,b,c)==1 && S.FlashEnvelope(c,a,b,c)==0, "short flash");
foreach (bool brief in new[]{false,true})
foreach (int spent in new[] { 0,1,2 })
foreach (int wait in new[] { 0,1,197,599,600 })
{
    var s = new S{Charge=S.MaxCharge, Short=brief}; Check(s.Press(),"activate");
    for (int i=1;i<=5400;i++)
    {
        s.Advance();
        if (spent>0 && i==spent*1800) Check(s.Press(),"manual");
        Check(s.Final==(i==5400),"90s threshold");
    }
    Check(s.Power==3-spent && s.FinalDamage==800000-300000*spent && !s.Press() && !s.UseCrystal(),"power");
    for (int i=0;i<262;i++) {Check(!s.Frozen && s.Protected && !s.Continue(),"gather");s.Advance();}
    for (int i=0;i<wait;i++) {Check(s.Waiting && s.Frozen,"starlight");s.Advance();}
    Check(s.Continue()==(wait<600) && !s.Continue(),"click / timeout");
    int spawn=0; float credit=1f;
    var rainClock = new MikaRainClock();
    var movie = s.Movie;
    int start = brief ? 16 : 18, trim = brief ? 0 : 14;
    int rain = brief ? 310 : 570, release = brief ? 330 : 600;
    int fade = brief ? 520 : 810, end = brief ? 700 : 960;
    int music = brief ? 580 : 870, finish = brief ? 760 : 1020;
    int white = brief ? 300 : 540;
    Check(movie.White(white)==0 && movie.White(white+15)==.5f && movie.White(white+30)==1 &&
        movie.White(release)==1 && movie.White(release+30)==.5f && movie.White(release+60)==0,"late viewer");
    Check(movie.Strike==release+2 && movie.RainRate(rain-1)==0 && movie.RainRate(rain)==17 &&
        movie.RainRate(fade)==14 && movie.RainRate(end)==0, "events");
    for (int i=0;i<finish+start-trim;i++)
    {
        Check(s.Active && s.Final && s.ResonanceTime<0,"overlapping resonance");
        int t = i<start ? -1 : i-start+trim;
        Check(s.MovieTick==t && s.Frozen==(t<release) && s.Protected==s.Frozen,"trim / unfreeze");
        Check(s.VideoOpacity==S.Fade(t,release,release+60),"movie fade");
        Check(s.Night==(t<release?0:S.Fade(t,fade,end)),"night");
        Check(s.MusicVolume==S.Fade(t,music,finish) && s.MusicVolume>0,"music");
        Check(rainClock.Advance(movie,t)==(t>=rain && t<end && credit>=1f),"per-viewer rain cadence");
        if(t>=rain && t<end)
        {
            if(credit>=1){spawn++;credit--;}
            credit+=movie.RainRate(t)/60;
            Check(movie.RainRate(t)>=movie.RainRate(t+1), "meteor rate monotonic");
        }
        s.Advance();
    }
    Check(spawn==(brief?76:80) && !s.Active && !s.Protected && !s.Frozen && !s.Short,$"reset / rain {spawn}");
}
Console.WriteLine($"PASS {tests} timeline checks");
if (OperatingSystem.IsWindows() && !Array.Exists(args, a => a == "--timeline-only")) foreach (var (name,frames) in new[]{("Starlight",324),("Finale",451),("Short",300)})
{
    var watch=Stopwatch.StartNew();
    using var reader=new MikaMp4Reader(File.ReadAllBytes("Assets/Skills/MikaFinale/"+name+".mp4"));
    byte[] buffer=new byte[MikaMp4Reader.FrameBytes];
    for (int i=0;i<frames;i++) {reader.Read(buffer);if(i==0||i==100||i==300)Console.WriteLine($"{name} {i} luma {buffer[0]} {buffer[560+368*1120]}");}
    Console.WriteLine($"PASS {name} {frames} MP4 frames in {watch.ElapsedMilliseconds} ms");
}
