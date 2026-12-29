
using KivotosMod.Globals.Database.Enums;

namespace KivotosMod.Cores.PixelatedRender
{
    /// <summary>
    /// 弹幕支持 BeforePlayer、BeforeDusts 和使用 AlphaBlend 的 BeforeProjectiles。
    /// 屏幕特效使用 BeforeTiles 和 AboveInterface。
    /// </summary>
    public interface IPixelatedRenderer
    {
        BlendState BlendState => BlendState.AlphaBlend;
        KivotosDrawLayer LayerToRenderTo => KivotosDrawLayer.BeforeDusts;
        void RenderPixelated(SpriteBatch spriteBatch);
    }
}
