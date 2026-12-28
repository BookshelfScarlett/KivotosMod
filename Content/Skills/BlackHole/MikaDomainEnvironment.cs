using System;
using KivotosMod.Assets.Register;
using KivotosMod.Cores;
using KivotosMod.Cores.ScreenEffect;
using KivotosMod.Globals.Methods;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;

namespace KivotosMod.Content.Skills.BlackHole;

internal sealed class MikaDomainEnvironment : IDisposable
{
    internal bool Drawing { get; private set; }
    private float _clouds, _lightning, _eclipseLight, _graveyard;
    private bool _eclipse;
    private readonly Vector4[] _stars = new Vector4[420];
    private float _night;
    private float Original => !Drawing ? 1 : _night > 0 ? 1 - _night : 0;

    internal MikaDomainEnvironment()
    {
        // Local fixed seed keeps the same constellations for both players without consuming game RNG.
        var random = new Random(527);
        for (int i = 0; i < _stars.Length; ++i)
            _stars[i] = new Vector4(random.NextSingle(), random.NextSingle(), random.NextSingle(), random.NextSingle());
        On_Main.SetBackColor += SetBackColor;
        On_Main.DrawStarsInBackground += BackgroundStars;
        On_Main.ApplyColorOfTheSkiesToTiles += NightSky;
        On_Main.DrawSunAndMoon += SunAndMoon;
        On_Main.DrawRain += DrawRain;
        On_Filter.IsVisible += FilterVisible;
        On_Filter.Apply += ApplyFilter;
        On_SimpleOverlay.Draw += DrawWeatherOverlay;
        On_SkyManager.DrawDepthRange += DrawSky;
        On_SkyManager.ProcessTileColor += ProcessTileColor;
        On_SkyManager.ProcessCloudAlpha += ProcessCloudAlpha;
    }

    internal void Begin(float night)
    {
        _clouds = Main.cloudAlpha;
        _lightning = Main.lightning;
        _eclipse = Main.eclipse;
        _eclipseLight = Main.eclipseLight;
        _graveyard = Main.GraveyardVisualIntensity;
        Drawing = true;
        _night = night;
        Main.GraveyardVisualIntensity *= Original;
        Main.cloudAlpha *= Original;
        Main.lightning *= Original;
        if (Original <= 0) Main.eclipse = false;
        Main.eclipseLight *= Original;
    }

    internal void End()
    {
        if (!Drawing) return;
        Main.cloudAlpha = _clouds;
        Main.lightning = _lightning;
        Main.eclipse = _eclipse;
        Main.eclipseLight = _eclipseLight;
        Main.GraveyardVisualIntensity = _graveyard;
        _night = 0;
        Drawing = false;
    }

    internal float Darkness(float visibility) => ScreenDarknessSystem.ScaleDarkness(
        _night > 0 ? _night * .48f : visibility * .24f);

    internal void DrawDomainSky(KivotosScreenLayer screen, float visibility) => DrawStars(screen, visibility, true);

    private void BackgroundStars(On_Main.orig_DrawStarsInBackground orig, Main self, Main.SceneArea area, bool artificial)
    {
        if (!Drawing) { orig(self, area, artificial); return; }
        if (Original > 0)
        {
            MikaDomainSilhouette.WeatherOpacity = Original;
            try { orig(self, area, artificial); }
            finally { MikaDomainSilhouette.WeatherOpacity = 1; }
        }
        if (_night <= 0 || artificial) return;
        if (Main.screenPosition.Y < Main.worldSurface * 16 + 16)
            DrawStars(KivotosDrawLayersManager.Screen, _night, false);
    }

