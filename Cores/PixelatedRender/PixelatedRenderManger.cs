using KivotosMod.Assets.Register;
using KivotosMod.Globals.Database.Enums;
using KivotosMod.Globals.Methods;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace KivotosMod.Cores.PixelatedRender
{
    public class PixelatedRenderManager : ModSystem
    {
        public static bool BeginDrawProj = false;
        public static bool IsRenderingToTarget { get; private set; }
        internal static event System.Action<List<IPixelatedRenderer>> CollectBeforeProjectiles;
        internal static event System.Action<List<IPixelatedRenderer>> CollectBeforeDusts;
        public static RenderTarget2D BeforePlayerTarget;
        public static RenderTarget2D BeforeDustTarget;
        public static RenderTarget2D BeforeProjTarget;

        public static RenderTarget2D BeforePlayerTarget_Addictive;
        public static RenderTarget2D BeforeDustTarget_Addictive;

        public static List<IPixelatedRenderer> BeforePlayers = [];
        public static bool BeginDrawBeforePlayers = false;
        public static List<IPixelatedRenderer> BeforeDusts = [];
        public static bool BeginDrawBeforeDusts = false;
        public static List<IPixelatedRenderer> BeforeProjs = [];
        public static bool BeginDrawBeforeProjs = false;

        public static List<IPixelatedRenderer> BeforePlayers_Addictive = [];
        public static bool BeginDrawBeforePlayers_Addictive = false;
        public static List<IPixelatedRenderer> BeforeDusts_Addictive = [];
        public static bool BeginDrawBeforeDusts_Addictive = false;
        // public static Matrix PixelRenderMatrix;
        public override void Load()
        {
            if (Main.dedServ)
                return;
            Main.QueueMainThreadAction(() =>
            {
                BeforePlayerTarget = KivotosMethods.NewRT2D();
                BeforeDustTarget = KivotosMethods.NewRT2D();
                BeforeProjTarget = KivotosMethods.NewRT2D();

                BeforePlayerTarget_Addictive = KivotosMethods.NewRT2D();
                BeforeDustTarget_Addictive = KivotosMethods.NewRT2D();
            });
            On_Main.CheckMonoliths += PrepareRenderTarget;
        }
        public override void Unload()
        {
            if (Main.dedServ)
                return;
            Main.QueueMainThreadAction(() =>
            {
                BeforePlayerTarget?.Dispose();
                BeforePlayerTarget = null;
                BeforeDustTarget?.Dispose();
                BeforeDustTarget = null;
                BeforeProjTarget?.Dispose();
                BeforeProjTarget = null;

                BeforeDustTarget_Addictive?.Dispose();
                BeforeDustTarget_Addictive = null;
                BeforePlayerTarget_Addictive?.Dispose();
                BeforePlayerTarget_Addictive = null;
            });
            On_Main.CheckMonoliths -= PrepareRenderTarget;
        }
        public static void PrepareRenderTarget(On_Main.orig_CheckMonoliths orig)
        {
            if (Main.dedServ || Main.gameMenu)
            {
                orig();
                return;
            }
            orig();
            // 收集所有接口的信息
            BeforePlayers.Clear();
            BeforeDusts.Clear();
            BeforeProjs.Clear();
            BeforePlayers_Addictive.Clear();
            BeforeDusts_Addictive.Clear();
            BeginDrawBeforePlayers = false;
            BeginDrawBeforeDusts = false;
            BeginDrawBeforeProjs = false;
            BeginDrawBeforePlayers_Addictive = false;
            BeginDrawBeforeDusts_Addictive = false;
            CollectBeforeProjectiles?.Invoke(BeforeProjs);
            CollectBeforeDusts?.Invoke(BeforeDusts);
            if (BeginDrawProj || BeforeProjs.Count != 0 || BeforeDusts.Count != 0)
            {
                KivotosMethods.ResetRT2D(ref BeforePlayerTarget);
                KivotosMethods.ResetRT2D(ref BeforeDustTarget);
                KivotosMethods.ResetRT2D(ref BeforeProjTarget);
                KivotosMethods.ResetRT2D(ref BeforePlayerTarget_Addictive);
                KivotosMethods.ResetRT2D(ref BeforeDustTarget_Addictive);
                // 检查所有弹幕，如果弹幕继承了接口，那就会把这个添加到对应图层表单中
                foreach (Projectile projectile in Main.ActiveProjectiles)
                {
                    if (projectile.ModProjectile != null && projectile.ModProjectile is IPixelatedRenderer pRPlayer)
                    {
                        if (pRPlayer.BlendState == BlendState.AlphaBlend)
                        {
                            if (pRPlayer.LayerToRenderTo.HasFlag(KivotosDrawLayer.BeforePlayer))
                                BeforePlayers.Add(pRPlayer);
                            if (pRPlayer.LayerToRenderTo.HasFlag(KivotosDrawLayer.BeforeDusts))
                                BeforeDusts.Add(pRPlayer);
                            if (pRPlayer.LayerToRenderTo.HasFlag(KivotosDrawLayer.BeforeProjectiles))
                                BeforeProjs.Add(pRPlayer);
                        }
                        if (pRPlayer.BlendState == BlendState.Additive)
                        {
                            if (pRPlayer.LayerToRenderTo.HasFlag(KivotosDrawLayer.BeforePlayer))
                                BeforePlayers_Addictive.Add(pRPlayer);
                            if (pRPlayer.LayerToRenderTo.HasFlag(KivotosDrawLayer.BeforeDusts))
                                BeforeDusts_Addictive.Add(pRPlayer);

                        }
                    }
                }

                //收集到绘制到玩家图层前的才绘制
                if (BeforePlayers.Count != 0)
                {
                    DrawToRenderTarget(BeforePlayerTarget, BeforePlayers);
                    BeginDrawBeforePlayers = true;// 打一个可以绘制出来玩家层的标记
                }
                //收集到绘制到粒子图层前的才绘制
                if (BeforeDusts.Count != 0)
                {
                    DrawToRenderTarget(BeforeDustTarget, BeforeDusts);
                    BeginDrawBeforeDusts = true;// 打一个可以绘制出来粒子层的标记
                }
                if (BeforeProjs.Count != 0)
                {
                    DrawToRenderTarget(BeforeProjTarget, BeforeProjs);
                    BeginDrawBeforeProjs = true;// 打一个可以绘制出来弹幕层的标记
                }
                if (BeforeDusts_Addictive.Count != 0)
                {
                    DrawToRenderTarget_Addictive(BeforeDustTarget_Addictive, BeforeDusts_Addictive);
                    BeginDrawBeforeDusts_Addictive = true;
                }
                if (BeforePlayers_Addictive.Count != 0)
                {
                    DrawToRenderTarget_Addictive(BeforePlayerTarget_Addictive, BeforePlayers_Addictive);
                    BeginDrawBeforePlayers_Addictive = true;
                }
                BeginDrawProj = false;
            }
        }
        public static void DrawToRenderTarget(RenderTarget2D renderTarget, List<IPixelatedRenderer> pixelPrimitives)
        {
            DrawToRenderTarget(renderTarget, pixelPrimitives, BlendState.AlphaBlend);
        }
        public static void DrawToRenderTarget_Addictive(RenderTarget2D renderTarget, List<IPixelatedRenderer> pixelPrimitives)
        {
            DrawToRenderTarget(renderTarget, pixelPrimitives, BlendState.Additive);
        }

        internal static bool DrawToRenderTarget(RenderTarget2D renderTarget, List<IPixelatedRenderer> pixelPrimitives,
            BlendState blendState, SpriteBatch batch = null, Effect shader = null)
        {
            if (pixelPrimitives.Count == 0)
                return false;

            GraphicsDevice device = Main.graphics.GraphicsDevice;
            RenderTargetBinding[] previousTargets = device.GetRenderTargets();
            Viewport viewport = device.Viewport;
            bool screen = batch != null;
            batch ??= Main.spriteBatch;
            if (screen) device.Textures[0] = null;
            if (!renderTarget.SwapToTarget())
                return false;

            bool previous = IsRenderingToTarget;
            try
            {
                IsRenderingToTarget = true;
                // Keep the precomposed cracks and domain sharp before the common pixel pass.
                batch.Begin(SpriteSortMode.Deferred, blendState, screen ? SamplerState.PointClamp : Main.DefaultSamplerState,
                    DepthStencilState.None, screen ? RasterizerState.CullNone : Main.Rasterizer, shader);
                try
                {
                    foreach (var drawer in pixelPrimitives) drawer.RenderPixelated(batch);
                }
                finally { batch.End(); }
                return true;
            }
            finally
            {
                IsRenderingToTarget = previous;
                // The screen effect can bind the source and up to four light plates.
                if (screen)
                    for (int i = 0; i < (shader == null ? 1 : 5); i++) device.Textures[i] = null;
                device.SetRenderTargets(previousTargets);
                device.Viewport = viewport;
            }
        }

        public static void On_Main_DrawProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
        {
            // 只有当前面标记启用时才会尝试画出
            if (BeginDrawBeforeProjs)
            {
                Composite(Main.spriteBatch, BeforeProjTarget, Main.GameViewMatrix.TransformationMatrix);
                BeginDrawBeforeProjs = false;
            }
            orig(self);
        }

        // Every layer is rasterized to a full-size target before the single two-pixel pass.
        internal static void Composite(SpriteBatch batch, RenderTarget2D target, Matrix transform,
            BlendState blend = null, SamplerState sampler = null)
        {
            Effect effect = KivotosShaderAssets.Pixelation;
            effect.Parameters["uTargetResolution"].SetValue(target.Size() * .5f);
            batch.Begin(SpriteSortMode.Deferred, blend ?? BlendState.AlphaBlend, sampler ?? Main.DefaultSamplerState,
                DepthStencilState.None, RasterizerState.CullNone, effect, transform);
            try { batch.Draw(target, Vector2.Zero, Color.White); }
            finally { batch.End(); }
        }


        public static void DrawTarget_BeforePlayers(On_Main.orig_DrawPlayers_AfterProjectiles orig, Main self)
        {
            // 只有当前面标记启用时才会尝试画出
            if (BeginDrawBeforePlayers)
            {
                Composite(Main.spriteBatch, BeforePlayerTarget, Main.GameViewMatrix.TransformationMatrix);
                BeginDrawBeforePlayers = false;
            }
            if (BeginDrawBeforePlayers_Addictive)
            {
                Composite(Main.spriteBatch, BeforePlayerTarget_Addictive, Main.GameViewMatrix.TransformationMatrix, BlendState.Additive);
                BeginDrawBeforePlayers_Addictive = false;
            }

            orig(self);
        }
        public static void DrawTarget_BeforeDust(On_Main.orig_DrawDust orig, Main self)
        {
            // 只有当前面标记启用时才会尝试画出
            if (BeginDrawBeforeDusts)
            {
                Composite(Main.spriteBatch, BeforeDustTarget, Main.GameViewMatrix.TransformationMatrix);
                BeginDrawBeforeDusts = false;
            }
            if (BeginDrawBeforeDusts_Addictive)
            {
                Composite(Main.spriteBatch, BeforeDustTarget_Addictive, Main.GameViewMatrix.TransformationMatrix, BlendState.Additive);
                BeginDrawBeforeDusts_Addictive = false;
            }
            orig(self);
        }
    }
}
