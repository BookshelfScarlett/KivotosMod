using System;
using Microsoft.Xna.Framework;

namespace KivotosMod.Content.MeteorRain;

internal static class MeteorRainMath
{
    // The half-resolution AE export is shown at twice the original size.
    internal const float AtlasScale = 4f;
    internal const float StarRadius = 38f; // Bright tips, measured from the pivot in the 180 star frames.
    internal const float TrailLength = 400f;

    // Half-width of the luminous trail in atlas pixels. Its far end softens and tapers off.
    internal static float TrailHalfWidth(float distance) => distance <= 330f
        ? 8f + distance / 15f
        : 30f * Math.Clamp((TrailLength - distance) / 70f, 0f, 1f);

    // Bound glint size independently of the trail and impact footprint.
    internal static float DustSize(float drawScale) =>
        Math.Clamp(MathF.Sqrt(drawScale / AtlasScale), .4f, 1.45f);

    internal static int BurstCount(float radius) => Math.Clamp((int)MathF.Round(radius * .5f), 14, 128);

    internal static Vector2 EntryOffset(Vector2 direction, Vector2 halfView, float lane)
    {
        Vector2 normal = new(direction.Y, -direction.X);
        float span = Math.Abs(normal.X) * halfView.X + Math.Abs(normal.Y) * halfView.Y;
        Vector2 offset = normal * ((Math.Clamp(lane, .001f, .999f) * 2f - 1f) * span);
        static float Entry(float p, float v, float extent) => Math.Abs(v) < .00001f
            ? float.NegativeInfinity : (-Math.Sign(v) * extent - p) / v;
        float entry = Math.Max(Entry(offset.X, direction.X, halfView.X), Entry(offset.Y, direction.Y, halfView.Y));
        return offset + direction * entry;
    }

    internal static Vector2 Velocity(Vector2 direction, Vector2 zoom, float pixelsPerSecond, int steps) =>
        direction * (pixelsPerSecond / 60f / (direction * zoom).Length() / steps);

    internal static bool CircleIntersects(Vector2 center, float radius, Rectangle target)
    {
        Vector2 closest = new(Math.Clamp(center.X, target.Left, target.Right), Math.Clamp(center.Y, target.Top, target.Bottom));
        return Vector2.DistanceSquared(center, closest) <= radius * radius;
    }
}
