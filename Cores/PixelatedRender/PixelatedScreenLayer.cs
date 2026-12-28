using System;
using System.Collections.Generic;
using KivotosMod.Globals.Database.Enums;
using KivotosMod.Globals.Methods;
using Terraria;

namespace KivotosMod.Cores.PixelatedRender;

// Like the meteor pass, rasterize the art and its shader first, then pixelate once.
// Screen layers remain fixed to the viewport, including during camera shake and zoom.
internal sealed class PixelatedScreenLayer : IPixelatedRenderer, IDisposable
{
    private readonly List<IPixelatedRenderer> _drawers;
    private RenderTarget2D _target;
    private Texture2D _art, _foreground;
    private Vector2 _displaySize;
    private float _opacity;
    private bool _ready;
    private readonly BlendState _compositeBlend;
    public KivotosDrawLayer LayerToRenderTo { get; }
    internal bool Ready => _ready;
    internal RenderTarget2D Target => _target;

    internal PixelatedScreenLayer(KivotosDrawLayer layer, BlendState compositeBlend = null)
    {
        LayerToRenderTo = layer;
        _compositeBlend = compositeBlend ?? BlendState.AlphaBlend;
        _drawers = [this];
    }

    internal void Preallocate() => KivotosMethods.ResetRT2D(ref _target);
    internal void Reset() => _ready = false;

    internal void Prepare(SpriteBatch batch, Texture2D art, float opacity = 1, Texture2D foreground = null,
        Effect shader = null, Vector2? displaySize = null)
    {
        _ready = false;
        if (art == null && foreground == null) return;
        KivotosMethods.ResetRT2D(ref _target);
        _art = art;
        _foreground = foreground;
        _displaySize = displaySize ?? (art ?? foreground).Size();
        _opacity = opacity;
        try
        {
            _ready = PixelatedRenderManager.DrawToRenderTarget(_target, _drawers, _compositeBlend, batch, shader);
        }
        finally { _art = _foreground = null; }
    }

    public void RenderPixelated(SpriteBatch batch)
    {
        if (_art != null) DrawCover(batch, _art, _displaySize, _opacity);
        if (_foreground != null) batch.Draw(_foreground, Vector2.Zero, Color.White);
    }

    internal static void DrawCover(SpriteBatch batch, Texture2D texture, Vector2 size, float opacity)
    {
        var view = batch.GraphicsDevice.Viewport;
        float scale = Math.Max(view.Width / size.X, view.Height / size.Y);
        Vector2 center = new(view.Width * .5f, view.Height * .5f);
        batch.Draw(texture, center, null, Color.White * opacity, 0, texture.Size() * .5f,
            size * scale / texture.Size(), SpriteEffects.None, 0);
    }

    internal void Draw(SpriteBatch batch)
    {
        if (_ready) PixelatedRenderManager.Composite(batch, _target, Matrix.Identity,
            blend: _compositeBlend, sampler: SamplerState.PointClamp);
    }

    public void Dispose() => _target?.Dispose();
}
