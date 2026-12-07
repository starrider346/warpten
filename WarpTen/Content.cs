using System;
using System.Linq;
using Items.Model;
using Research.Interface.Values;
using Ships.Interface.Model.Parts;
using Ships.Interface.Services;
using StellarWorks.API;
using StellarWorks.Content;
using StellarWorks.Gameplay;
using StellarWorks.Parts;
using StellarWorks.Resources;
using WarpTen.Runtime;
using WarpTen.Simulation;
using Quaternion = System.Numerics.Quaternion;
using Vector3 = System.Numerics.Vector3;
using UnityResources = UnityEngine.Resources;

namespace WarpTen
{
    internal static class Content
    {
        public const string ModId = "warpten";
        public const uint HydrogenId = 106;
        public const byte FuelSocket = 0;
        public const byte TelemetrySocket = 1;
        private const ushort FluidPumpId = 57;
        private static readonly ContentId PlasmaJoint = Key("plasma");
        private static readonly ContentId NacelleJoint = Key("nacelle");
        private static readonly Quaternion Rear = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        public static ushort CoreId, InfuserId, CoilId, StraightId, CornerId, TeeId, SpacerId;
        public static uint HeliumId { get; private set; }
        public static ModContext Mod { get; private set; }
        public static bool WorldReady => CoreId != 0 && Mod.World.Current?.State == WorldState.Loaded;

        internal static ContentId Key(string id) => new(ModId, id);

        public static bool IsConduit(ushort id) =>
            StraightId != 0 && (id == StraightId || id == CornerId || id == TeeId || id == SpacerId);

        public static bool IsCore(StatefulPart part) => CoreId != 0 && part.Settings.id == CoreId;

        internal static void Register(ModContext mod)
        {
            Mod = mod;
            MatrixItems.Register(mod);
            mod.BuildCategories.Register(new CategoryDefinition(Key("warp"), "Warp10") { Order = 110 });
            mod.Components.Register("drive_state", _ => new WarpPartState());
            mod.Components.Register("drive_visual", _ => new WarpPartVisual(), new ComponentOptions { Role = ComponentRole.Visual });
            foreach (var part in PartCatalog.Parts)
            {
                var size = new Vector3(part.Width, part.Height, part.Length);
                var builder = mod.Parts.Create(part.Id).WithName(part.Name).WithDescription(Description(part.Id))
                    .WithCategory("warp").WithModel("models/" + part.Id + ".glb").WithSize(size).WithMass(part.Mass)
                    .AddComponent<WarpPartState>().AddComponent<WarpPartVisual>();
                foreach (var cost in Costs(part.Id))
                    builder.WithCost(cost.Item, cost.Quantity);
                foreach (var box in ModelCatalog.Physics(part.Id, size))
                    builder.WithCollider(box);
                ConfigurePlacement(builder, part.Id);
                if (part.Id == "core")
                {
                    var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
                    builder.WithNativeStorage()
                        .WithSocket(new SocketDefinition("fuel", SocketKind.Fluid, new Vector3(-1.5f, .07f, .125f),
                            FuelSocket, yaw) { Label = "Fuel In" });
                    if (OptionalPeripheral.Enabled)
                        builder.WithSocket(new SocketDefinition("telemetry", SocketKind.Signal, new Vector3(-1.5f, .07f, -.375f),
                            TelemetrySocket, yaw) { Label = "Peripheral", CreateFluidBufferOnContact = false });
                }
                builder.Register();
            }

            mod.Research.Register(new ResearchDefinition(Key("prototype"), "Interstellar Travel")
            {
                Prerequisites = new[] { new ContentId("native", "20") },
                Costs = Recipe(80, 60, shards: 20),
                UnlocksParts = PartCatalog.Parts.Select(part => Key(part.Id)).ToArray(),
                UnlocksRecipes = MatrixItems.GetRecipeIds()
            });
        }

        private static string Description(string part) => part switch
        {
            "core" => "Converts Hydrogen or Helium into warp plasma. Install an Annihilation Matrix and connect the core to both infusers.",
            "infuser" => "Feeds a row of warp coils. Place two infusers side by side, connect them to the core, and build matching coil rows behind them.",
            "coil" => "Generates the warp field. Aim at an infuser or coil to extend its nacelle with an aligned coil.",
            "conduit_straight" => "Carries warp plasma between the core and infusers.",
            "conduit_corner" => "Turns a plasma line. Scroll during placement to choose the direction.",
            "conduit_tee" => "Splits a plasma line. Scroll during placement to position the branch.",
            "conduit_spacer" => "A quarter-metre conduit for closing small gaps.",
            _ => throw new ArgumentOutOfRangeException(nameof(part))
        };

