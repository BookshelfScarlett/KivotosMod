using System;
using System.IO;
using Terraria;

namespace KivotosMod.Content.Skills.BlackHole;

// Both EX showers use the depth meter's feet and a fixed launch-time horizon.
// The regular staff keeps its own native collision behaviour.
internal struct MikaStarFlight
{
    private float _horizon;
    private int _delay, _remaining;
    private bool _above;
    internal MikaStarFlight(Vector2 center, int playerHeight, int delay)
    {
        _above = (int)((center.Y + playerHeight * .5f) / 8f - Main.worldSurface * 2) >= 50;
        _horizon = center.Y;
        _delay = Math.Clamp(delay, 0, 18);
        _remaining = -1;
    }
    // A whole-field teleport changes coordinates, not launch depth or delay.
    internal void MoveHorizon(float dy) => _horizon += dy;
    internal void Write(BinaryWriter w)
    {
        w.Write(_above); w.Write(_horizon); w.Write((byte)_delay); w.Write((short)_remaining);
    }
    internal void Read(BinaryReader r)
    {
        _above = r.ReadBoolean(); _horizon = r.ReadSingle(); _delay = r.ReadByte(); _remaining = r.ReadInt16();
    }
    internal bool Impact(Vector2 center, Vector2 velocity, int size, int steps)
    {
        if (_remaining >= 0) return --_remaining <= 0;
        Vector2 corner = center - new Vector2(size * .5f);
        if (_above)
        {
            if (center.Y < _horizon) return false;
            _above = false;
            if (Collision.SolidCollision(corner, size, size))
            {
                _remaining = _delay * steps;
                return _remaining == 0;
            }
        }
        return Collision.TileCollision(corner, velocity, size, size, true, true) != velocity ||
            Collision.SolidCollision(corner, size, size);
    }
}
