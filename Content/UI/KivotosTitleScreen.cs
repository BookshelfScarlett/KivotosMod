using System;
using Microsoft.Xna.Framework.Input;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace KivotosMod.Content.UI;

[Autoload(Side = ModSide.Client)]
public sealed class KivotosTitleScreen : ModSystem
{
    private const string Invite = "https://discord.gg/WYx7xDCSQc";
    private static bool _layoutAvailable;
    internal static bool Active => _layoutAvailable && Main.gameMenu && Main.menuMode == 0
        && MenuLoader.CurrentMenu is KivotosModMenu;

    internal static bool ShowingCredits => Main.MenuUI?.CurrentState is ContributorList;

    public override void Load()
    {
        IL_Main.DrawMenu += PositionButtons;
        On_Main.DrawSocialMediaButtons += (orig, color, offset) => { if (!Active) orig(color, offset); };
        On_Main.DrawtModLoaderSocialMediaButtons += (orig, color, offset) => { if (!Active) orig(color, offset); };
        On_Main.DrawVersionNumber += DrawFooter;
    }

    // Keep the game's own action, focus, controller navigation, and hover scale. The same
    // local coordinates are used for drawing and hit testing. Resolve them by their uses.
    private delegate void Layout(ref int x, ref int y, ref int step, float[] scales, bool[] left, int count);
    private void PositionButtons(ILContext il)
    {
        _layoutAvailable = false;
        int x = -1, y = -1, step = -1, scales = -1, left = -1, count = -1;
        var c = new ILCursor(il);
        if (!c.TryGotoNext(i => i.MatchLdsfld<Main>(nameof(Main.screenWidth)), i => i.MatchLdcI4(2),
                i => i.MatchDiv(), i => i.MatchStloc(out x)) ||
            !c.TryGotoNext(i => i.MatchNewarr<float>(), i => i.MatchStloc(out scales),
                i => i.MatchLdsfld<Main>("maxMenuItems"), i => i.MatchNewarr<bool>(), i => i.MatchStloc(out left)) ||
            !c.TryGotoNext(i => i.MatchLdloc(scales), i => i.MatchLdloca(out y), i => i.MatchLdloca(out step),
                i => i.MatchLdloca(out _), i => i.MatchLdloca(out count),
                i => i.Operand is MethodReference { Name: "AddMenuButtons" }) ||
            !c.TryGotoNext(i => i.MatchStsfld<Main>("GameAskedToQuit")) ||
            !c.TryGotoNext(i => i.Operand is FieldReference { Name: "pendingErrorMessages" }))
        {
            Mod.Logger.Warn("Kivotos title layout unavailable for this tML build. Keeping native menu controls.");
            return;
        }
        c.Emit(OpCodes.Ldloca, il.Body.Variables[x]);
        c.Emit(OpCodes.Ldloca, il.Body.Variables[y]);
        c.Emit(OpCodes.Ldloca, il.Body.Variables[step]);
        c.Emit(OpCodes.Ldloc, il.Body.Variables[scales]);
        c.Emit(OpCodes.Ldloc, il.Body.Variables[left]);
        c.Emit(OpCodes.Ldloc, il.Body.Variables[count]);
        c.EmitDelegate<Layout>(ApplyLayout);
        _layoutAvailable = true;
    }

    private static int Margin => Math.Clamp(Main.screenWidth / 17, 32, 108);
    private static int TitleWidth => Math.Min(Main.screenWidth / 3, (int)(Main.screenHeight * .43f));
    private static void ApplyLayout(ref int x, ref int y, ref int step, float[] scales, bool[] left, int count)
    {
        if (!Active) return;
        int h = Main.screenHeight;
        x = Margin;
        step = Math.Min(58, (h - 105 - (int)(h * .26f)) / Math.Max(count, 1));
        y = Math.Min((int)(h * .36f), h - 88 - count * step);
        for (int i = 0; i < Math.Min(count, Math.Min(left.Length, scales.Length)); i++)
        {
            left[i] = true;
            scales[i] = step / 55f;
        }
    }

    internal static void DrawHeader(SpriteBatch sb, Texture2D logo, float time)
    {
        int h = Main.screenHeight;
        float scale = TitleWidth / 304f * (1f + .022f * MathF.Sin(time * 2.3f));
        sb.Draw(logo, new Vector2(Margin + TitleWidth * .5f, h * .143f), null, Color.White,
            0f, new Vector2(180f, 84f), scale, SpriteEffects.None, 0);
    }

