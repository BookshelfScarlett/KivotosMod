using System;
using KivotosMod.Cores.ScreenEffect;
using KivotosMod.Globals.Configs;
using KivotosMod.Globals.Methods;
using Terraria;
using Terraria.ID;
using Terraria.GameContent.Drawing;
using Terraria.GameContent.Liquid;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.ModLoader;
using static KivotosMod.Content.Skills.BlackHole.MikaExDomain;

namespace KivotosMod.Content.Skills.BlackHole;

// Only the world layers are clipped. NPCs behind walls, players, drops, projectiles
// and the UI do not belong to the terrain, even in direct (Retro) lighting.
[Autoload(Side = ModSide.Client)]
public sealed class MikaDomainEdge : ModSystem
{
    private static RenderTarget2D _sky;
    private static bool _terrainPass, _drawingStrip;
    private static bool _partial, _visible;
    private static Vector2 Center => FieldCenter - Main.screenPosition;
    private static float Time => BlackHolePreviewSystem.Ticks * .045f;
    internal static bool Partial => _partial && _visible;
    internal static bool Near(Vector2 eye) => Phased && Within(eye, FieldCenter, Radius + Main.ScreenSize.ToVector2().Length() * .65f);
    internal static bool Inside(Vector2 point) => _visible && _terrainPass && (!_partial || Within(Center, point, Radius));
    internal static void Finish() => _visible = _partial = _terrainPass = false;

