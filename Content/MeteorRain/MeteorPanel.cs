using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace KivotosMod.Content.MeteorRain;

public sealed class MeteorPanel : ModSystem
{
    internal const int Angle = -27, Rate = 15, Speed = 3557, Radius = 15, Size = 50, Burst = 78;
    internal static readonly int[] Values = { Angle, Rate, Speed, Radius, Size, Burst };
    private static readonly (string Label, int Min, int Max, int Default, string Unit)[] Rows =
    {
        ("Meteor.Angle", -180, 180, Angle, "°"),
        ("Meteor.Rate", 1, 30, Rate, "Meteor.Count"),
        ("Meteor.Speed", 100, 4000, Speed, "px/s"),
        ("Meteor.Radius", 1, 50, Radius, "Meteor.Tiles"),
        ("Meteor.Size", 25, 200, Size, "%"),
        ("Meteor.Burst", 25, 250, Burst, "%")
    };
    private static PanelState panel;
    private UserInterface userInterface;
    private bool rightWasDown;
    internal static bool Open { get; private set; }
    internal static bool BlocksMouse => Open && panel != null
        && (panel.Captured || panel.Window.ContainsPoint(Main.MouseScreen));

    public override void Load()
    {
        if (Main.dedServ) return;
        userInterface = new UserInterface();

    }
    public override void Unload()
    {
        Open = false; panel = null; userInterface = null;
    }
    public override void OnWorldUnload()
    {
        Open = false; rightWasDown = false; MeteorRainStaff.PreviewTicks = 0;
        panel?.Release(); userInterface?.SetState(null);
    }
    public override void UpdateUI(GameTime gameTime)
    {
        bool toggle = Main.mouseRight && !rightWasDown;
        rightWasDown = Main.mouseRight;
        if (Main.gameMenu || Main.LocalPlayer.dead || Main.LocalPlayer.HeldItem.ModItem is not MeteorRainStaff) Open = false;
        else if (toggle && (Open || !Main.LocalPlayer.mouseInterface)) Open = !Open;
        if (!Open)
        {
            panel?.Release();
            if (userInterface?.CurrentState != null) userInterface.SetState(null);
            return;
        }
        if (panel == null || panel.Language != KText.CurrentColumn)
        {
            panel = new PanelState();
            panel.Activate();
        }
        if (userInterface.CurrentState != panel) userInterface.SetState(panel);
        userInterface.Update(gameTime);
    }
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int i = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (i >= 0 && Open) layers.Insert(i, new LegacyGameInterfaceLayer("KivotosMod: Meteor Rain", () =>
        {
            userInterface.Draw(Main.spriteBatch, new GameTime());
            return true;
        }, InterfaceScaleType.UI));
    }

    private sealed class PanelState : UIState
    {
        internal readonly int Language = KText.CurrentColumn;
        internal UIPanel Window;
        internal bool Captured => moving || slider >= 0;
        private bool moving;
        private int slider = -1;
        private Vector2 grab;
        private readonly Slider[] sliders = new Slider[Rows.Length];
        private const float W = 516, H = 430;

        public override void OnInitialize()
        {
            Window = new UIPanel { BackgroundColor = new Color(22, 26, 48, 245), BorderColor = new Color(125,119,193) };
            Window.SetPadding(0); Window.Width.Set(W,0); Window.Height.Set(H,0);
            Window.Left.Set(30,0); Window.Top.Set(110,0); Append(Window);
            var header = new UIElement(); header.Width.Set(W-52,0); header.Height.Set(46,0);
            Window.Append(header);
            var title = new UIText(KText.Get("Meteor.Title"), .95f); title.Left.Set(18,0); title.Top.Set(14,0);
            title.IgnoresMouseInteraction = true; header.Append(title);
            header.OnLeftMouseDown += (evt, _) =>
            {
                moving = true; slider = -1;
                grab = evt.MousePosition - Window.GetDimensions().Position();
            };
            var close = Button("×", W-46, 8, 34, () => Open = false);
            Window.Append(close);
            var hint = new UIText(KText.Get("Meteor.Hint"), .76f) { TextColor = Color.LightSteelBlue };
            hint.Left.Set(18,0); hint.Top.Set(48,0); hint.IgnoresMouseInteraction = true; Window.Append(hint);
            for (int i=0; i<Rows.Length; i++)
            {
                int row = i;
                var name = new UIText(KText.Get(Rows[i].Label), .83f);
                name.Left.Set(18,0); name.Top.Set(86+i*44,0); name.IgnoresMouseInteraction = true; Window.Append(name);
                var control = new Slider(i); control.Left.Set(218,0); control.Top.Set(77+i*44,0);
                control.Width.Set(276,0); control.Height.Set(42,0);
                control.OnLeftMouseDown += (evt, _) => { slider = row; moving = false; ChangeSlider(evt.MousePosition); };
                Window.Append(control); sliders[i] = control;
            }
            Window.Append(Button(KText.Get("Meteor.Reset"), 18, 355, 128, () =>
            {
                for (int i=0; i<Rows.Length; i++) Values[i] = Rows[i].Default;
            }));
            Window.Append(Button(KText.Get("Meteor.Preview"), 158, 355, 128, () => MeteorRainStaff.PreviewTicks = 180));
            var footer = new UIText(KText.Get("Meteor.Help"), .76f) { TextColor = Color.LightSteelBlue };
            footer.Left.Set(18,0); footer.Top.Set(404,0); footer.IgnoresMouseInteraction = true; Window.Append(footer);
        }
        private static UITextPanel<string> Button(string text, float x, float y, float width, Action action)
        {
            var button = new UITextPanel<string>(text,.8f)
            { BackgroundColor = new Color(58,62,103), BorderColor = new Color(126,138,190) };
            button.Left.Set(x,0); button.Top.Set(y,0); button.Width.Set(width,0); button.Height.Set(36,0);
            button.OnLeftClick += (_, _) => action();
            return button;
        }
        internal void Release() { moving = false; slider = -1; }
        private void ChangeSlider(Vector2 mouse)
        {
            if (slider < 0) return;
            CalculatedStyle d = sliders[slider].GetDimensions();
            float t = Math.Clamp((mouse.X-d.X-6f)/(d.Width-12f),0f,1f);
            var r = Rows[slider]; Values[slider] = (int)MathF.Round(MathHelper.Lerp(r.Min,r.Max,t));
        }
        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (!Main.mouseLeft) Release();
            // UIState dimensions and native mouse events share Terraria UI coordinates.
            CalculatedStyle root = GetDimensions();
            Vector2 desired = moving ? Main.MouseScreen-grab-root.Position() : new Vector2(Window.Left.Pixels, Window.Top.Pixels);
            Window.Left.Set(Math.Clamp(desired.X,0,Math.Max(0,root.Width-W)),0);
            Window.Top.Set(Math.Clamp(desired.Y,0,Math.Max(0,root.Height-H)),0);
            Window.Recalculate();
            ChangeSlider(Main.MouseScreen);
            if (Captured || Window.ContainsPoint(Main.MouseScreen))
            {
                Main.LocalPlayer.mouseInterface = true;
                Main.LocalPlayer.channel = false;
            }
        }
    }

    private sealed class Slider(int row) : UIElement
    {
        protected override void DrawSelf(SpriteBatch batch)
        {
            CalculatedStyle d = GetDimensions();
            var r = Rows[row];
            float t = (Values[row]-r.Min)/(float)(r.Max-r.Min);
            int x=(int)d.X+6, y=(int)d.Y+8, width=(int)d.Width-12;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            batch.Draw(pixel,new Rectangle(x,y,width,5),new Color(63,69,104));
            batch.Draw(pixel,new Rectangle(x,y,(int)(width*t),5),new Color(148,191,240));
            batch.Draw(pixel,new Rectangle(x+(int)(width*t)-5,y-5,10,16),IsMouseHovering?Color.White:Color.LightPink);
            Utils.DrawBorderString(batch,$"{Values[row]} {KText.Get(r.Unit)}",new Vector2(d.X-70,d.Y+1),Color.White,.72f);
            Utils.DrawBorderString(batch,$"{r.Min} ~ {r.Max}   {KText.Get("Meteor.Default")} {r.Default}",new Vector2(d.X+2,d.Y+24),Color.LightSteelBlue,.65f);
        }
    }
}
