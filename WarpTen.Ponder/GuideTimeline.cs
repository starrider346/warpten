using System;

namespace WarpTen.Ponder
{
    internal sealed class GuideTimeline
    {
        internal const float Infusers = 8, Coils = 18, Matrix = 28, Plasma = 40, Spacer = 53,
            Hydrogen = 63, Controls = 75, Clearance = 90, Charge = 104;
        internal readonly float ChargeSeconds, MinimumFlow;
        internal const float WarpSeconds = 10, HeliumSetupSeconds = 14;
        internal float Complete => Charge + ChargeSeconds;
        internal float HeliumSetup => Complete + WarpSeconds;
        internal float HeliumRefill => HeliumSetup + 4;
        internal float HeliumCharge => HeliumSetup + HeliumSetupSeconds;
        internal float HeliumComplete => HeliumCharge + ChargeSeconds;
        internal float Duration => HeliumComplete + WarpSeconds;
        internal GuideTimeline(float chargeSeconds, float minimumFlow)
        {
            if (float.IsNaN(chargeSeconds) || float.IsInfinity(chargeSeconds) || chargeSeconds <= 0 ||
                chargeSeconds > float.MaxValue / 2 || float.IsNaN(minimumFlow) || minimumFlow <= 0 || minimumFlow >= 1)
                throw new ArgumentException("Invalid Ponder charging settings.");
            ChargeSeconds = chargeSeconds;
            MinimumFlow = minimumFlow;
        }

        internal bool UsesHelium(float seconds) => seconds >= HeliumRefill;
        internal float ChargeStartsAt(float seconds) => seconds < HeliumSetup ? Charge : HeliumCharge;
        internal float ChargeAt(float seconds) => Math.Max(0, Math.Min(1, (seconds - ChargeStartsAt(seconds)) / ChargeSeconds));
    }
}
