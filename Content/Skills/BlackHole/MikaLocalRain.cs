using System;
using System.Collections.Generic;
using KivotosMod.Content.MeteorRain;
using KivotosMod.Cores.PixelatedRender;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Utilities;

namespace KivotosMod.Content.Skills.BlackHole;

// A viewer can be many screens from the caster, on completely different terrain.
// These are local draw records only. They occupy no projectile slots and cannot hit NPCs.
internal sealed class MikaLocalRain : IPixelatedRenderer, IDisposable
{
    private readonly List<Drop> _drops = new(24);
    private MikaRainClock _clock;
    private UnifiedRandom _random;
    private float _lane;
    private int _lastTick;

    internal MikaLocalRain() => PixelatedRenderManager.CollectBeforeDusts += Collect;
    public void Dispose() => PixelatedRenderManager.CollectBeforeDusts -= Collect;
    private void Collect(List<IPixelatedRenderer> layer)
    {
        if (_drops.Count > 0 && !Main.mapFullscreen) layer.Add(this);
    }

    internal void Reset()
    {
        _drops.Clear();
        _random = null;
        _clock = default;
        _lane = _lastTick = 0;
    }

    internal void Tick(MikaExState state, Vector2 center)
    {
        var movie = state.Movie;
        int now = state.MovieTick;
        if (now >= movie.RainEnd) { _drops.Clear(); return; }
        if (now < movie.RainStart || now <= _lastTick) return;
        _random ??= new UnifiedRandom(MikaExDomain.Serial);
        // Skip stale launches on late entry. Catch up short snapshot jumps with
        // the same spacing, emitting particles only for the frame being shown.
        int first = Math.Max(_lastTick + 1, movie.RainStart);
        int visibleFrom = _lastTick == 0 ? now : Math.Max(first, now - 12);
        for (int t = first; t <= now; t++)
        {
            if (t >= visibleFrom)
                for (int i = _drops.Count - 1; i >= 0; i--)
                    if (!_drops[i].Advance(t == now)) _drops.RemoveAt(i);
            if (!_clock.Advance(movie, t)) continue;
            var shot = MeteorRainStaff.Roll(_random, center, Main.ScreenSize.ToVector2() * .5f,
                Main.GameViewMatrix.Zoom, ref _lane);
            if (t >= visibleFrom) _drops.Add(new Drop(shot, center));
        }
        _lastTick = now;
    }

    public void RenderPixelated(SpriteBatch batch)
    {
        foreach (var drop in _drops) drop.Draw(batch);
    }

    private sealed class Drop(MeteorRainStaff.Launch shot, Vector2 center)
    {
        private const float Burst = MeteorPanel.Burst * .01f;
        private readonly float _scale = shot.Scale * MeteorRainMath.AtlasScale;
        private readonly float _heading = shot.Velocity.ToRotation() - MathHelper.PiOver2;
        private readonly int _width = Math.Clamp((int)(48f * shot.Scale), 12, 160);
        private Vector2 _position = shot.Start;
        private MikaStarFlight _flight = new(center, Main.LocalPlayer.height, Main.rand.Next(19));
        private float _age, _credit;
        private int _impact = -1;
        private bool _emitted;
        private float BurstAge => _impact < 0 ? -MeteorImpact.ExposureTicks : _impact / (float)RainStar.Steps;

        internal bool Advance(bool show)
        {
            for (int i = 0; i < RainStar.Steps; i++)
            {
                _age += 1f / RainStar.Steps;
                if (_impact >= 0) { _impact++; continue; }
                if (_flight.Impact(_position, shot.Velocity, _width, RainStar.Steps) || _age + shot.Trail >= RainStar.FlightTicks)
                { _impact = 0; continue; }
                foreach (var npc in Main.ActiveNPCs)
                    if (!npc.friendly && !npc.CountsAsACritter && MikaExDomain.CanStrike(npc) &&
                        MeteorRainMath.CircleIntersects(_position, _width * .5f, npc.Hitbox)) { _impact = 0; break; }
                if (_impact < 0) _position += shot.Velocity;
            }
            if (BurstAge >= MeteorImpact.SparkTicks) return false;
            if (show) RainStar.Emit(_position, shot.Velocity, _age, BurstAge, _scale, Burst, ref _credit, ref _emitted);
            return true;
        }

        internal void Draw(SpriteBatch batch) => RainStar.DrawEffect(batch, _position, _scale, _heading,
            _age, shot.Trail, shot.Phase, BurstAge, Burst);
    }
}
