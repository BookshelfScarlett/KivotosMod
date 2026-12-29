#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace KivotosMod.Content.MeteorRain;

// Explicit, isolated developer-server validation. No desktop input is generated.
public sealed class MeteorRainValidation : ModSystem
{
    public override void OnWorldLoad()
    {
        if (!Main.dedServ || !Environment.GetCommandLineArgs().Contains("-meteorvalidate")) return;
        string report = Path.Combine(Main.SavePath, "meteor-validation.json");
        int checks = 0;
        void Check(bool pass, string text) { checks++; if (!pass) throw new InvalidOperationException(text); }
        try
        {
            Item item = new(); item.SetDefaults(ModContent.ItemType<MeteorRainStaff>());
            Check(item.damage == 1000 && item.mana == 0 && item.crit == 0, "Staff base damage, mana or crit");
            int starType = ModContent.ProjectileType<RainStar>(), blastType = ModContent.ProjectileType<RainStarBlast>();
            Vector2 center = new(2000,2000);
            int CountBlasts() => Main.projectile.Count(p => p.active && p.type == blastType);
            Check(MeteorPanel.Values.SequenceEqual(new[] {-27,15,3557,15,50,78}), "EX staff defaults");
            void FinishFlight(RainStar meteor, int expected)
            {
                Check(CountBlasts()==expected && meteor.BurstAge < 0, "Premature damage");
                for(int i=0;i<8 && meteor.BurstAge<0;i++) meteor.AI();
                Check(CountBlasts()==expected+1 && meteor.BurstAge==0, "Immediate impact damage");
                Check(meteor.Projectile.velocity==Vector2.Zero && !meteor.Projectile.tileCollide, "Stop at impact");
            }
            Projectile Spawn(float trailStartTicks = 0f)
            {
                Projectile spawned = Projectile.NewProjectileDirect(Main.LocalPlayer.GetSource_Misc("MeteorValidation"),
                    center, new Vector2(0,6), starType,1000,0,Main.myPlayer,1,0,240);
                ((RainStar)spawned.ModProjectile).TrailStartTicks = trailStartTicks;
                return spawned;
            }
            int before = CountBlasts();
            Projectile p = Spawn(); var star = (RainStar)p.ModProjectile;
            for(int i=0;i<2098;i++) star.AI();
            Check(p.tileCollide && p.velocity.Y > 0, "Meteor burst before seven seconds");
            FinishFlight(star,before);
            Check(CountBlasts() == before+1, "Timeout should create one blast");
            int fadeSteps = 0;
            while(p.active && fadeSteps<310) { star.AI(); fadeSteps++; }
            Check(!p.active && fadeSteps==RainStar.Steps * RainStar.FadeTicks, "Disappearance lifetime");
            foreach(float offset in new[] { 45f,90f,135f,180f })
            {
                p = Spawn(offset); star = (RainStar)p.ModProjectile; before = CountBlasts();
                int flightSteps = (int)((420f-offset)*RainStar.Steps);
                for(int i=0;i<flightSteps-2;i++) star.AI();
                Check(p.tileCollide && p.velocity.Y > 0, "Offset meteor burst before trail reached seven seconds");
                FinishFlight(star,before);
                Check(CountBlasts() == before+1, "Offset timeout should create one blast");
                p.Kill();
            }
            p = Spawn(97.25f); star = (RainStar)p.ModProjectile; before = CountBlasts();
            Check(!star.OnTileCollide(new Vector2(0,6)), "Impact should preserve the fading projectile");
            Check(!p.tileCollide && p.velocity == Vector2.Zero && p.active, "Impact state");
            Check(star.BurstAge == 0f && star.CanDamage() == false && CountBlasts()==before+1, "Tile impact should blast immediately");
            for (int i=0; i<5*RainStar.Steps; i++) star.AI();
            star.OnTileCollide(new Vector2(0,6));
            Check(star.BurstAge == 5f, "Repeated collisions must not restart explosion");
            using var snapshot = new MemoryStream();
            using (var writer = new BinaryWriter(snapshot,System.Text.Encoding.UTF8,true)) star.SendExtraAI(writer);
            snapshot.Position=0;
            var impactCopy = Spawn();
            using (var reader = new BinaryReader(snapshot,System.Text.Encoding.UTF8,true)) impactCopy.ModProjectile.ReceiveExtraAI(reader);
            Check(((RainStar)impactCopy.ModProjectile).BurstAge == 5 && !impactCopy.tileCollide && impactCopy.velocity == Vector2.Zero, "Impact sync");
            impactCopy.Kill();
            for (int i=0; i<25; i++) star.AI();
            Check(CountBlasts() == before+1, "Impact should create one blast");
            star.OnTileCollide(new Vector2(0,6));
            Check(CountBlasts() == before+1, "Impact duplicated blast damage");
            using(var stream = new MemoryStream())
            {
                using(var writer = new BinaryWriter(stream,System.Text.Encoding.UTF8,true)) star.SendExtraAI(writer);
                byte[] expected = stream.ToArray(); stream.Position=0;
                Projectile clone = Spawn();
                using(var reader = new BinaryReader(stream,System.Text.Encoding.UTF8,true)) clone.ModProjectile.ReceiveExtraAI(reader);
                Check(((RainStar)clone.ModProjectile).TrailStartTicks == 97.25f, "Network trail start time");
                using var again = new MemoryStream();
                using(var writer = new BinaryWriter(again,System.Text.Encoding.UTF8,true)) clone.ModProjectile.SendExtraAI(writer);
                Check(expected.SequenceEqual(again.ToArray()), "Network state round trip"); clone.Kill();
            }
            snapshot.Position=0;
            using (var reader = new BinaryReader(snapshot,System.Text.Encoding.UTF8,true)) star.ReceiveExtraAI(reader);
            Check(star.BurstAge == 10f, "Late network update rewound explosion");
            for(int i=0;i<15*RainStar.Steps;i++) star.AI();
            Check(CountBlasts() == before+1, "Late network packet repeated damage");
            Projectile blast = Main.projectile.Last(b => b.active && b.type == blastType);
            blast.ModProjectile.AI();
            Check(blast.width == 480 && blast.height == 480, "Blast broad-phase hitbox");
            Check(blast.usesLocalNPCImmunity && blast.localNPCHitCooldown == -1, "Blast must hit each NPC once");
            Rectangle Near(float x,float y) => new((int)(center.X+x),(int)(center.Y+y),8,8);
            Check(blast.ModProjectile.Colliding(blast.Hitbox,Near(239,-4)) == true, "Blast circle edge");
            Check(blast.ModProjectile.Colliding(blast.Hitbox,Near(241,-4)) == false, "Blast radius exceeded");
            Check(blast.ModProjectile.Colliding(blast.Hitbox,Near(200,200)) == false, "Blast square corner");
            int npcIndex = NPC.NewNPC(p.GetSource_FromAI(),(int)center.X+100,(int)center.Y,NPCID.BlueSlime);
            NPC target=Main.npc[npcIndex]; target.Center=center+new Vector2(100,0);
            target.life=target.lifeMax=20000; target.defense=0; target.dontTakeDamage=false;
            int life=target.life; blast.Damage(); int after=target.life;
            Check(after<life, "Blast did not damage an NPC inside the radius");
            blast.Damage(); Check(target.life==after, "Blast damaged the same NPC twice");
            target.Center=center; target.friendly=true;
            p=Spawn(); star=(RainStar)p.ModProjectile; before=CountBlasts();
            star.AI(); Check(star.BurstAge<0 && CountBlasts()==before,"Friendly trigger");
            target.friendly=false; star.AI();
            Check(star.BurstAge==0 && CountBlasts()==before+1,"Hostile NPC did not trigger immediate impact");
            star.OnTileCollide(Vector2.UnitY); star.AI();
            Check(CountBlasts()==before+1,"Tile and NPC double trigger");
            target.active=false;
            foreach(Projectile test in Main.projectile.Where(b=>b.active && (b.type==starType || b.type==blastType))) test.Kill();
            File.WriteAllText(report,JsonSerializer.Serialize(new { passed=true,checks,fadeSteps,damage=life-after }));
            Mod.Logger.Info($"METEOR VALIDATION PASS {checks} checks, actual NPC damage {life-after}");
        }
        catch(Exception error)
        {
            File.WriteAllText(report,JsonSerializer.Serialize(new { passed=false,checks,error=error.ToString() }));
            Mod.Logger.Error("METEOR VALIDATION FAILED",error);
        }
    }
}
#endif
