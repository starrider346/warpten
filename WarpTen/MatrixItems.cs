using System;
using System.Collections.Generic;
using System.Linq;
using Items.Model;
using StellarWorks.API;
using StellarWorks.Assets;
using StellarWorks.Content;
using StellarWorks.Parts;
using UnityEngine;
using WarpTen.Simulation;

namespace WarpTen
{
    internal static class MatrixItems
    {
        private static readonly Dictionary<uint, MatrixGrade> Items = new();
        private static readonly List<UnityModelInstance> Models = new();

        private static string Key(MatrixGrade grade) => "annihilation_matrix_" + char.ToLowerInvariant(grade.Code);

        public static ContentId[] GetRecipeIds() => MatrixGrade.All.Select(grade => Content.Key(Key(grade))).ToArray();

        public static void Register(ModContext mod)
        {
            ContentId? previousMatrix = null;
            foreach (var grade in MatrixGrade.All)
            {
                var id = Content.Key(Key(grade));
                var name = $"Annihilation Matrix — Grade {grade.Code}";
                mod.Items.Register(new ItemDefinition(id, name)
                {
                    Mass = 1,
                    StackSize = 1,
                    Icon = new AssetReference(Content.ModId, $"icons/matrix_{char.ToLowerInvariant(grade.Code)}.png")
                });

                var (shards, iron, copper, glass) = grade.Code switch
                {
                    'D' => (25, 40, 30, 20),
                    'C' => (50, 60, 45, 30),
                    'B' => (75, 80, 60, 45),
                    'A' => (100, 120, 90, 60),
                    _ => throw new ArgumentOutOfRangeException(nameof(grade), grade.Code, "Unknown matrix grade.")
                };
                var ingredients = new List<ItemCost>
                {
                    new(Item.Native.StellarShard, shards),
                    new(Item.Native.Iron, iron),
                    new(Item.Native.Copper, copper),
                    new(Item.Native.Glass, glass)
                };
                if (previousMatrix is { } requiredMatrix)
                    ingredients.Add(new ItemCost(requiredMatrix, 1));

                mod.Recipes.Register(new RecipeDefinition(id, name, id) { Ingredients = ingredients });
                previousMatrix = id;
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
