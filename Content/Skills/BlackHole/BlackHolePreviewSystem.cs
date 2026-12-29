using System;
using Terraria.Audio;
using Terraria.Graphics.Effects;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;
using KivotosMod.Cores;
using KivotosMod.Cores.PixelatedRender;
using KivotosMod.Globals.Database.Enums;
using Terraria;
using Terraria.ModLoader;
using KivotosMod.Globals.Configs;

namespace KivotosMod.Content.Skills.BlackHole;

[Autoload(Side = ModSide.Client)]
public sealed class BlackHolePreviewSystem : ModSystem, IPixelatedRenderer
{
    internal static bool Enabled { get; private set; }
    internal static int Ticks { get; private set; }
    internal static bool PaintDemo;
    internal static string CompositionDemo { get; private set; }
    internal static bool OpenDemo { get; private set; }
    internal static int ResonanceTick { get; private set; } = -1;
    internal static float Left => 779.5f - Main.screenWidth / (2 * ScreenScale);
    internal static float ScreenScale => Math.Max(Main.screenWidth / (float)MikaDomainTuning.ViewWidth,
        Main.screenHeight / (float)MikaDomainTuning.ViewHeight);
    internal static float Drift => PaintDemo || CompositionDemo != null ? 0 : 20 * MathF.Sin(Ticks * MathHelper.TwoPi / 360f);
    internal static float Visibility { get; private set; }
    private static int _domainSerial = -1, _castStart = -1, _previewCrystalReady;
    private static int _fadeTicks;
    private static bool _previewResonance;
    private static uint _shakeSeed;
    private static int _lastAudioTick = -1;
    private static MikaResonanceRenderer.AudioCue[] _cues=Array.Empty<MikaResonanceRenderer.AudioCue>();
    private static ReLogic.Utilities.SlotId[] _audio=Array.Empty<ReLogic.Utilities.SlotId>();
    private MikaDomainRenderer _domain;
    private MikaDomainEnvironment _environment;
    private MikaDomainSilhouette _silhouette;
    private MikaShatter _shatter;
    private MikaDomainMusic _music;
    private MikaFinalPresentation _finale;
    private Vector2 _lastAlivePosition;
    private int _openingSerial=-1, _localOpening=-1, _lastOpeningTick=-1;
    private bool _openingParticipant;
    private bool _captureAttempted;
    private bool _presenting;