        private static ItemCost[] Recipe(int iron, int copper, int glass = 0, int shards = 0)
        {
            var costs = new System.Collections.Generic.List<ItemCost>
            {
                new(Item.Native.Iron, iron),
                new(Item.Native.Copper, copper)
            };
            if (glass > 0) costs.Add(new ItemCost(Item.Native.Glass, glass));
            if (shards > 0) costs.Add(new ItemCost(Item.Native.StellarShard, shards));
            return costs.ToArray();
        }

        private static ItemCost[] Costs(string part) => part switch
        {
            "core" => Recipe(60, 80, 30, 20),
            "infuser" => Recipe(40, 60, shards: 10),
            "coil" => Recipe(15, 30, shards: 5),
            _ => Recipe(2, 2, 2)
        };

        private static void ConfigurePlacement(PartBuilder builder, string part)
        {
            if (part == "coil")
            {
                builder.WithPlacement(PlacementSurface.Jigsaw)
                    .WithJigsawNode(new JigsawEndpointDefinition(NacelleJoint, new Vector3(0, NacelleLayout.Height / 2, NacelleLayout.CoilLength / 2)))
                    .WithJigsawPoint(NacelleRear(NacelleLayout.CoilLength));
                return;
            }

            var kind = part switch
            {
                "core" => PlasmaPartKind.Core,
                "infuser" => PlasmaPartKind.Infuser,
                "conduit_straight" => PlasmaPartKind.Straight,
                "conduit_corner" => PlasmaPartKind.Corner,
                "conduit_tee" => PlasmaPartKind.Tee,
                "conduit_spacer" => PlasmaPartKind.Spacer,
                _ => throw new ArgumentOutOfRangeException(nameof(part))
            };
            var conduit = PlasmaNetwork.IsConduit(kind);
            builder.WithPlacement(conduit ? PlacementSurface.Jigsaw : PlacementSurface.Floor);
            foreach (var port in PlasmaNetwork.Ports(kind))
            {
                var yaw = MathF.Atan2(port.Normal.X, port.Normal.Z);
                var flange = new JigsawEndpointDefinition(PlasmaJoint, port.Position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
                builder.WithJigsawPoint(flange);
                if (conduit) builder.WithJigsawNode(flange);
            }
            if (kind == PlasmaPartKind.Infuser) builder.WithJigsawPoint(NacelleRear(NacelleLayout.InfuserLength));
        }

        private static JigsawEndpointDefinition NacelleRear(float length) =>
            new(NacelleJoint, new Vector3(0, NacelleLayout.Height / 2, -length / 2), Rear)
            {
                ForcedRollDegrees = 0f,
                ExtendChainOnAim = true
            };

        public static void Bind()
        {
            var parts = new PartSettingsProvider().GetAllPartSettings();
            ushort PartId(string key) => parts.Single(part => part != null && part.name == Key(key).ToString()).id;
            var items = UnityResources.FindObjectsOfTypeAll<ItemSettings>();
            MatrixItems.Bind(items);
            HeliumId = items.Single(item => item.name == BuiltInFluidIds.Helium.ToString() && item.isFluid).id;

            var technology = UnityResources.FindObjectsOfTypeAll<ResearchSettings>()
                .Single(research => research.name == Key("prototype").ToString());
            var pump = parts.Single(part => part != null && part.id == FluidPumpId);
            technology.unlockedParts = technology.unlockedParts.Append(pump).Distinct().ToArray();

            InfuserId = PartId("infuser");
            CoilId = PartId("coil");
            StraightId = PartId("conduit_straight");
            CornerId = PartId("conduit_corner");
            TeeId = PartId("conduit_tee");
            SpacerId = PartId("conduit_spacer");
            CoreId = PartId("core");
        }

        public static void Clear()
        {
            CoreId = InfuserId = CoilId = StraightId = CornerId = TeeId = SpacerId = 0;
            HeliumId = 0;
            MatrixItems.Unload();
        }
    }
}
