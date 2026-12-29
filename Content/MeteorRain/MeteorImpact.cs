using System;
using Microsoft.Xna.Framework;

namespace KivotosMod.Content.MeteorRain;

internal static class MeteorImpact
{
    // The reference was rendered with a 3x AE atlas. Distances below are in its world pixels.
    internal const float ReferenceScale = 3f;
    internal const int ExposureTicks = 14;
    internal const int WaveTicks = 33;
    internal const int SparkTicks = 43;
    internal readonly record struct Spark(Vector2 Offset, float Width, float Rotation, float Brightness);
    private readonly record struct Ray(float Angle, float Reach, float Width, int Delay, int Life, float Tilt, float Spin);
    private static readonly Ray[] Rays =
    {
        new(-151, 204, 59, 0, 33, -.24f,  .55f),
        new(-115, 169, 39, 3, 37,  .36f, -.54f),
        new( -63, 239, 72, 0, SparkTicks, -.19f,  .49f),
        new( -24, 142, 43, 4, 29,  .29f, -.71f),
        new(  12, 226, 53, 1, 35, -.28f,  .80f),
        new( 153, 131, 46, 2, 37,  .27f, -.59f)
    };
    internal static int SparkCount => Rays.Length;

    internal static float Smooth(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    internal static float Exposure(float age) => Smooth((age + ExposureTicks) / (ExposureTicks - 1));

    internal static Spark SampleSpark(int index, float age, float heading)
    {
        Ray ray = Rays[index];
        float t = age - ray.Delay;
        if (t < 0 || t >= ray.Life) return default;
        float u = t / ray.Life;
        float angle = MathHelper.ToRadians(ray.Angle);
        float r = 20f + (ray.Reach - 20f) * (1f - MathF.Exp(-t * (.122f + .023f * MathF.Sin(angle * 3.5f))));
        Vector2 offset = new Vector2(MathF.Cos(angle + heading), MathF.Sin(angle + heading)) * r;
        offset.Y += .022f * t * t;
        float flash = Smooth((t + 1f) / 5.5f) * (1f - Smooth((u - .31f) / .69f));
        float width = ray.Width * (.45f + .63f * flash) * (.91f + .09f * MathF.Cos(t * .52f + angle * 1.6f));
        return new Spark(offset, width, ray.Tilt + u * ray.Spin, flash);
    }

    // The white rim and its inward feather decay earlier than the refracted terrain.
    private readonly record struct Key(float Frame, Vector4 Light, float Inset);
    private static readonly Key[] Keys =
    {
        new(0,  new(0,      24,  3.00f, 5.00f), 1),
        new(1,  new(.021f,  26,  3.20f, 5.00f), 1.2f),
        new(2,  new(.103f,  30,  3.30f, 4.95f), 1.5f),
        new(3,  new(.625f,  36,  3.20f, 4.70f), 2.3f),
        new(4,  new(1.50f,  44,  2.99f, 4.25f), 3.35f),
        new(5,  new(1.26f,  42,  2.70f, 2.60f), 4.0f),
        new(6,  new(1.085f, 39,  2.34f, 1.24f), 4.55f),
        new(7,  new(1.02f,  38,  1.95f, 1.17f), 4.5f),
        new(8,  new(.968f,  37,  1.57f, 1.13f), 4.4f),
        new(9,  new(.937f,  36,  1.38f, 1.08f), 4.15f),
        new(11, new(.858f,  35,  1.16f, 1.12f), 3.5f),
        new(12, new(.772f,  35,  1.15f, 1.22f), 3.5f),
        new(14, new(.546f,  36,  1.17f, 1.43f), 3.55f),
        new(17, new(.302f,  38,  1.20f, 2.30f), 3.8f),
        new(21, new(.125f,  41,  1.23f, 3.25f), 4),
        new(26, new(.036f,  44,  1.29f, 4.70f), 4),
        new(31, new(.002f,  45,  1.30f, 6.00f), 4),
        new(WaveTicks, new(0, 46, 1.30f, 7f), 4)
    };

    internal readonly record struct Wave(Vector2 Center, float Scale, float Radius, float Time,
        float Strength, Vector4 Light, float Inset);

    internal static Wave SampleWave(Vector2 center, float scale, float age)
    {
        float t = Math.Clamp(age, 0f, WaveTicks);
        float u = t / WaveTicks;
        float radius = 59f + 398f * (1f - MathF.Pow(1f - u, 1.77f));
        float strength = Smooth(t / 3f) * (1f - Smooth((u - .145f) / .855f));
        int i = 1;
        while (t > Keys[i].Frame) i++;
        Key a = Keys[i - 1], b = Keys[i];
        float f = (t - a.Frame) / (b.Frame - a.Frame);
        return new Wave(center, scale, radius, u, strength, Vector4.Lerp(a.Light, b.Light, f),
            MathHelper.Lerp(a.Inset, b.Inset, f));
    }
}