    public override void Load()
    {
        _environment=new MikaDomainEnvironment();
        _silhouette=new MikaDomainSilhouette();
        _music=new MikaDomainMusic();
        KivotosDrawLayersManager.PrepareFrame += PrepareFrame;
        KivotosDrawLayersManager.BeginScene += BeginScene;
        On_FilterManager.EndCapture += EndSceneCapture;
        KivotosDrawLayersManager.BeforeTiles += DrawComposite;
        KivotosDrawLayersManager.BeforeEntities += BeginSilhouette;
        KivotosDrawLayersManager.AfterTerrain += _silhouette.EndTerrain;
        KivotosDrawLayersManager.AfterEntities += _silhouette.End;
        KivotosDrawLayersManager.FinishFrame += FinishFrame;
        KivotosDrawLayersManager.AboveInterface += DrawAboveInterface;
        PixelatedRenderManager.CollectBeforeProjectiles += CollectSparks;
    }
    public override void PostSetupContent()
    {
        Main.QueueMainThreadAction(()=>
        {
            if(Main.dedServ)return;
            _domain??=new MikaDomainRenderer();
            _domain.Preload();
            var screen = KivotosDrawLayersManager.Screen;
            screen.BeforeTiles.Preallocate();
            screen.AboveInterface.Preallocate();
            foreach (string asset in new[] { "DomainIcon", "FlightIcon" })
                ModContent.Request<Texture2D>("KivotosMod/Assets/Skills/MikaDomain/Resonance/" + asset,
                    ReLogic.Content.AssetRequestMode.ImmediateLoad);
            var device=Main.graphics.GraphicsDevice;
            _shatter??=new MikaShatter(device);
            var present=device.PresentationParameters;
            _shatter.SetSeed(0);
            _shatter.PrepareCapture(present.BackBufferWidth,present.BackBufferHeight);
            _shatter.Prepare(present.BackBufferWidth,present.BackBufferHeight,.05f,MikaShatter.Defaults);
            _music.Load(Mod);
            _finale ??= new MikaFinalPresentation(Mod);
            _cues=MikaResonanceRenderer.ReadAudio();
            foreach(var cue in _cues)
                ModContent.Request<Microsoft.Xna.Framework.Audio.SoundEffect>(
                    "KivotosMod/Assets/Skills/MikaDomain/Resonance/"+cue.Name,ReLogic.Content.AssetRequestMode.AsyncLoad);
        });
    }
    internal static void Toggle(){if(MikaExDomain.Active)return;if(Enabled)Reset();else Restart(false);}
    internal static void Restart(bool paint)
    {
        if(MikaExDomain.Active)return;
        Reset();Enabled=true;_fadeTicks=60;Visibility=1;PaintDemo=paint;
    }
    internal static void StartDemo(string name,bool open)
    {
        if(MikaExDomain.Active)return;
        Restart(false);CompositionDemo=name;OpenDemo=open;
    }
    internal static void TryPreviewCrystal()
    {
        if(_previewResonance || Ticks<_previewCrystalReady)return;
        PreviewResonance();
        _previewCrystalReady=Ticks+MikaExState.ResonanceDuration;
    }
    internal static void PreviewResonance()
    {
        if(MikaExDomain.Active)return;
        if(!Enabled || PaintDemo || CompositionDemo!=null)Restart(false);
        _previewResonance=true;ResonanceTick=0;_lastAudioTick=-1;
        StopAudio();
        _shakeSeed=(uint)Main.rand.Next();
        MikaDomainStars.Scatter(restart:true);
    }
    private static void Reset()
    {
        Enabled=PaintDemo=_previewResonance=OpenDemo=false;
        CompositionDemo=null;Ticks=_fadeTicks=0;Visibility=0;
        ResonanceTick=_lastAudioTick=_domainSerial=_castStart=-1;
        _previewCrystalReady=0;
        StopAudio();MikaDomainStars.Reset();
    }
    private static void StopAudio()
    {
        for(int i=0;i<_audio.Length;i++)
        {
            if(_audio[i].IsValid && SoundEngine.TryGetActiveSound(_audio[i],out var sound))sound.Stop();
            _audio[i]=ReLogic.Utilities.SlotId.Invalid;
        }
    }
    public override void OnWorldLoad()=>ResetWorldVisuals();
    public override void OnWorldUnload()=>ResetWorldVisuals();
    private void ResetWorldVisuals()
    {
        Reset();_openingSerial=_localOpening=_lastOpeningTick=-1;
        _openingParticipant=false;_lastAlivePosition=Main.LocalPlayer.Center;
        _music?.Reset();_shatter?.ClearCapture();_finale?.Reset();
    }