    private void DrawStars(KivotosScreenLayer screen, float opacity, bool domain)
    {
        var batch = screen.Batch;
        var view = batch.GraphicsDevice.Viewport;
        float scale = Math.Clamp(view.Height / 900f, .75f, 2f);
        var orb = KivotosTextureAssets.Particle_HRShinyOrbSmall.Value;
        var glint = KivotosTextureAssets.Particle_KiraStar.Value;
        float t = BlackHolePreviewSystem.Ticks / 60f;
        if (domain)
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            batch.Draw(screen.White, view.Bounds, new Color(3, 2, 12) * opacity);
            batch.End();
        }
        // These are straight-alpha ECS textures. SourceAlpha keeps transparent texels out of the light.
        batch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        try
        {
            for (int i = 0; i < _stars.Length; ++i)
            {
                var star = _stars[i];
                float brightness = (.59f + .30f * MathF.Sin(star.X * 341 + t * (1 + star.W * 2))) * opacity;
                var tint = Color.Lerp(new Color(156, 189, 255), new Color(255, 180, 237), star.W);
                var pos = new Vector2(star.X * view.Width, star.Y * view.Height);
                float size = (.024f + .058f * star.Z * star.Z) * scale;
                byte alpha = (byte)(255 * brightness);
                batch.FastDraw(orb, pos, tint with { A = alpha }, 0, orb.Size() * .5f, size, SpriteEffects.None);
                if (i % 13 == 0)
                    batch.FastDraw(glint, pos, Color.White with { A = alpha }, star.W * .4f,
                        glint.Size() * .5f, size * 2.3f, SpriteEffects.None);
            }
        }
        finally { batch.End(); }
    }

    private void NightSky(On_Main.orig_ApplyColorOfTheSkiesToTiles orig)
    {
        orig();
        if (_night <= 0) return;
        Main.ColorOfTheSkies = Color.Lerp(Main.ColorOfTheSkies,new Color(18,22,49),_night);
        Main.tileColor = Color.Lerp(Main.tileColor,new Color(42,45,73),_night);
    }

    private void SunAndMoon(On_Main.orig_DrawSunAndMoon orig, Main self, Main.SceneArea area,
        Color moon, Color sun, float influence)
    {
        if (_night >= 1) return;
        MikaDomainSilhouette.WeatherOpacity = 1 - _night;
        try { orig(self, area, moon, sun, influence); }
        finally { MikaDomainSilhouette.WeatherOpacity = 1; }
    }

    private void SetBackColor(On_Main.orig_SetBackColor orig, Main.InfoToSetBackColor info,
        out Color sunColor, out Color moonColor)
    {
        if (Drawing && _night == 0)
            info = new Main.InfoToSetBackColor { isInGameMenuOrIsServer = info.isInGameMenuOrIsServer };
        orig(info, out sunColor, out moonColor);
    }

    private void DrawRain(On_Main.orig_DrawRain orig, Main self)
    {
        if (Original <= 0) return;
        MikaDomainSilhouette.WeatherOpacity = Original;
        try { orig(self); }
        finally { MikaDomainSilhouette.WeatherOpacity = 1; }
    }

    private bool FilterVisible(On_Filter.orig_IsVisible orig, Filter filter) => Original > 0 && orig(filter);

    private void ApplyFilter(On_Filter.orig_Apply orig, Filter filter)
    {
        if (!Drawing) { orig(filter); return; }
        // Filter.Update normally writes this global multiplier. Restore it before the next pass.
        var shader = filter.GetShader();
        shader.UseGlobalOpacity(filter.Opacity * Original);
        try { orig(filter); }
        finally { shader.UseGlobalOpacity(filter.Opacity); }
    }

    private void DrawWeatherOverlay(On_SimpleOverlay.orig_Draw orig, SimpleOverlay overlay, SpriteBatch batch)
    {
        if (!Drawing || (overlay != Overlays.Scene["Sandstorm"] && overlay != Overlays.Scene["Blizzard"]))
        { orig(overlay, batch); return; }
        if (Original <= 0) return;
        MikaDomainSilhouette.WeatherOpacity = Original;
        try { orig(overlay, batch); }
        finally { MikaDomainSilhouette.WeatherOpacity = 1; }
    }

    private void DrawSky(On_SkyManager.orig_DrawDepthRange orig, SkyManager sky, SpriteBatch batch, float min, float max)
    {
        if (Original <= 0) return;
        float previous = MikaDomainSilhouette.WeatherOpacity;
        MikaDomainSilhouette.WeatherOpacity = Original;
        try { orig(sky, batch, min, max); }
        finally { MikaDomainSilhouette.WeatherOpacity = previous; }
    }

    private Color ProcessTileColor(On_SkyManager.orig_ProcessTileColor orig, SkyManager sky, Color color)
        => !Drawing ? orig(sky, color) : Original == 0 ? color : Color.Lerp(color, orig(sky, color), Original);

    private float ProcessCloudAlpha(On_SkyManager.orig_ProcessCloudAlpha orig, SkyManager sky)
        => !Drawing ? orig(sky) : Original == 0 ? 1 : MathHelper.Lerp(1, orig(sky), Original);

    public void Dispose()
    {
        On_Main.SetBackColor -= SetBackColor;
        On_Main.DrawStarsInBackground -= BackgroundStars;
        On_Main.ApplyColorOfTheSkiesToTiles -= NightSky;
        On_Main.DrawSunAndMoon -= SunAndMoon;
        On_Main.DrawRain -= DrawRain;
        On_Filter.IsVisible -= FilterVisible;
        On_Filter.Apply -= ApplyFilter;
        On_SimpleOverlay.Draw -= DrawWeatherOverlay;
        On_SkyManager.DrawDepthRange -= DrawSky;
        On_SkyManager.ProcessTileColor -= ProcessTileColor;
        On_SkyManager.ProcessCloudAlpha -= ProcessCloudAlpha;
    }
}
