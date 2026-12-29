using System;
using KivotosMod.Cores.ScreenEffect;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using S = KivotosMod.Content.Skills.BlackHole.MikaExState;

namespace KivotosMod.Content.Skills.BlackHole;

internal sealed class MikaFinalPresentation : IDisposable
{
    private const string Root = "KivotosMod/Assets/Skills/MikaFinale/";
    private static readonly string[] Sounds = { "GatherSound", "StarlightAudio", "FlashSound", "FinaleAudio", "RainSound", "ShortFlashSound", "ShortAudio" };
    private readonly Mod _mod;
    private readonly Effect _effect;
    private readonly Texture2D _empty;
    private readonly Texture2D[] _flash = new Texture2D[3];
    private readonly EffectTechnique _foregroundPass, _flashPass, _moviePass;
    private readonly Asset<SoundEffect>[] _clips = new Asset<SoundEffect>[Sounds.Length];
    private readonly SoundEffectInstance[] _playing = new SoundEffectInstance[Sounds.Length];
    private readonly bool[] _started = new bool[Sounds.Length];
    private MikaFrameStream _gather, _star, _movie;
    private bool _down, _entered;
    private bool _rainAudience;
    private readonly MikaLocalRain _localRain = new();
    internal bool RainViewer { get; private set; }
    private int _serial = -1;
    internal bool Viewing { get; private set; }
    internal int GatherFrame => Viewing && MikaExDomain.State is { Final: true, StarTick: < 0 } s ? s.FinalTick / 2 : -1;
    internal float Night => RainViewer ? MikaExDomain.State.Night : 0;
    internal MikaFinalPresentation(Mod mod)
    {
        _mod = mod;
        _empty = new(Main.graphics.GraphicsDevice,1,1);
        _empty.SetData(new[] { Color.Transparent });
        _effect = new Effect(Main.graphics.GraphicsDevice,mod.GetFileBytes("Assets/Skills/MikaFinale/Finale.fxc"));
        _foregroundPass = FindPass("GatherForeground");
        _flashPass = FindPass("Flash");
        _moviePass = FindPass("Movie");
        for (int i=0; i<3; i++) _flash[i]=Texture("Flash"+(i+1));
        for (int i=0; i<Sounds.Length; i++)
            _clips[i]=ModContent.Request<SoundEffect>(Root+Sounds[i],AssetRequestMode.AsyncLoad);
    }
    private static Texture2D Texture(string name) => ModContent.Request<Texture2D>(Root+name,AssetRequestMode.ImmediateLoad).Value;

    private EffectTechnique FindPass(string name)
    {
        var pass = _effect.Techniques[name];
        if (pass == null) _mod.Logger.Error($"Mika EX: missing technique {name} in Finale.fxc");
        return pass;
    }

    internal void Reset()
    {
        _serial = -1;
        _entered = _rainAudience = RainViewer = Viewing = false;
        _localRain.Reset();
        Release(ref _gather); Release(ref _star); Release(ref _movie);
        for (int i=0; i<_playing.Length; i++)
        {
            _playing[i]?.Dispose(); _playing[i]=null; _started[i]=false;
        }
    }
    private static void Release(ref MikaFrameStream stream) { stream?.Dispose(); stream=null; }
    public void Dispose() { Reset(); _localRain.Dispose(); _empty.Dispose(); _effect.Dispose(); }

    internal void Tick(bool inRange, Vector2 lastAlivePosition)
    {
        var s = MikaExDomain.State;
        if (_serial != MikaExDomain.Serial || !s.Active)
        {
            if (_serial >= 0) Reset();
            if (!s.Active) return;
            _serial = MikaExDomain.Serial;
        }
        bool owner = Main.myPlayer == MikaExDomain.Owner;
        bool down = Mouse.GetState().LeftButton == ButtonState.Pressed;
        bool click = down && !_down && Main.hasFocus;
        _down = down;
        Viewing = MikaExDomain.Participates(Main.LocalPlayer);
        // Leaving the circle cannot cancel a participant's or late visitor's
        // shower. The latch belongs only to this cast, never to gameplay buffs.
        _rainAudience |= s.Final && (Viewing || inRange);
        RainViewer = Viewing || _rainAudience && s.MovieTick >= s.Movie.WhiteStart;
        if (!owner && RainViewer) _localRain.Tick(s, lastAlivePosition);
        if (Viewing && !_entered)
        {
            _entered = true;
            if (owner) MikaPlayback.Started(_mod);
        }
        if (!s.Final && s.DomainTime >= S.MaxDomainTime - 300 && (inRange || owner))
            _gather ??= new(_mod,"Gather",130);
        if (!Viewing)
        {
            if (s.Final) Release(ref _gather);
            if (RainViewer) Cue(4,s.MovieTick - s.Movie.Release);
            return;
        }
        if (owner && s.MovieTick < s.Movie.RainEnd && s.FinalTick % 60 == 0)
            Main.LocalPlayer.GetModPlayer<MikaExPlayer>().SubmitView();
        if (owner && click && s.Waiting) Main.LocalPlayer.GetModPlayer<MikaExPlayer>().ClickStar();
        if (s.StarTick < 0) _gather ??= new(_mod,"Gather",130);
        else Release(ref _gather);
        if (s.TransitionTick < s.Movie.Start) _star ??= new(_mod,"Starlight",300);
        else Release(ref _star);
        if (s.MovieTick < s.Movie.FadeEnd) _movie ??= new(_mod,s.Short ? "Short" : "Finale",s.Movie.FadeEnd / 2);
        else Release(ref _movie);
        Cue(0,s.FinalTick);
        Cue(1,s.StarTick,s.TransitionTick < 0 ? 1 : S.Fade(s.TransitionTick,0,90));
        Cue(s.Short ? 5 : 2,s.TransitionTick);
        Cue(s.Short ? 6 : 3,s.MovieTick - s.Movie.Trim);
        Cue(4,s.MovieTick - s.Movie.Release);
    }