    internal void UpdateVisuals()
    {
        if(Main.gameMenu || Main.gamePaused)return;
        Player viewer=Main.LocalPlayer;
        if(!viewer.dead && !viewer.ghost)_lastAlivePosition=viewer.Center;
        else if(viewer.lastDeathPostion!=Vector2.Zero)_lastAlivePosition=viewer.lastDeathPostion;
        UpdateOpening(viewer);
        bool inVisualRange=MikaExDomain.VisualRange(viewer,_lastAlivePosition);
        _finale?.Tick(inVisualRange, _lastAlivePosition);
        if (MikaExDomain.State.Final) inVisualRange = _finale?.RainViewer == true;
        bool useTrack=inVisualRange && (MikaExDomain.OpeningTick<0 || MikaExDomain.OpeningTick>=244);
        _music.Tick(_localOpening,useTrack);
        if(MikaExDomain.Active)
        {
            var state=MikaExDomain.State;
            if(_domainSerial!=MikaExDomain.Serial)
            {
                _domainSerial=MikaExDomain.Serial;
                PaintDemo=OpenDemo=_previewResonance=false;
                CompositionDemo=null;
                _fadeTicks=MikaExDomain.Owner==Main.myPlayer || _openingParticipant && _localOpening>=240?60:0;
                _castStart=-1;StopAudio();
            }
            Ticks=state.EffectTime;
            ResonanceTick=state.ResonanceTime;
            if (state.StarTick >= 0 || (state.Final && !inVisualRange))
            {
                Enabled=false; Visibility=0; _fadeTicks=0;
                return;
            }
            bool inRange=inVisualRange;
            if (MikaExDomain.Phased)
            {
                // A spectator can see an edge well before their center crosses it.
                _fadeTicks = MikaDomainEdge.Near(_lastAlivePosition) ? 60 : 0;
            }
            else _fadeTicks=Math.Clamp(_fadeTicks+(inRange?1:-1),0,60);
            Visibility=_fadeTicks/60f;
            Enabled=Visibility>0;
            if(_castStart!=state.ResonanceStart)
            {
                _castStart=state.ResonanceStart;
                _shakeSeed=(uint)MikaExDomain.ResonanceSeed;
                // New casts start together. A joining client skips cues already elapsed.
                _lastAudioTick=ResonanceTick<=8?-1:ResonanceTick-1;
                StopAudio();
            }
            UpdateAudio(inRange?Visibility:0);
            MikaDomainStars.Update();
            return;
        }
        if(_domainSerial>=0){Reset();return;}
        if(!Enabled)return;
        Ticks++;
        if(_previewResonance && ++ResonanceTick>=MikaExState.ResonanceDuration)
        {
            _previewResonance=false;ResonanceTick=_lastAudioTick=-1;
        }
        UpdateAudio(1);
        if(!PaintDemo && CompositionDemo==null)MikaDomainStars.Update();
    }

    private void UpdateOpening(Player viewer)
    {
        int tick=MikaExDomain.OpeningTick;
        if(tick<0 || tick>=MikaExState.OpeningEnd)
        {
            if(_localOpening>=0)_shatter?.ClearCapture();
            _localOpening=-1;
            return;
        }
        if(_openingSerial!=MikaExDomain.Serial)
        {
            _openingSerial=MikaExDomain.Serial;
            _openingParticipant=MikaExDomain.Owner==viewer.whoAmI ||
                MikaExDomain.Within(MikaExDomain.OpeningCenter,_lastAlivePosition,MikaExDomain.Radius);
            _lastOpeningTick=-1;_captureAttempted=false;
            _shatter?.ClearCapture();_shatter?.SetSeed(_openingSerial);
            if(!MikaExDomain.Active)
            {
                Enabled=PaintDemo=OpenDemo=_previewResonance=false;
                CompositionDemo=null;Visibility=0;ResonanceTick=-1;StopAudio();
            }
        }
        if(!_openingParticipant)return;
        _localOpening=tick;
        foreach(var cue in _cues)
            if(cue.Opening && _lastOpeningTick<cue.Tick && tick>=cue.Tick && tick-cue.Tick<=10)
                SoundEngine.PlaySound(new SoundStyle("KivotosMod/Assets/Skills/MikaDomain/Resonance/"+cue.Name));
        _lastOpeningTick=Math.Max(_lastOpeningTick,tick);
    }

    private static void UpdateAudio(float volume)
    {
        if(ResonanceTick<0)return;
        if(_audio.Length!=_cues.Length)
        {
            _audio=new ReLogic.Utilities.SlotId[_cues.Length];
            Array.Fill(_audio,ReLogic.Utilities.SlotId.Invalid);
        }
        for(int i=0;i<_cues.Length;i++)
        {
            if(!_cues[i].Opening && _lastAudioTick<_cues[i].Tick && ResonanceTick>=_cues[i].Tick)
                _audio[i]=SoundEngine.PlaySound(new SoundStyle("KivotosMod/Assets/Skills/MikaDomain/Resonance/"+_cues[i].Name),
                    updateCallback:sound=>{sound.Volume=MikaExDomain.Active?Visibility:1;return true;});
            if(_audio[i].IsValid && SoundEngine.TryGetActiveSound(_audio[i],out var active))
                active.Volume=volume;
        }
        _lastAudioTick=Math.Max(_lastAudioTick,ResonanceTick);
    }

