using KivotosMod.Cores.PixelatedRender;
using KivotosMod.Globals.Database.Enums;
using System;

namespace KivotosMod.Cores.ScreenEffect;

// The batch and shader surface belong to the mod. All coordinates here are physical pixels.
internal sealed class KivotosScreenLayer : IDisposable
{
    internal readonly SpriteBatch Batch;
    internal readonly PixelatedScreenLayer BeforeTiles = new(KivotosDrawLayer.BeforeTiles);
    internal readonly PixelatedScreenLayer AboveInterface = new(KivotosDrawLayer.AboveInterface);
    internal readonly Texture2D White;
    internal int Width => Batch.GraphicsDevice.PresentationParameters.BackBufferWidth;
    internal int Height => Batch.GraphicsDevice.PresentationParameters.BackBufferHeight;

    internal KivotosScreenLayer(GraphicsDevice device)
    {
        Batch = new SpriteBatch(device);
        White = new Texture2D(device, 1, 1);
        White.SetData(new[] { Color.White });
    }

    internal void BeginFrame()
    {
        BeforeTiles.Reset();
        AboveInterface.Reset();
    }

    // A video may be packed NV12, so its display dimensions differ from its texture dimensions.
    internal void Cover(Texture2D texture, int width, int height, float opacity, Effect effect)
    {
        Batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try { PixelatedScreenLayer.DrawCover(Batch, texture, new(width, height), opacity); }
        finally { Batch.End(); }
    }

    public void Dispose()
    {
        BeforeTiles.Dispose();
        AboveInterface.Dispose();
        White.Dispose();
        Batch.Dispose();
    }
}
