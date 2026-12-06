using System;
using WarpTen.Simulation;
using Sampler = System.Func<WorldTracking.Interface.Model.PreciseWorldPosition, Core.Values.Vector3Double, double,
    System.Collections.Generic.IReadOnlyList<(double EndFraction, double CruiseCeiling, double BodyCeiling)>>;

namespace WarpTen.Api
{
    public static class WarpEnvironment
    {
        internal static bool PhysicsReady { get; set; }
        internal static Registration Active { get; private set; }

        public static IDisposable RegisterV1(double maximumSpeed, Sampler sample)
        {
            if (!PhysicsReady)
                throw new InvalidOperationException("WarpTen's environment physics hook is unavailable.");
            if (!Tuning.Finite(maximumSpeed) || maximumSpeed < WarpSpeedPolicy.MinimumSpeed ||
                maximumSpeed > WarpSpeedPolicy.NativeVectorSpeedLimit)
                throw new ArgumentOutOfRangeException(nameof(maximumSpeed));
            if (sample == null) throw new ArgumentNullException(nameof(sample));
            if (Active != null) throw new InvalidOperationException("A WarpTen environment is already registered.");
            return Active = new Registration(maximumSpeed, sample);
        }

        internal sealed class Registration : IDisposable
        {
            internal double MaximumSpeed { get; }
            internal Sampler Sample { get; }
            internal Registration(double maximumSpeed, Sampler sample)
            { MaximumSpeed = maximumSpeed; Sample = sample; }

            public void Dispose()
            {
                if (ReferenceEquals(this, Active)) Active = null;
            }
        }
    }
}