    internal static Vector2 Shake(int tick)
    {
        const int start=160, peak=216, end=320;
        if(tick<start || tick>=end || MikaDomainTuning.ShakeFrequency==0)return Vector2.Zero;
        int step=(tick-start)*MikaDomainTuning.ShakeFrequency/60;
        uint seed=unchecked(_shakeSeed+(uint)(step+1)*0x9E3779B9u);
        seed^=seed>>16;seed=unchecked(seed*0x85EBCA6Bu);seed^=seed>>13;
        float angle=seed/4294967296f*MathHelper.TwoPi;
        float ramp=tick<peak?(tick-start)/(float)(peak-start):(end-tick)/(float)(end-peak);
        return new Vector2(MathF.Cos(angle),MathF.Sin(angle))*(MikaDomainTuning.ShakeAmplitude*ramp);
    }
    internal static float Silhouette(int tick)
    {
        // The reference animation runs at 30 fps, with two game ticks per frame.
        const int start=174, black=190, fade=252, end=314;
        if(tick<start || tick>=end)return 0;
        if(tick<black)return (tick-start)/(float)(black-start);
        return tick<fade?1:(end-tick)/(float)(end-fade);
    }
    public override void ModifyScreenPosition()
    {
        if (Main.gameMenu) return;
        float multiplier = KivotosClientConfig.Instance?.ScreenShakeStrength ?? 1;
        if (Enabled) Main.screenPosition -= Shake(ResonanceTick) * Visibility * multiplier;
        var state = MikaExDomain.State;
        if (_finale?.RainViewer != true || !state.Final) return;
        // Same random direction per update and four-pixel peak as Hina's held gun.
        float strength = state.Movie.Shake(state.MovieTick) * multiplier;
        if (strength > 0)
        {
            uint seed = unchecked((uint)(MikaExDomain.Serial * 421 + state.MovieTick) * 0x9E3779B9u);
            seed ^= seed >> 16; seed = unchecked(seed * 0x85EBCA6Bu); seed ^= seed >> 13;
            Main.screenPosition += (seed * (MathHelper.TwoPi / 4294967296f)).ToRotationVector2() * strength;
        }
    }

    private void PrepareFrame()
    {
        _presenting = Enabled || _localOpening >= 0 || _finale?.RainViewer == true;
        if (!_presenting) return;
        _domain ??= new MikaDomainRenderer();
        var screen = KivotosDrawLayersManager.Screen;
        int width = screen.Width, height = screen.Height;
        bool drawDomain = Enabled && !Main.mapFullscreen;
        if (drawDomain) _domain.Prepare(gatherFrame: _finale?.GatherFrame ?? -1);
        if (_localOpening is >= 0 and < MikaExState.OpeningDuration)
            _shatter?.PrepareCapture(width, height);
        if (_localOpening >= MikaExState.OpeningDuration && !Main.mapFullscreen)
            _shatter?.Prepare(width, height, (_localOpening - MikaExState.OpeningDuration) / 60f, MikaShatterTuning.Current);
        var shards = _localOpening >= MikaExState.OpeningDuration && !Main.mapFullscreen ? _shatter?.Composite : null;
        // Keep the domain and its four gather exposures in front of scenery for the whole cast.
        if (drawDomain || shards != null)
            screen.BeforeTiles.Prepare(screen.Batch, drawDomain ? _domain.Composite : null, Visibility, shards);
        if (_localOpening is >= 0 and < 252)
            screen.AboveInterface.Prepare(screen.Batch, _domain.PrepareOpening(_localOpening));
        _finale?.Prepare(screen);
        float night = _finale?.Night ?? 0;
        if (drawDomain) MikaDomainEdge.Prepare(screen, _environment);
        if (drawDomain && !MikaDomainEdge.Partial || night > 0) _environment.Begin(night);
    }