    private void Cue(int i, int elapsed, float gain=1)
    {
        if (elapsed < 0 || Main.audioSystem == null) return;
        if (!_started[i])
        {
            _started[i] = true;
            if (elapsed > 8 || Main.soundVolume <= 0) return;
            var sound = _playing[i] = _clips[i].Value.CreateInstance();
            sound.Volume = Main.soundVolume * gain;
            sound.Play();
        }
        if (_playing[i] is { } playing)
        {
            playing.Volume = Main.soundVolume * gain;
            if (gain <= 0) { playing.Stop(); playing.Dispose(); _playing[i]=null; }
        }
    }

    // Prepare additive artwork on the mod surface, keeping videos and text at native resolution.
    internal void Prepare(KivotosScreenLayer screen)
    {
        var s = MikaExDomain.State;
        if (!s.Final) return;
        foreach (var sound in _playing)
        {
            if (sound == null) continue;
            if (Main.gamePaused && sound.State == SoundState.Playing) sound.Pause();
            else if (!Main.gamePaused && sound.State == SoundState.Paused) sound.Resume();
        }
        if (!Viewing || s.MovieTick >= s.Movie.FadeEnd) return;
        var device = Main.graphics.GraphicsDevice;
        int gatherFrame = GatherFrame;
        if (gatherFrame >= 0)
        {
            int f = gatherFrame;
            _gather?.Show(device,f);
            // Frame zero is all zero bytes and neither wash has started. Use a
            // transparent sprite so an uninitialized shader constant cannot tint
            // the UI on the first draw, even when the decoder is still loading.
            if (f == 0)
            {
                screen.AboveInterface.Prepare(screen.Batch, _empty);
                return;
            }
            // Gather.bin contains layers 3..6 only. White and pink are the two top layers.
            if (_foregroundPass != null)
            {
                _effect.CurrentTechnique = _foregroundPass;
                float pink = f < 63 ? .32f*f/63 : .32f+.68f*Ramp(f,63,114);
                Vector3 wash = new Vector3(1,132/255f,232/255f)*pink + Vector3.One*Ramp(f,89,156);
                _effect.Parameters["Wash"].SetValue(wash);
            }
            screen.AboveInterface.Prepare(screen.Batch, _gather?.Texture ?? _empty,
                shader: _foregroundPass == null ? null : _effect, displaySize: new Vector2(2015, 1302));
            return;
        }
        // The first source frame has zero strength on all three flash plates.
        if (s.TransitionTick >= 2 && s.TransitionTick < (s.Short ? 38 : 20) && _flashPass != null)
        {
            int f = s.TransitionTick/2;
            _effect.CurrentTechnique = _flashPass;
            _effect.Parameters["Strength"].SetValue(s.Short
                ? new Vector4(S.FlashEnvelope(f,0,4,11), S.FlashEnvelope(f,2,6,18), S.FlashEnvelope(f,3,8,19), 0)
                : new Vector4(f<7 ? Ramp(f,0,4) : 0, f<9 ? Ramp(f,2,6) : 0, Ramp(f,3,8), 0));
            for (int i=0; i<_flash.Length; i++) _effect.Parameters["Plate"+(i+1)].SetValue(_flash[i]);
            screen.AboveInterface.Prepare(screen.Batch, _flash[0], shader: _effect);
        }
    }

    internal void Draw(KivotosScreenLayer screen)
    {
        var s = MikaExDomain.State;
        if (!s.Final || s.MovieTick >= s.Movie.FadeEnd) return;
        if (!Viewing)
        {
            if (RainViewer) screen.Cover(screen.White, 1, 1, s.Movie.White(s.MovieTick), null);
            return;
        }
        if (s.StarTick >= 0)
        {
            if (s.MovieTick < 0)
            {
                int last = s.TransitionStart < 0 ? s.StarTick : s.TransitionStart - S.StarStart;
                DrawFilm(screen, _star, last / 2, 1);
            }
            else DrawFilm(screen, _movie, s.MovieTick / 2, s.VideoOpacity);
        }
        int height = screen.Height;
        if (s.Waiting && Main.myPlayer == MikaExDomain.Owner)
        {
            string label=KText.Get("Mika.Continue");
            float scale=Math.Clamp(height/1120f,.55f,1.75f);
            float pulse=.45f+.22f*MathF.Sin(s.StarTick*MathHelper.TwoPi/100f);
            var font=FontAssets.MouseText.Value;
            screen.Batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None,RasterizerState.CullNone);
            screen.Batch.DrawString(font,label,new Vector2(screen.Width * .5f,height*.77f),new Color(180,180,190)*pulse,
                0,font.MeasureString(label)*.5f,scale,SpriteEffects.None,0);
            screen.Batch.End();
        }
    }
    private static float Ramp(int f,int start,int end) => 1-S.Fade(f,start,end);
    private void DrawFilm(KivotosScreenLayer screen, MikaFrameStream stream, int frame, float opacity)
    {
        stream?.Show(screen.Batch.GraphicsDevice, frame);
        bool nv12 = stream?.Nv12 == true;
        if (nv12 && _moviePass == null) return;
        if (nv12) _effect.CurrentTechnique = _moviePass;
        screen.Cover(stream?.Texture ?? screen.White, 1120, 736, opacity, nv12 ? _effect : null);
    }
}
