using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using Core.Values;
using HarmonyLib;
using MelonLoader;
using Ships;
using Ships.Physics;
using UnityEngine;
using WarpTen.Api;
using WarpTen.Simulation;
using WorldProvision.Interface.Services;
using WorldTracking.Interface.Model;
using WorldTracking.Interface.Model.Spaces;

namespace WarpTen.Runtime
{
    internal static class WarpDragFlight
    {
        private static readonly Dictionary<uint, (uint Space, WarpEnvironment.Registration Environment,
            double Speed, double Ceiling)> Flights = new();

        internal static double MaximumSpeed => WarpEnvironment.Active?.MaximumSpeed ?? DriveRuntime.Tuning.MaximumSpeed;

        internal static void Forget(uint ship) => Flights.Remove(ship);
        internal static void Clear() => Flights.Clear();

        internal static double? Ceiling(uint ship, uint space) =>
            Flights.TryGetValue(ship, out var flight) && flight.Space == space &&
            ReferenceEquals(flight.Environment, WarpEnvironment.Active) ? flight.Ceiling : (double?)null;

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var method = AccessTools.Method(typeof(ShipWarpPhysics), "UpdateWarpPhysics");
            var transpiler = AccessTools.Method(typeof(WarpDragFlight), nameof(ReplaceEnvironmentClamp));
            try
            {
                harmony.Patch(method, transpiler: new HarmonyMethod(transpiler));
                WarpEnvironment.PhysicsReady = true;
            }
            catch (Exception error)
            {
                if (method != null) harmony.Unpatch(method, transpiler);
                MelonLogger.Warning("WarpTen optional gravitational drag hook unavailable: " + error.GetBaseException().Message);
            }
        }

        internal static void Uninstall()
        {
            WarpEnvironment.PhysicsReady = false;
            WarpEnvironment.Active?.Dispose();
            Clear();
        }

        private static IEnumerable<CodeInstruction> ReplaceEnvironmentClamp(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var environment = AccessTools.Method(typeof(IWorldEnvironmentProvider),
                nameof(IWorldEnvironmentProvider.GetMaxWarpSpeedAtPosition), new[] { typeof(PreciseWorldPosition) });
            var position = AccessTools.PropertyGetter(typeof(WarpSpace), nameof(WarpSpace.Position));
            var clamp = AccessTools.Method(typeof(Vector3), nameof(Vector3.ClampMagnitude), new[] { typeof(Vector3), typeof(float) });
            var ship = AccessTools.Field(typeof(ShipWarpPhysics), "_ship");
            var indices = code.Select((instruction, i) => (instruction, i)).Where(pair =>
                Equals(pair.instruction.operand, environment)).Select(pair => pair.i).ToArray();
            if (ship == null || indices.Length != 1)
                throw new InvalidOperationException("Expected a single native warp environment lookup.");
            int lookup = indices[0];
            int replacement = lookup + 4;
            if (lookup < 2 || replacement >= code.Count || !Equals(code[lookup - 1].operand, position) ||
                !Equals(code[replacement].operand, clamp))
                throw new InvalidOperationException("Native warp environment clamp changed.");
            var warpLocal = code[lookup - 2];
            if (warpLocal.opcode != OpCodes.Ldloc_0 && warpLocal.opcode != OpCodes.Ldloc_1 &&
                warpLocal.opcode != OpCodes.Ldloc_2 && warpLocal.opcode != OpCodes.Ldloc_3 &&
                warpLocal.opcode != OpCodes.Ldloc_S && warpLocal.opcode != OpCodes.Ldloc)
                throw new InvalidOperationException("Expected the native warp space local.");

            // Reuse the native clamp instruction to retain its labels and exception blocks.
            code[replacement].opcode = OpCodes.Ldarg_0;
            code[replacement].operand = null;
            code.InsertRange(replacement + 1, new[]
            {
                new CodeInstruction(OpCodes.Ldfld, ship),
                new CodeInstruction(warpLocal.opcode, warpLocal.operand),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(WarpDragFlight), nameof(Apply)))
            });
            return code;
        }

        private static Vector3 Apply(Vector3 target, float nativeCap, TrackedShipServer ship, WarpSpace warp, float seconds)
        {
            var environment = WarpEnvironment.Active;
            if (environment == null || warp.SourceShipId != ship.Id ||
                !ship.TryGetStatefulPart(warp.SourcePartId, out var core) || !Content.IsCore(core) ||
                !DriveRuntime.TryGet(ship.Id, out var drive))
                return Vector3.ClampMagnitude(target, nativeCap);

            double request = Math.Min(target.magnitude, nativeCap);
            if (!Tuning.Finite(seconds) || seconds <= 0 || !Tuning.Finite(request) || request < 0)
                return Vector3.ClampMagnitude(target, nativeCap);
            double field = Tuning.Clamp(drive.Strength / drive.Recommended);
            try
            {
                var point = environment.Sample(warp.Position, Vector3Double.Zero, seconds);
                if (point == null || point.Count == 0 || point[0].EndFraction != 0)
                    throw new ArgumentException("Warp environment returned no starting point.");
                double ceiling = WarpDrag.Ceiling(point[0], field, nativeCap,
                    drive.SpeedMultiplier, environment.MaximumSpeed);
                double? previous = Flights.TryGetValue(ship.Id, out var flight) && flight.Space == ship.SpaceId &&
                    ReferenceEquals(flight.Environment, environment) ? flight.Speed : (double?)null;
                double speed = WarpDrag.StartingSpeed(previous, request, ceiling);
                if (speed == 0)
                {
                    Flights[ship.Id] = (ship.SpaceId, environment, 0, ceiling);
                    return Vector3.zero;
                }
                double scale = speed * seconds / target.magnitude;
                var displacement = new Vector3Double(target.x * scale, target.y * scale, target.z * scale);
                var path = environment.Sample(warp.Position, displacement, seconds);
                var result = WarpDrag.Integrate(speed, request, seconds, field, nativeCap, path,
                    drive.SpeedMultiplier, environment.MaximumSpeed);
                Flights[ship.Id] = (ship.SpaceId, environment, result.FinalSpeed, ceiling);
                return target * (float)(result.AverageSpeed / target.magnitude);
            }
            catch (Exception error)
            {
                environment.Dispose();
                Clear();
                MelonLogger.Warning("WarpTen gravitational drag disabled for this world: " + error.GetBaseException().Message);
                double speed = drive.SpeedAtMaximum(DriveRuntime.Tuning, DriveRuntime.Tuning.MaximumSpeed);
                return target.magnitude > 0
                    ? Vector3.ClampMagnitude(target * (float)(speed / target.magnitude), nativeCap)
                    : Vector3.zero;
            }
        }
    }
}