    private bool Capturing => !_captureAttempted && _shatter?.CaptureTarget != null && !Main.mapFullscreen &&
        _localOpening >= MikaExState.OpeningCapture && _localOpening < MikaExState.OpeningDuration;

    private void BeginScene()
    {
        if (!Capturing) return;
        var device = Main.graphics.GraphicsDevice;
        if (device.GetRenderTargets().Length != 0) return;
        device.SetRenderTarget(_shatter.CaptureTarget);
        device.Clear(Color.Black);
    }

    private void EndSceneCapture(On_FilterManager.orig_EndCapture orig, FilterManager manager,
        RenderTarget2D destination, RenderTarget2D source, RenderTarget2D swap, Color clear)
    {
        if (Capturing && manager == Filters.Scene && destination == null && source == Main.screenTarget)
            destination = _shatter.CaptureTarget;
        orig(manager, destination, source, swap, clear);
    }

    private void FinishFrame()
    {
        MikaDomainEdge.Finish();
        _silhouette.End();
        _environment.End();
        if (Capturing) _captureAttempted = _shatter.PresentCapture(KivotosDrawLayersManager.Screen.Batch);
    }

    private void DrawAboveInterface()
    {
        if (!_presenting) return;
        var screen = KivotosDrawLayersManager.Screen;
        _finale?.Draw(screen);
        screen.AboveInterface.Draw(screen.Batch);
    }

    private void BeginSilhouette()
    {
        if (!_environment.Drawing || Main.mapFullscreen) return;
        _silhouette.Begin(Silhouette(ResonanceTick) * Visibility, _environment.Darkness(Visibility));
    }

    private void DrawComposite()
    {
        if (!_presenting || Main.gameMenu || Main.mapFullscreen) return;
        var screen = KivotosDrawLayersManager.Screen;
        if (!screen.BeforeTiles.Ready) return;
        Main.spriteBatch.End();
        try
        {
            if (MikaDomainEdge.Partial) { MikaDomainEdge.DrawSky(screen.Batch); return; }
            if (Enabled) _environment.DrawDomainSky(screen, Visibility);
            screen.BeforeTiles.Draw(screen.Batch);
        }
        finally
        {
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        }
    }

    // Hit motes retain their synchronized positions and expiry counts, even when the camera moves.
    public KivotosDrawLayer LayerToRenderTo => KivotosDrawLayer.BeforeProjectiles;
    private void CollectSparks(List<IPixelatedRenderer> layer)
    {
        if (Enabled && _domain != null && !Main.mapFullscreen && !PaintDemo && CompositionDemo == null && MikaDomainStars.HasSparks)
            layer.Add(this);
    }
    public void RenderPixelated(SpriteBatch batch) => MikaDomainStars.DrawSparks(batch, _domain);

    public override void Unload()
    {
        KivotosDrawLayersManager.PrepareFrame -= PrepareFrame;
        KivotosDrawLayersManager.BeginScene -= BeginScene;
        On_FilterManager.EndCapture -= EndSceneCapture;
        KivotosDrawLayersManager.BeforeTiles -= DrawComposite;
        KivotosDrawLayersManager.BeforeEntities -= BeginSilhouette;
        KivotosDrawLayersManager.AfterTerrain -= _silhouette.EndTerrain;
        KivotosDrawLayersManager.AfterEntities -= _silhouette.End;
        KivotosDrawLayersManager.FinishFrame -= FinishFrame;
        KivotosDrawLayersManager.AboveInterface -= DrawAboveInterface;
        PixelatedRenderManager.CollectBeforeProjectiles -= CollectSparks;
        Reset();
        _silhouette?.Dispose();
        _environment?.Dispose();
        _music?.Dispose();
        _cues=Array.Empty<MikaResonanceRenderer.AudioCue>();
        var renderer=_domain;var shatter=_shatter;_domain=null;_shatter=null;
        var finale=_finale;_finale=null;
        Main.QueueMainThreadAction(()=>{renderer?.Dispose();shatter?.Dispose();finale?.Dispose();});
    }
}
