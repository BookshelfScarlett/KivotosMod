using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace KivotosMod.Content.MeteorRain;

internal static class MeteorParticleEmitter
{
    internal static void Trail(Vector2 center, Vector2 travelPerTick, float age, float drawScale,
        ref float credit, Action<Vector2,Vector2,float> emit)
    {
        float speed = travelPerTick.Length();
        float size = MeteorRainMath.DustSize(drawScale);
        // Emit by distance, once per tick, even though the projectile has extra updates.
        credit += Math.Min(4f, speed * size / 14f);
        if (credit < 1f) return;

        Vector2 forward = travelPerTick.SafeNormalize(Vector2.UnitY);
        Vector2 side = new(-forward.Y, forward.X);
        // During screen entry the distant end of the trail is still outside the viewport.
        float length = Math.Clamp(age * speed / drawScale, MeteorRainMath.StarRadius, MeteorRainMath.TrailLength);
        while (credit >= 1f)
        {
            credit--;
            Vector2 outward = Main.rand.NextBool() ? side : -side;
            Vector2 offset;
            if (Main.rand.NextBool(3))
            {
                // Shed sparks from both rear shoulders of the spinning star.
                float angle = Main.rand.NextFloat(.2f, 1.2f);
                offset = (outward * MathF.Cos(angle) - forward * MathF.Sin(angle))
                    * (MeteorRainMath.StarRadius * Main.rand.NextFloat(.8f, 1.08f));
            }
            else
            {
                float distance = Main.rand.NextFloat(MeteorRainMath.StarRadius, length);
                float edge = MeteorRainMath.TrailHalfWidth(distance) + Main.rand.NextFloat(0f, 7f);
                offset = outward * edge - forward * distance;
            }
            // As the star advances, the wider part of the trail sweeps over each spark.
            Vector2 drift = outward * (speed / 15f + Main.rand.NextFloat(.3f, 1.5f) * size)
                - forward * Main.rand.NextFloat(.25f, 1.1f) * size;
            emit(center + offset * drawScale, drift, Main.rand.NextFloat(1.55f, 2.35f) * size);
        }
    }

    internal static void Burst(Vector2 center, float drawScale, Action<Vector2,Vector2,float> emit)
    {
        float radius = MeteorRainMath.StarRadius * drawScale;
        float size = MeteorRainMath.DustSize(drawScale);
        int count = MeteorRainMath.BurstCount(radius);
        for (int i = 0; i < count; i++)
        {
            // Spread directions around the star, but vary both origin and speed to fill the middle.
            float angle = MathF.Tau * (i + Main.rand.NextFloat()) / count;
            Vector2 offset = Main.rand.NextVector2Circular(.6f, .6f) * radius;
            Vector2 velocity = angle.ToRotationVector2() * (Main.rand.NextFloat(.018f, .16f) * radius);
            emit(center + offset, velocity, Main.rand.NextFloat(2.05f, 2.85f) * size);
        }
    }

}
