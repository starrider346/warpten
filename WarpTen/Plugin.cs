using System.IO;
using System;
using MelonLoader.Utils;
using MelonLoader;
using Newtonsoft.Json;
using StellarWorks.API;
using UnityEngine.InputSystem;
using UnityEngine;
using WarpTen.Runtime;
using WarpTen.Simulation;

[assembly: MelonInfo(typeof(WarpTen.Plugin), "Warp10", "1.2.0", "StriderDev")]
[assembly: MelonGame("CuriousOwlGames", "StellarDrive")]
[assembly: MelonAdditionalDependencies("StellarWorks")]
[assembly: MelonOptionalDependencies("Compute", "Ponder")]

namespace WarpTen
{
    public sealed class Plugin : MelonMod
    {
        private IDisposable worldOpening, worldUnloading;

        public sealed class Settings
        {
            public Tuning Balance = new();
        }

        public override void OnInitializeMelon()
        {
            var path = Path.Combine(MelonEnvironment.UserDataDirectory, "WarpTen.json");
            var settings = File.Exists(path)
                ? JsonConvert.DeserializeObject<Settings>(File.ReadAllText(path))
                : new Settings();
            if (settings?.Balance == null)
                throw new InvalidOperationException("WarpTen.json must contain valid settings.");
            settings.Balance.Validate();
            var oldReserve = settings.Balance.ReserveSeconds == 5;
            if (oldReserve)
                settings.Balance.ReserveSeconds = 2;
            if (!File.Exists(path) || oldReserve)
                File.WriteAllText(path, JsonConvert.SerializeObject(settings, Formatting.Indented));
            DriveRuntime.Tuning = settings.Balance;
            var mod = StellarWorksApi.RegisterMod(Content.ModId, typeof(Plugin).Assembly);
            OptionalPeripheral.Initialize();
            Content.Register(mod);
            worldOpening = mod.Events.World.Opening.Subscribe("bind_warp", _ => Content.Bind());
            worldUnloading = mod.Events.World.Unloading.Subscribe("clear_warp", _ => Clear());
            NativeHooks.Install(HarmonyInstance);
            WarpTunnel.Install(HarmonyInstance);
            CorePanel.Install(HarmonyInstance);
            OptionalPonder.Initialize();
            MelonLogger.Msg(
                "WarpTen ready.");
        }

        public override void OnUpdate()
        {
            var keyboard = Keyboard.current;
            if (!Application.isFocused || keyboard == null)
                return;
            if (keyboard.f9Key.wasPressedThisFrame)
                NacelleDebug.Toggle();
        }

        public override void OnLateUpdate()
        {
            NacelleDebug.LateUpdate();
            WarpTunnel.LateUpdate();
        }

        public override void OnGUI()
        {
            NacelleDebug.OnGUI();
        }

        private static void Clear()
        {
            CorePanel.Clear();
            WarpTunnel.Clear();
            NacelleDebug.Clear();
            NacelleGeometry.Clear();
            DriveRuntime.Clear();
            Content.Clear();
        }

        public override void OnDeinitializeMelon()
        {
            worldOpening?.Dispose();
            worldUnloading?.Dispose();

            CorePanel.Shutdown();
            WarpTunnel.Shutdown();
            WarpDragFlight.Uninstall();
            HarmonyInstance.UnpatchSelf();
            Clear();
        }
    }
}
