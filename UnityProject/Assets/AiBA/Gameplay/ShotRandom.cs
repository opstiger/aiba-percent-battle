using System;

namespace AiBA.Gameplay
{
    // Matches the wrapping 32-bit operations of src/core/rng.js.
    public sealed class ShotRandom
    {
        private uint state;

        public ShotRandom(uint seed) => state = seed;

        public double Roll()
        {
            unchecked
            {
                state += 0x6D2B79F5;
                var value = (state ^ (state >> 15)) * (1u | state);
                value = (value + ((value ^ (value >> 7)) * (61u | value))) ^ value;
                return (value ^ (value >> 14)) / 4294967296.0;
            }
        }

        public double Gaussian()
        {
            var first = Math.Max(Roll(), 1e-9);
            return Math.Sqrt(-2 * Math.Log(first)) * Math.Cos(2 * Math.PI * Roll());
        }
    }
}
