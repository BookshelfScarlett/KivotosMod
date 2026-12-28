using KivotosMod.Cores.Halos;
using KivotosMod.Cores.MetaballSystem;
using KivotosMod.Cores.ParticlesECS;
using KivotosMod.Cores.ParticleSystem;
using KivotosMod.Cores.PixelatedRender;
using KivotosMod.Cores.ScreenEffect;
using KivotosMod.Globals.Methods;
using MonoMod.Cil;
using System;
using Terraria;
using Terraria.GameContent.Events;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace KivotosMod.Cores
{
    /// <summary>
    /// 模组内的绘制层系统，主要用于管理和控制模组内的绘制顺序和层级。
    /// <br>这个是一个统一管理方案</br>
    /// </summary>
    [Autoload(Side = ModSide.Client)]
    public class KivotosDrawLayersManager : ModSystem
    {
        internal static event Action PrepareFrame, BeginScene, BeforeTiles, BeforeEntities, AfterTerrain, AfterEntities, FinishFrame, AboveInterface;
        internal static event Action<SpriteBatch, Texture2D> TerrainEffects;
        private static KivotosScreenLayer _screen;
        internal static KivotosScreenLayer Screen => _screen ??= new(Main.graphics.GraphicsDevice);
        private RenderTarget2D _terrain;
        private RenderTargetBinding[] _destination;
        private Viewport _viewport;

        public override void Load()
        {
            On_Main.DoDraw += DrawFrame;
            IL_Main.DoDraw += InsertLayers;
            //屏幕暗化效果
            On_Main.DrawBackground += ScreenDarknessSystem.DrawScreenDarkness;
            //光环
            On_Main.DrawProjectiles += BaseHaloManager.DrawHalo;
            //Metaball层级，可以考虑直接分离出去
            On_Main.DrawDust += MetaballManager.DrawRenderTarget;
            //ECS粒子系统
            On_Main.DrawDust += ECSParticleDataManager.DrawParticle_ECS;
            //使用类射弹的实例化粒子
            On_Main.DrawDust += BaseParticleManager.DrawParticles;
            //像素化渲染
            On_Main.DrawProjectiles += PixelatedRenderManager.On_Main_DrawProjectiles;
            On_Main.DrawDust += PixelatedRenderManager.DrawTarget_BeforeDust;
            On_Main.DrawPlayers_AfterProjectiles += PixelatedRenderManager.DrawTarget_BeforePlayers;
        }

        public override void Unload()
        {
            On_Main.DoDraw -= DrawFrame;
            IL_Main.DoDraw -= InsertLayers;
            On_Main.DrawProjectiles -= BaseHaloManager.DrawHalo;
            On_Main.DrawProjectiles -= PixelatedRenderManager.On_Main_DrawProjectiles;
            On_Main.DrawBackground -= ScreenDarknessSystem.DrawScreenDarkness;
            On_Main.DrawDust -= MetaballManager.DrawRenderTarget;
            On_Main.DrawDust -= ECSParticleDataManager.DrawParticle_ECS;
            On_Main.DrawDust -= BaseParticleManager.DrawParticles;
            //像素化渲染
            On_Main.DrawDust -= PixelatedRenderManager.DrawTarget_BeforeDust;
            On_Main.DrawPlayers_AfterProjectiles -= PixelatedRenderManager.DrawTarget_BeforePlayers;
            var screen = _screen;
            var terrain = _terrain;
            _screen = null;
            _terrain = null;
            Main.QueueMainThreadAction(() => { screen?.Dispose(); terrain?.Dispose(); });
        }

        private void DrawFrame(On_Main.orig_DoDraw orig, Main self, GameTime time)
        {
            if (Main.gameMenu) { orig(self, time); return; }
            try
            {
                _screen?.BeginFrame();
                PrepareFrame?.Invoke();
                orig(self, time);
            }
            finally
            {
                // Early returns (map, loading, capture) must not leave a mod target bound.
                RestoreDestination();
                FinishFrame?.Invoke();
            }
            if (!Main.gameMenu) AboveInterface?.Invoke();
        }

        private void InsertLayers(ILContext il)
        {
            var c = new ILCursor(il);
            // Start after the game's optional scene setup, on BOTH sides of its branch.
            if (!c.TryGotoNext(MoveType.After, i => i.MatchCallOrCallvirt<FilterManager>("BeginCapture")) ||
                !c.TryGotoNext(MoveType.AfterLabel, i => i.MatchLdsfld<Main>("spriteBatch")))
                throw new InvalidOperationException("Kivotos: scene start not found");
            c.EmitDelegate<Action>(BeginTerrain);
            // Both cached and direct terrain backgrounds are complete here, before walls and tiles.
            if (!c.TryGotoNext(MoveType.AfterLabel, i => i.MatchLdsfld<Main>("spriteBatch"),
                    i => i.MatchCall(typeof(ScreenDarkness), nameof(ScreenDarkness.DrawBack))))
                throw new InvalidOperationException("Kivotos: background layer not found");
            c.EmitDelegate<Action>(() => BeforeTiles?.Invoke());
            if (!c.TryGotoNext(MoveType.AfterLabel, i => i.MatchLdarg(0), i => i.MatchCall<Main>("DoDraw_WallsTilesNPCs")))
                throw new InvalidOperationException("Kivotos: world layer not found");
            c.EmitDelegate<Action>(() => BeforeEntities?.Invoke());
            if (!c.TryGotoNext(MoveType.AfterLabel, i => i.MatchCall(typeof(SystemLoader), "PostDrawTiles")))
                throw new InvalidOperationException("Kivotos: terrain end not found");
            c.EmitDelegate<Action>(EndTerrain);
            if (!c.TryGotoNext(MoveType.AfterLabel, i => i.MatchLdsfld<Main>("shimmerAlpha")))
                throw new InvalidOperationException("Kivotos: foreground layer not found");
            c.EmitDelegate<Action>(() => AfterEntities?.Invoke());
        }

        // Capture only the scenery. This works even in Retro mode with no engine scene targets.
        private void BeginTerrain()
        {
            BeginScene?.Invoke();
            if (TerrainEffects == null || Main.gameMenu || Main.mapFullscreen || _destination != null) return;
            var device = Main.graphics.GraphicsDevice;
            _viewport = device.Viewport;
            if (_viewport.Width != Main.screenWidth || _viewport.Height != Main.screenHeight) return;
            KivotosMethods.ResetRT2D(ref _terrain);
            _destination = device.GetRenderTargets();
            device.Textures[0] = null;
            device.SetRenderTarget(_terrain);
            device.Clear(Color.Black);
        }

        private void RestoreDestination()
        {
            if (_destination == null) return;
            var device = Main.graphics.GraphicsDevice;
            device.SetRenderTargets(_destination);
            device.Viewport = _viewport;
            _destination = null;
        }

        private void EndTerrain()
        {
            AfterTerrain?.Invoke();
            if (_destination == null) return;
            RestoreDestination();
            var batch = Screen.Batch;
            batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            try { batch.Draw(_terrain, Vector2.Zero, Color.White); }
            finally { batch.End(); }
            try { TerrainEffects?.Invoke(batch, _terrain); }
            finally { batch.GraphicsDevice.Textures[0] = null; }
        }
    }
}
