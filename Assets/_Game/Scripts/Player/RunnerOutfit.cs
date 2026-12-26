using InfiniteRoad.Core;
using UnityEngine;

namespace InfiniteRoad.Player
{
    // Dresses the runner in a look from the shop: recolours its vest, shorts and shoes.
    // The colours are set per renderer (a MaterialPropertyBlock), so the shared materials are never changed
    // and the classic look is simply "no override".
    public static class RunnerOutfit
    {
        // The names of the runner's materials (as the scene builder creates them)
        private const string ShirtMaterial = "RunnerVest";
        private const string ShortsMaterial = "RunnerShorts";
        private const string ShoeMaterial = "RunnerShoe";

        // The colour property of URP Lit (and of our curved copy of it)
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // Re-used so no garbage is made
        private static MaterialPropertyBlock block;

        // Puts the look the player wears (from the shop) on the runner
        public static void ApplyEquipped()
        {
            Apply(Shop.EquippedOutfit);
        }

        // Puts a look on the runner (the classic look removes every colour override)
        public static void Apply(OutfitData outfit)
        {
            PlayerController runner = PlayerController.Current != null
                ? PlayerController.Current
                : Object.FindAnyObjectByType<PlayerController>(); // the editor preview has no "Current"
            if (runner == null || outfit == null) return; // no runner in this scene: nothing to dress

            if (block == null) block = new MaterialPropertyBlock();
            bool classic = outfit.id == Shop.ClassicOutfitId;

            foreach (Renderer part in runner.GetComponentsInChildren<Renderer>(true))
            {
                Material material = part.sharedMaterial;
                if (material == null) continue;

                // Which colour this part should get (null: not a part of the outfit, e.g. skin or hair)
                Color? colour = material.name.StartsWith(ShirtMaterial) ? outfit.shirt
                              : material.name.StartsWith(ShortsMaterial) ? outfit.shorts
                              : material.name.StartsWith(ShoeMaterial) ? outfit.shoe
                              : (Color?)null;
                if (colour == null) continue;

                if (classic)
                {
                    part.SetPropertyBlock(null); // back to the material's own colour
                    continue;
                }
                part.GetPropertyBlock(block);
                block.SetColor(BaseColorId, colour.Value);
                part.SetPropertyBlock(block);
            }
        }
    }
}
