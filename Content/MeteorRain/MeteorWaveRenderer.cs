using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace KivotosMod.Content.MeteorRain;

internal static class MeteorWaveRenderer
{
    internal static void Draw(SpriteBatch batch, Effect effect, List<MeteorImpact.Wave> waves, Vector2 camera,
        Matrix view, Texture2D terrain, Texture2D pixel)
    {
        GraphicsDevice device = batch.GraphicsDevice;
        int w = device.Viewport.Width, h = device.Viewport.Height;
        Vector2 zoom = new(Vector2.TransformNormal(Vector2.UnitX, view).Length(),
            Vector2.TransformNormal(Vector2.UnitY, view).Length());
        // Every wave samples the same immutable Kivotos terrain, including in Retro lighting.
        DrawPass(true);
        DrawPass(false);

        void DrawPass(bool distort)
        {
            bool started = false;
            try
            {
                foreach (var wave in waves)
                {
                    Vector2 center = Vector2.Transform(wave.Center - camera, view);
                    Vector2 scale = zoom * wave.Scale;
                    Vector2 extent = (wave.Radius + 4f * (17f + 15f * wave.Time) + 8f) * scale;
                    int left = Math.Max(0, (int)MathF.Floor(center.X - extent.X));
                    int top = Math.Max(0, (int)MathF.Floor(center.Y - extent.Y));
                    int right = Math.Min(w, (int)MathF.Ceiling(center.X + extent.X));
                    int bottom = Math.Min(h, (int)MathF.Ceiling(center.Y + extent.Y));
                    if (right <= left || bottom <= top) continue;
                    if (!started)
                    {
                        effect.CurrentTechnique = effect.Techniques[distort ? "MeteorImpact" : "DirectLight"];
                        batch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                            DepthStencilState.None, RasterizerState.CullNone, effect);
                        started = true;
                    }
                    Rectangle area = new(left, top, right - left, bottom - top);
                    var p = effect.Parameters;
                    p["uScreen"].SetValue(new Vector4(w, h, center.X, center.Y));
                    p["uScale"].SetValue(scale);
                    p["uWave"].SetValue(new Vector4(wave.Radius, wave.Time, wave.Strength, wave.Inset));
                    p["uLight"].SetValue(wave.Light);
                    if (distort) batch.Draw(terrain, area, area, Color.White);
                    else
                    {
                        p["uBounds"].SetValue(new Vector4(left, top, area.Width, area.Height));
                        batch.Draw(pixel, area, Color.White);
                    }
                }
            }
            finally { if (started) batch.End(); }
        }
    }
}
