using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics;

namespace KivotosMod.Content.Skills.BlackHole;

internal sealed class MikaDomainSilhouette : IDisposable
{
    private delegate void SpriteDraw(SpriteBatch batch, Texture2D texture, float sx, float sy, float sw, float sh,
        float dx, float dy, float dw, float dh, Color color, float ox, float oy, float sin, float cos, float depth, byte effects);
    private delegate void TileDraw(TileBatch batch, Texture2D texture, Vector4 destination, Rectangle? source,
        VertexColors colors, float rotation, Vector2 origin, SpriteEffects effects, float depth);

    private readonly Hook _spriteHook;
    private readonly Hook _tileHook;
    private float _brightness = 1f;
    internal static float WeatherOpacity = 1f;

    internal MikaDomainSilhouette()
    {
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
        _spriteHook = new Hook(typeof(SpriteBatch).GetMethod("PushSprite", instance), DrawSprite);
        _tileHook = new Hook(typeof(TileBatch).GetMethod("InternalDraw", instance), DrawTile);
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers += DrawPlayer;
        On_Main.DrawMap += DrawMap;
        On_Main.DrawNPC += DrawNpc;
    }

    private float _effectBrightness = 1, _entityBrightness = 1;
    internal void Begin(float silhouette, float darkness)
    {
        _effectBrightness = 1 - silhouette;
        _brightness = _entityBrightness = _effectBrightness * (1 - darkness);
    }
    // A night tint affects terrain and actors. Only the resonance blackout covers effects too.
    internal void EndTerrain() => _brightness = _effectBrightness;
    internal void End() => _brightness = _effectBrightness = _entityBrightness = 1;

    private static Color Tint(Color color, float brightness)
    {
        // Keep the source coverage so the backdrop remains visible through transparent pixels.
        if (brightness == 0) { color.PackedValue &= 0xFF000000u; return color; }
        color.R = (byte)(color.R * brightness);
        color.G = (byte)(color.G * brightness);
        color.B = (byte)(color.B * brightness);
        return color;
    }

    private void DrawSprite(SpriteDraw orig, SpriteBatch batch, Texture2D texture, float sx, float sy, float sw, float sh,
        float dx, float dy, float dw, float dh, Color color, float ox, float oy, float sin, float cos, float depth, byte effects)
    {
        if (MikaDomainEdge.Suppress(batch,texture,new Vector2(dx,dy),new Vector2(dw,dh),color)) return;
        if (WeatherOpacity < 1f) color *= WeatherOpacity;
        if (_brightness < 1f && batch == Main.spriteBatch)
            color = Tint(color, color.A == 0 ? _effectBrightness : _brightness);
        orig(batch, texture, sx, sy, sw, sh, dx, dy, dw, dh, color, ox, oy, sin, cos, depth, effects);
    }

    private void DrawTile(TileDraw orig, TileBatch batch, Texture2D texture, Vector4 destination, Rectangle? source,
        VertexColors colors, float rotation, Vector2 origin, SpriteEffects effects, float depth)
    {
        if (MikaDomainEdge.Inside(new Vector2(destination.X + 8, destination.Y + 8))) return;
        if (_brightness < 1f)
        {
            colors.TopLeftColor = Tint(colors.TopLeftColor, _brightness);
            colors.TopRightColor = Tint(colors.TopRightColor, _brightness);
            colors.BottomLeftColor = Tint(colors.BottomLeftColor, _brightness);
            colors.BottomRightColor = Tint(colors.BottomRightColor, _brightness);
        }
        orig(batch, texture, destination, source, colors, rotation, origin, effects, depth);
    }

    private void DrawPlayer(On_PlayerDrawLayers.orig_DrawPlayer_RenderAllLayers orig, ref PlayerDrawSet info)
    {
        // Player vertices use SpriteDrawBuffer rather than the world SpriteBatch.
        if (_entityBrightness < 1f)
        {
            var sprites = info.DrawDataCache;
            for (int i = 0; i < sprites.Count; i++)
            {
                DrawData sprite = sprites[i];
                sprite.color = Tint(sprite.color, sprite.color.A == 0 ? _effectBrightness : _entityBrightness);
                sprites[i] = sprite;
            }
        }
        orig(ref info);
    }

    private void DrawNpc(On_Main.orig_DrawNPC orig, Main self, int index, bool behindTiles)
    {
        float previous = _brightness;
        _brightness = _entityBrightness;
        try { orig(self, index, behindTiles); }
        finally { _brightness = previous; }
    }

    private void DrawMap(On_Main.orig_DrawMap orig, Main self, GameTime time)
    {
        float brightness = _brightness;
        _brightness = 1;
        try { orig(self, time); }
        finally { _brightness = brightness; }
    }

    public void Dispose()
    {
        On_Main.DrawMap -= DrawMap;
        On_Main.DrawNPC -= DrawNpc;
        On_PlayerDrawLayers.DrawPlayer_RenderAllLayers -= DrawPlayer;
        _tileHook.Dispose();
        _spriteHook.Dispose();
    }
}
