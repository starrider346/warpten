using Newtonsoft.Json.Linq;
using StellarWorks.API;
using StellarWorks.Parts;
using UnityEngine;
using WarpTen.Simulation;

namespace WarpTen.Runtime
{
    internal sealed class WarpPartState : PartComponent
    {
        internal static readonly ContentId Id = Content.Key("drive_state");

        [Replicate("charge")] public double Charge { get; private set; }
        [Replicate("heliumGlow")] public bool HeliumGlow { get; private set; }
        [Replicate("plasmaConnected")] public bool PlasmaConnected { get; private set; }
        [Replicate("plasmaOutput")] public double PlasmaOutput { get; private set; }
        [Replicate("plasmaDemand")] public double PlasmaDemand { get; private set; }
        [Replicate("plasmaDelivered")] public double PlasmaDelivered { get; private set; }
        [Replicate("status")] public string Status { get; private set; } = "Offline";
        [Replicate("phase")] public DrivePhase Phase { get; private set; }
        [Replicate("chargeRemaining")] public double Remaining { get; private set; }
        [Replicate("engineering")] public JObject Engineering { get; private set; }

        public override void OnPlaced() => DriveRuntime.Add(Part);
        public override void OnLoaded() => DriveRuntime.Add(Part);
        public override void OnRemoved() => DriveRuntime.Remove(Part);

        internal void SetCharge(double charge, bool helium = false)
        {
            var glow = helium && charge > 0;
            if (Charge == charge && HeliumGlow == glow) return;
            Charge = charge;
            HeliumGlow = glow;
            MarkStateDirty();
        }

        internal void SetFlow(bool connected, double demand, double delivered)
        {
            if (PlasmaConnected == connected && PlasmaDemand == demand && PlasmaDelivered == delivered) return;
            PlasmaConnected = connected;
            PlasmaDemand = demand;
            PlasmaDelivered = delivered;
            MarkStateDirty();
        }

        internal void SetStatus(string status)
        {
            if (Status == status) return;
            Status = status;
            MarkStateDirty();
        }

        internal void SetCore(DrivePhase phase, double remaining, double output, double demand)
        {
            if (Phase == phase && Remaining == remaining && PlasmaOutput == output && PlasmaDemand == demand) return;
            Phase = phase;
            Remaining = remaining;
            PlasmaOutput = output;
            PlasmaDemand = demand;
            MarkStateDirty();
        }

        internal void SetEngineering(JObject engineering)
        {
            if (JToken.DeepEquals(Engineering, engineering)) return;
            Engineering = engineering;
            MarkStateDirty();
        }
    }

    internal sealed class WarpPartVisual : PartComponent
    {
        private Renderer[] powered = System.Array.Empty<Renderer>();
        private MaterialPropertyBlock properties;
        private double previousCharge = -1;
        private bool previousHelium;

        public override void OnLoaded()
        {
            powered = System.Array.FindAll(Part.VisualRoot.GetComponentsInChildren<Renderer>(true),
                renderer => renderer.sharedMaterial != null && renderer.sharedMaterial.name is "charge" or "status");
            properties = new MaterialPropertyBlock();
            OnReplicatedStateChanged();
        }

        public override void OnReplicatedStateChanged()
        {
            if (powered.Length == 0) return;
            var value = Part.Replicated<double>(WarpPartState.Id, "charge");
            var charge = Tuning.Finite(value) ? Mathf.Clamp01((float)value) : 0;
            var helium = Part.Replicated<bool>(WarpPartState.Id, "heliumGlow");
            if (charge == previousCharge && helium == previousHelium) return;
            previousCharge = charge;
            previousHelium = helium;
            foreach (var renderer in powered)
                if (renderer != null)
                    ModelCatalog.PaintPower(renderer, properties, renderer.sharedMaterial.name == "status", charge, helium);
        }
    }
}