    public override void Load()
    {
        IL_TileDrawing.Draw += DirectTiles;
        IL_WallDrawing.DrawWalls += DirectWalls;
        IL_Main.oldDrawWater += DirectLiquid;
        IL_Main.DrawBlack += DirectShadows;
        IL_LiquidRenderer.InternalPrepareDraw += LiquidParticles;
        On_Main.DoDraw_WallsAndBlacks += (orig,self) => { _terrainPass = true; try { orig(self); } finally { _terrainPass = false; } };
        On_Main.DoDraw_Tiles_NonSolid += (orig,self) => { _terrainPass = true; try { orig(self); } finally { _terrainPass = false; } };
        On_Main.DoDraw_Tiles_Solid += (orig,self) => { _terrainPass = true; try { orig(self); } finally { _terrainPass = false; } };
        On_Main.DoDraw_Waterfalls += (orig,self) => { _terrainPass = true; try { orig(self); } finally { _terrainPass = false; } };
        On_Main.DrawWires += (orig,self) => { _terrainPass = true; try { orig(self); } finally { _terrainPass = false; } };
        On_Main.DrawWaters += (orig,self,back) =>
        {
            // Off-screen caches must continue to contain the unmodified world.
            _terrainPass = Main.drawToScreen;
            try { orig(self,back); } finally { _terrainPass = false; }
        };
    }
    // Legacy lighting can bypass SpriteBatch.PushSprite entirely. Filter the
    // source lookups of the direct draw loops, never their persistent tile caches.
    private static bool SkipDirect(int x,int y) => _visible && Main.drawToScreen && Swallowed(x,y);
    private static ILCursor FindCoordinates(ILContext il, out int x, out int y)
    {
        int a = -1, b = -1;
        var c = new ILCursor(il);
        c.GotoNext(MoveType.After, i => i.MatchLdloc(out a), i => i.MatchLdloc(out b), i => i.MatchCall<Tilemap>("get_Item"));
        x = a; y = b;
        return c;
    }
    private static void DirectTiles(ILContext il)
    {
        var c = FindCoordinates(il, out int x, out int y);
        c.GotoNext(MoveType.After, i => i.MatchCall<Tile>("active"));
        c.Emit(OpCodes.Ldloc,x); c.Emit(OpCodes.Ldloc,y);
        c.EmitDelegate<Func<bool,int,int,bool>>((present,a,b) => present && !SkipDirect(a,b));
    }
    private static void DirectWalls(ILContext il)
    {
        var c = FindCoordinates(il, out int x, out int y);
        c.GotoNext(MoveType.After, i => i.MatchCall<Tile>("get_wall"), i => i.OpCode == OpCodes.Ldind_U2);
        c.Emit(OpCodes.Ldloc,x); c.Emit(OpCodes.Ldloc,y);
        c.EmitDelegate<Func<int,int,int,int>>((wall,a,b) => wall != 0 && SkipDirect(a,b) ? 0 : wall);
    }
    // DrawBlack combines consecutive dark tiles into a single rectangle. End
    // that run at the rim, so a shadow cannot extend over the exposed sky.
    private static void DirectShadows(ILContext il)
    {
        var c = FindCoordinates(il, out int x, out int y);
        c.GotoNext(MoveType.After, i => i.MatchCall<Lighting>(nameof(Lighting.Brightness)));
        c.Emit(OpCodes.Ldloc,x); c.Emit(OpCodes.Ldloc,y);
        c.EmitDelegate<Func<float,int,int,float>>((brightness,a,b) => SkipDirect(a,b) ? 1f : brightness);
    }
    private static void DirectLiquid(ILContext il)
    {
        var c = FindCoordinates(il, out int x, out int y);
        c.GotoNext(MoveType.After, i => i.MatchCall<Tile>("get_liquid"), i => i.OpCode == OpCodes.Ldind_U1);
        c.Emit(OpCodes.Ldloc,x); c.Emit(OpCodes.Ldloc,y);
        c.EmitDelegate<Func<int,int,int,int>>((amount,a,b) => amount != 0 && SkipDirect(a,b) ? 0 : amount);
    }
    private static void LiquidParticles(ILContext il)
    {
        // The modern renderer spawns lava bubbles while building its cache.
        // Only suppress particles originating from this specific draw loop.
        var c = new ILCursor(il);
        while (c.TryGotoNext(MoveType.After, i => i.MatchCall<Dust>(nameof(Dust.NewDust))))
            c.EmitDelegate<Func<int,int>>(index =>
            {
                if (Phased && (uint)index < Main.maxDust && Within(FieldCenter, Main.dust[index].position, Radius))
                    Main.dust[index].active = false;
                return index;
            });
    }
    public override void Unload()
    {
        IL_TileDrawing.Draw -= DirectTiles;
        IL_WallDrawing.DrawWalls -= DirectWalls;
        IL_Main.oldDrawWater -= DirectLiquid;
        IL_Main.DrawBlack -= DirectShadows;
        IL_LiquidRenderer.InternalPrepareDraw -= LiquidParticles;
        Finish();
        var sky = _sky; _sky = null;
        Main.QueueMainThreadAction(() => sky?.Dispose());
    }
    internal static void Prepare(KivotosScreenLayer screen, MikaDomainEnvironment environment)
    {
        Finish();
        if (!Phased || Main.mapFullscreen || !screen.BeforeTiles.Ready) return;
        _visible = true;
        var half = Main.ScreenSize.ToVector2() * .5f;
        // The camera is updated after PrepareFrame. Give it extra motion margin.
        _partial = (Center - half).Length() + half.Length() / MathF.Min(1, Main.GameViewMatrix.Zoom.X) + 128 >= Radius;
        if (!_partial) return;
        KivotosMethods.ResetRT2D(ref _sky);
        var device = screen.Batch.GraphicsDevice;
        var targets = device.GetRenderTargets();
        var viewport = device.Viewport;
        try
        {
            device.Textures[0] = null;
            device.SetRenderTarget(_sky);
            device.Clear(Color.Black);
            environment.DrawDomainSky(screen, 1);
            screen.BeforeTiles.Draw(screen.Batch);
        }
        finally { device.SetRenderTargets(targets); device.Viewport = viewport; }
    }
    internal static void DrawSky(SpriteBatch batch)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        try { Strips(batch, _sky, Vector2.Zero, Color.White, true); }
        finally { batch.End(); }
    }
    // Cached terrain is submitted as a single large quad. Draw the two exterior
    // spans of each scanline, coalescing identical runs along a vertical edge.
    private static void Strips(SpriteBatch batch, Texture2D texture, Vector2 pos, Color tint, bool sky)
    {
        Vector2 center = (sky ? Vector2.Transform(Center, Main.Transform) : Center) - pos;
        Vector2 zoom = sky ? Main.GameViewMatrix.Zoom : Vector2.One;
        int width = texture.Width, height = texture.Height;
        int start = 0, left = 0, right = 0;
        float r = Radius * zoom.X;
        void Span(int x, int w, int end)
        {
            if (w > 0 && end > start)
                batch.Draw(texture, pos + new Vector2(x,start), new Rectangle(x,start,w,end-start),tint);
        }
        for (int y = 0; y <= height; y++)
        {
            float dy = (y + .5f - center.Y) * zoom.X / zoom.Y;
            float radius = MathF.Sqrt(MathF.Max(0, r*r - dy*dy));
            int a = (int)Math.Clamp(center.X - radius + .5f, 0, width);
            int b = (int)Math.Clamp(center.X + radius + .5f, 0, width);
            if (a == b) a = b = 0;
            if (y != height && a == left && b == right) continue;
            if (sky) Span(left,right-left,y);
            else { Span(0,left,y); Span(right,width-right,y); }
            start = y; left = a; right = b;
        }
    }
    internal static bool Suppress(SpriteBatch batch, Texture2D texture, Vector2 pos, Vector2 size, Color color)
    {
        if (!_visible || _drawingStrip || batch != Main.spriteBatch) return false;
        if (!_terrainPass && texture != Main.waterTarget) return false;
        if (!_partial) return true;
        if (texture is RenderTarget2D && size.X == texture.Width && size.Y == texture.Height)
        {
            _drawingStrip = true;
            try { Strips(batch, texture, pos, color, false); }
            finally { _drawingStrip = false; }
            return true;
        }
        return Within(Center, pos + size * .5f, Radius);
    }
    public override void PostDrawTiles()
    {
        if (!_visible || !Phased || Main.mapFullscreen || (!_partial && Terrain != MikaTerrainMode.KeepPlatforms)) return;
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
        try
        {
            if (Terrain == MikaTerrainMode.KeepPlatforms) DrawPlatforms(batch);
            if (_partial) DrawRim(batch);
        }
        finally { batch.End(); }
    }
    private static void DrawPlatforms(SpriteBatch batch)
    {
        Vector2 half = Main.ScreenSize.ToVector2() * .5f;
        Vector2 origin = Main.screenPosition + half, reach = half / Main.GameViewMatrix.Zoom + new Vector2(32);
        var min = (origin - reach).ToTileCoordinates(); var max = (origin + reach).ToTileCoordinates();
        for (int x = Math.Max(0,min.X); x <= Math.Min(max.X,Main.maxTilesX-1); x++)
        for (int y = Math.Max(0,min.Y); y <= Math.Min(max.Y,Main.maxTilesY-1); y++)
        {
            Tile t = Main.tile[x,y];
            if (!t.HasTile || !TileID.Sets.Platforms[t.TileType] || !Swallowed(x,y)) continue;
            Main.instance.LoadTiles(t.TileType);
            var texture = Main.instance.TilesRenderer.GetTileDrawTexture(t,x,y);
            var color = Color.Lerp(Lighting.GetColor(x,y), Color.White, .42f);
            batch.Draw(texture, new Vector2(x * 16, y * 16) - Main.screenPosition,
                new Rectangle(t.TileFrameX,t.TileFrameY,16,16),t.IsActuated ? color * .45f : color);
        }
    }
    private static void DrawRim(SpriteBatch batch)
    {
        Vector2 center = Center, view = Main.ScreenSize.ToVector2() * .5f;
        float angle = (view - center).ToRotation();
        float arc = (view.Length() / Main.GameViewMatrix.Zoom.X + 100) / Radius;
        float phase = Time;
        var white = global::KivotosMod.Cores.KivotosDrawLayersManager.Screen.White;
        Vector2 Point(float a) => center + a.ToRotationVector2() *
            (Radius + 2.3f * MathF.Sin(a * 113 + phase) + 1.4f * MathF.Sin(a * 251 - phase * 1.4f));
        Vector2 last = Point(angle - arc);
        for (float a = angle - arc + .001f; a < angle + arc; a += .001f)
        {
            Vector2 next = Point(a), dir = next - last;
            float length = dir.Length() + .65f, rotation = dir.ToRotation();
            void Stroke(float width, Color color) => batch.Draw(white, last, null, color, rotation,
                new Vector2(0,.5f), new Vector2(length,width), SpriteEffects.None, 0);
            Stroke(38, new Color(28, 6, 52, 0));
            Stroke(23, new Color(54, 14, 81, 0));
            Stroke(13, new Color(113, 53, 159, 36));
            Stroke(6, new Color(220, 158, 255, 210));
            Stroke(2, new Color(255, 234, 255, 245));
            last = next;
        }
    }
}
