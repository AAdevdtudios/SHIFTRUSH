using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.Vehicles
{
    public static class CarPaint
    {
        public static readonly string[] Names = { "Factory", "Red", "Teal", "Violet" };
        public static readonly Color[] Colours =
        {
            new Color32(221, 215, 204, 255), new Color32(188, 37, 60, 255),
            new Color32(75, 171, 187, 255), new Color32(65, 61, 86, 255)
        };
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Color = Shader.PropertyToID("_Color");
        const string Key = "SR_CarPaint_";

        public static int Choice(RaceCatalog.Car car) => Mathf.Clamp(PlayerPrefs.GetInt(Key + car.id, 0), 0, Colours.Length - 1);

        public static void Choose(RaceCatalog.Car car, int choice)
        {
            PlayerPrefs.SetInt(Key + car.id, choice);
            PlayerPrefs.Save();
        }

        static bool IsBody(Material material) => material != null &&
            material.name.StartsWith("ColorVar", System.StringComparison.OrdinalIgnoreCase) &&
            (material.HasProperty(BaseColor) || material.HasProperty(Color));

        public static bool Supports(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                    if (IsBody(material)) return true;
            return false;
        }

        public static void Apply(GameObject root, RaceCatalog.Car car)
        {
            int choice = Choice(car);
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var material = slots[i];
                    if (!IsBody(material)) continue;
                    int property = material.HasProperty(BaseColor) ? BaseColor : Color;
                    renderer.GetPropertyBlock(properties, i);
                    if (choice == 0 && !properties.HasColor(property)) continue;
                    properties.SetColor(property, choice == 0 ? material.GetColor(property) : Colours[choice]);
                    renderer.SetPropertyBlock(properties, i);
                }
            }
        }
    }
}
