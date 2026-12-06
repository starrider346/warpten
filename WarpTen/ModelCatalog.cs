using System.Collections.Generic;
using StellarWorks.Parts;
using UnityEngine;
using Vector3 = System.Numerics.Vector3;

namespace WarpTen
{
    internal static class ModelCatalog
    {
        private static readonly Color PowerTint = new(.015f, .7f, .88f, 1);
        private static readonly Color HeliumPowerTint = new(1, .015f, .025f, 1);
        private static readonly Color IdlePowerTint = new(.40f, .43f, .46f, 1);
        private static readonly Color StatusTint = new(.47f, .9f, .16f, 1);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        public static void PaintPower(Renderer renderer, MaterialPropertyBlock properties, bool indicator, float charge, bool helium)
        {
            var active = helium ? HeliumPowerTint : indicator ? StatusTint : PowerTint;
            renderer.GetPropertyBlock(properties);
            properties.SetColor(BaseColor, Color.Lerp(IdlePowerTint, active, charge));
            properties.SetColor(EmissionColor, active * ((indicator ? 1 : 6) * charge));
            renderer.SetPropertyBlock(properties);
        }

        public static IReadOnlyList<BoxColliderDefinition> Physics(string id, Vector3 size)
        {
            if (id == "conduit_spacer")
                return new[] { Box(0, .25f, 0, .428f, .428f, .25f) };

            if (id.StartsWith("conduit_", System.StringComparison.Ordinal))
            {
                var shapes = new List<BoxColliderDefinition>
                {
                    Box(0, .5f, 0, .36f, .36f, .36f),
                    Box(0, .5f, -.25f, .44f, .44f, .5f)
                };
                if (id == "conduit_straight" || id == "conduit_tee")
                    shapes.Add(Box(0, .5f, .25f, .44f, .44f, .5f));
                if (id != "conduit_straight")
                    shapes.Add(Box(.25f, .5f, 0, .5f, .44f, .44f));
                return shapes;
            }

            if (id == "core")
                return new[]
                {
                    Box(0, .15f, 0, 3, .3f, 3),
                    Box(0, 2.85f, 0, 3, .3f, 3),
                    Box(0, 1.5f, 0, 2.5f, 2.4f, 2.5f)
                };

            if (id == "coil")
                return new[]
                {
                    Box(0, .225f, 0, 3, .45f, 1),
                    Box(0, 1.775f, 0, 3, .45f, 1),
                    Box(-1.25f, 1, 0, .5f, 1.1f, 1),
                    Box(1.25f, 1, 0, .5f, 1.1f, 1)
                };

            return new[] { Box(0, size.Y / 2, 0, size.X, size.Y, size.Z) };
        }

        private static BoxColliderDefinition Box(float x, float y, float z, float width, float height, float depth) =>
            new(new Vector3(width, height, depth), new Vector3(x, y, z));
    }
}