    private static void DrawFooter(On_Main.orig_DrawVersionNumber orig, Color color, float offset)
    {
        if (!Active) { orig(color, offset); return; }
        var sb = Main.spriteBatch;
        float scale = Math.Clamp(Main.screenWidth / 1380f, .72f, 1f);
        int row = (int)(27 * scale);
        int bottom = Main.screenHeight - row - 10;
        Utils.DrawBorderString(sb, $"tModLoader v{BuildInfo.tMLVersion}", new Vector2(16, bottom - row), Color.White, scale);
        Utils.DrawBorderString(sb, "Terraria " + Main.versionNumber, new Vector2(16, bottom), Color.White, scale);
        if (Link(KText.Get("Menu.Contributors"), bottom - row, scale))
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Main.menuMode = MenuID.FancyUI;
            Main.MenuUI.SetState(new ContributorList());
        }
        else if (Link(KText.Get("Menu.Invite"), bottom, scale))
        {
            SoundEngine.PlaySound(SoundID.MenuOpen);
            Utils.OpenToURL(Invite);
        }
    }

    private static bool Link(string label, int y, float scale)
    {
        var font = FontAssets.MouseText.Value;
        Vector2 size = font.MeasureString(label) * scale;
        int x = Main.screenWidth - 18 - (int)Math.Ceiling(size.X);
        bool hover = new Rectangle(x - 4, y, (int)size.X + 8, (int)(26 * scale)).Contains(Main.mouseX, Main.mouseY);
        Utils.DrawBorderString(Main.spriteBatch, label, new Vector2(x, y), hover ? Color.Gold : Color.White, scale);
        if (!hover || !Main.hasFocus || !Main.mouseLeft || !Main.mouseLeftRelease) return false;
        Main.mouseLeftRelease = false;
        return true;
    }

    private sealed class Credits : UIElement
    {
        private static readonly string[] Roles = ["Plan", "Art", "Code", "Music", "Illustration", "Sound", "Source", "Thanks"];

        protected override void DrawSelf(SpriteBatch batch)
        {
            var box = GetDimensions();
            var font = FontAssets.MouseText.Value;
            float middle = MathF.Round(box.X + box.Width / 2);
            // 14 pt and 10.5 pt at 96 dpi. Reserve one empty line between roles.
            float line = Math.Min(21, box.Height / 26f);
            float y = box.Y + (box.Height - 26 * line) * .5f;
            void Center(string label, float size, Color color, bool bold = false)
            {
                var extent = font.MeasureString(label);
                float scale = Math.Min((box.Width - 12) / Math.Max(1, extent.X), size / 18 * Math.Min(1, line / 19));
                Vector2 pos = new(middle, MathF.Round(y));
                Vector2 origin = new(extent.X / 2, 0);
                batch.DrawString(font, label, pos, color, 0, origin, scale, SpriteEffects.None, 0);
                if (bold) batch.DrawString(font, label, pos + Vector2.UnitX, color, 0, origin, scale, SpriteEffects.None, 0);
            }
            Center(KText.Get("Menu.Contributors"), 18.67f, Color.White, true);
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)middle - 39, (int)(y + line * 1.65f), 78, 2), new Color(116, 220, 255));
            y += line * 2.4f;
            foreach (string role in Roles)
            {
                Center(KText.Get("Credits." + role), 14, new Color(129, 223, 255));
                y += line;
                Center(KText.Get("Credits.Names." + role), 14, Color.White);
                y += line * 2;
            }
        }
    }

    private sealed class ContributorList : UIState
    {
        public override void OnInitialize()
        {
            var panel = new UIPanel { HAlign = .5f, VAlign = .5f, BackgroundColor = new Color(20, 45, 73, 235),
                BorderColor = new Color(114, 211, 245) };
            panel.Width.Set(-36, 1);
            panel.MaxWidth.Set(760, 0);
            panel.Height.Set(-28, 1);
            panel.MaxHeight.Set(622, 0);
            Append(panel);
            var credits = new Credits();
            credits.Width.Set(0, 1);
            credits.Height.Set(-54, 1);
            panel.Append(credits);
            var back = new UITextPanel<string>(KText.Get("Menu.Back")) { HAlign = .5f, VAlign = 1f };
            back.Width.Set(180, 0);
            back.OnLeftClick += (_, _) => Close();
            back.OnMouseOver += (_, _) => back.TextColor = Color.Gold;
            back.OnMouseOut += (_, _) => back.TextColor = Color.White;
            panel.Append(back);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (Main.keyState.IsKeyDown(Keys.Escape) && !Main.oldKeyState.IsKeyDown(Keys.Escape)) Close();
        }

        private static void Close()
        {
            SoundEngine.PlaySound(SoundID.MenuClose);
            Main.MenuUI.SetState(null);
            Main.menuMode = 0;
        }
    }
}
