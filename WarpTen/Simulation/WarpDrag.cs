using System;
using System.Collections.Generic;
using static System.Math;

namespace WarpTen.Simulation
{
    internal static class WarpDrag
    {
        private static readonly double Decay = Log(2) / 3;

        internal static double Ceiling(
            (double EndFraction, double CruiseCeiling, double BodyCeiling) sample, double fieldFraction, double nativeCap) =>
            Ceiling(sample, fieldFraction, nativeCap, 1, 0);

        internal static double Ceiling(
            (double EndFraction, double CruiseCeiling, double BodyCeiling) sample, double fieldFraction, double nativeCap,
            double speedMultiplier, double environmentMaximum)
        {
            if (!(sample.CruiseCeiling > 0) || !Tuning.Finite(sample.CruiseCeiling) ||
                !(sample.BodyCeiling > 0) || !Tuning.Finite(sample.BodyCeiling))
                throw new ArgumentException("Warp environment returned an invalid ceiling.");
            double bodyCeiling = sample.BodyCeiling == environmentMaximum
                ? sample.BodyCeiling * speedMultiplier
                : sample.BodyCeiling;
            return Min(nativeCap, Min(sample.CruiseCeiling * fieldFraction * speedMultiplier, bodyCeiling));
        }

        internal static double StartingSpeed(double? previous, double requested, double environment)
        {
            double target = Min(requested, environment);
            return Max(target, Min(previous ?? target, requested));
        }

        internal static (double FinalSpeed, double AverageSpeed) Integrate(double speed, double requested, double seconds,
            double fieldFraction, double nativeCap,
            IReadOnlyList<(double EndFraction, double CruiseCeiling, double BodyCeiling)> samples) =>
            Integrate(speed, requested, seconds, fieldFraction, nativeCap, samples, 1, 0);

        internal static (double FinalSpeed, double AverageSpeed) Integrate(double speed, double requested, double seconds,
            double fieldFraction, double nativeCap,
            IReadOnlyList<(double EndFraction, double CruiseCeiling, double BodyCeiling)> samples,
            double speedMultiplier, double environmentMaximum)
        {
            if (samples == null || samples.Count < 2 || samples[0].EndFraction != 0)
                throw new ArgumentException("Warp environment returned no starting point or path.");
            double start = 0;
            double average = 0;
            for (int i = 1; i < samples.Count; i++)
            {
                var sample = samples[i];
                double end = sample.EndFraction;
                if (!(end > start && end <= 1))
                    throw new ArgumentException("Warp environment returned an invalid path interval.");
                double target = Min(requested, Ceiling(sample, fieldFraction, nativeCap, speedMultiplier, environmentMaximum));
                double portion = end - start;
                double intervalSpeed = speed;
                if (speed > target)
                {
                    double exponent = Decay * seconds * portion;
                    double remaining = Exp(-exponent);
                    double mean = exponent < 1e-4
                        ? 1 - exponent * .5 + exponent * exponent / 6
                        : (1 - remaining) / exponent;
                    double excess = speed - target;
                    intervalSpeed = target + excess * mean;
                    speed = target + excess * remaining;
                }
                average += intervalSpeed * portion;
                start = end;
            }
            if (start != 1) throw new ArgumentException("Warp environment returned an incomplete path.");
            return (speed, average);
        }
    }
}
