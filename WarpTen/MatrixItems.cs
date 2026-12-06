using System.Collections.Generic;
using System.Linq;
using Items.Model;
using StellarWorks.API;
using StellarWorks.Assets;
using StellarWorks.Content;
using UnityEngine;
using WarpTen.Simulation;

namespace WarpTen
{
    internal static class MatrixItems
    {
        private static readonly Dictionary<uint, MatrixGrade> Items = new();
        private static readonly List<UnityModelInstance> Models = new();

        private static string Key(MatrixGrade grade) => "annihilation_matrix_" + char.ToLowerInvariant(grade.Code);

        public static void Register(ModContext mod)
        {
            foreach (var grade in MatrixGrade.All)
            {
                mod.Items.Register(new ItemDefinition(Content.Key(Key(grade)), $"Annihilation Matrix — Grade {grade.Code}")
                {
                    Mass = 1,
                    StackSize = 1,
                    Icon = new AssetReference(Content.ModId, $"icons/matrix_{char.ToLowerInvariant(grade.Code)}.png")
                });
            }
        }

        public static void Bind(ItemSettings[] available)
        {
            using var lease = Content.Mod.Assets.LoadModelAsync("models/matrix.glb").GetAwaiter().GetResult();
            foreach (var grade in MatrixGrade.All)
            {
                var id = Content.Key(Key(grade)).ToString();
                var item = available.Single(settings => settings.name == id && !settings.isFluid);
                Items.Add(item.id, grade);
                var root = item.itemObject.transform;
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    renderer.enabled = false;
                var instance = Content.Mod.Assets.InstantiateModel(lease, root);
                Models.Add(instance);
                var tint = grade.Code switch
                {
                    'A' => new Color(.85f, .4f, 1),
                    'B' => new Color(.25f, .65f, 1),
                    'C' => new Color(.3f, .9f, .45f),
                    _ => new Color(1, .65f, .2f)
                };
                foreach (var renderer in instance.Root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var material = renderer.sharedMaterial;
                    if (material.name == "matrix_core")
                        material.SetColor("_BaseColor", new Color(tint.r * .16f, tint.g * .16f, tint.b * .16f));
                    else if (material.name == "matrix_flux")
                        material.SetColor("_BaseColor", tint);
                }
            }
        }

        public static void Unload()
        {
            foreach (var model in Models) model.Dispose();
            Models.Clear();
            Items.Clear();
        }

        public static bool TryGet(uint id, out MatrixGrade grade) => Items.TryGetValue(id, out grade);
        public static bool Contains(uint id) => Items.ContainsKey(id);
    }
}
