using UnityEngine;

namespace Relicfall.Rendering
{
    /// <summary>
    /// Upgrades imported Blender glTF hero, boss, and arena meshes onto Unity 6 URP 17
    /// Universal Render Pipeline/Lit PBR materials while preserving each sculpted sub-part's
    /// multi-material color contrast (Suit, Armor, Cloak, Skin, Gold Accent, HDR Energy Core).
    /// </summary>
    public static class RelicfallMaterialStylizer
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public static Color GetHeroCloakColor(string heroName)
        {
            string n = (heroName ?? "").ToLowerInvariant();
            if (n.Contains("kael")) return new Color(0.18f, 0.28f, 0.42f, 1f);   // Forged Cobalt
            if (n.Contains("nyx")) return new Color(0.22f, 0.14f, 0.34f, 1f);    // Midnight Plum
            if (n.Contains("orin")) return new Color(0.13f, 0.35f, 0.32f, 1f);   // Artificer Teal
            return new Color(0.58f, 0.21f, 0.14f, 1f);                           // Vance Frontier Terracotta
        }

        public static Color GetHeroArmorTint(string heroName)
        {
            string n = (heroName ?? "").ToLowerInvariant();
            if (n.Contains("kael")) return new Color(0.52f, 0.46f, 0.38f, 1f);   // Warm Heavy Gunmetal
            if (n.Contains("nyx")) return new Color(0.32f, 0.34f, 0.44f, 1f);    // Stealth Slate
            if (n.Contains("orin")) return new Color(0.68f, 0.72f, 0.76f, 1f);   // Ceramic Ivory-Silver
            return new Color(0.48f, 0.54f, 0.64f, 1f);                           // Vance Brushed Steel
        }

        /// <summary>
        /// Applies multi-part URP Lit PBR materials to a sculpted Hero .glb instance,
        /// matching Blender's exported material slot names (_Suit, _Armor, _Cloak, _Skin, _Accent, _Energy).
        /// </summary>
        public static void ApplyHeroMultiPartMaterials(
            GameObject root,
            Material armorTemplate,
            Material glowTemplate,
            Color energyColor,
            string heroName = "Vance")
        {
            if (root == null) return;

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material MakeSlot(Material tmpl, Color baseColor, float metallic, float smoothness, Color? emission = null)
            {
                Material m = tmpl != null ? new Material(tmpl) : new Material(litShader);
                if (m.shader == null || m.shader.name.Contains("Error") || m.shader.name.StartsWith("Relicfall/"))
                {
                    m.shader = litShader;
                }
                m.SetColor(BaseColorId, baseColor);
                m.SetFloat(MetallicId, metallic);
                m.SetFloat(SmoothnessId, smoothness);
                if (emission.HasValue)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor(EmissionColorId, emission.Value);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                    m.SetColor(EmissionColorId, Color.black);
                }
                m.enableInstancing = true;
                return m;
            }

            Material suitMat = MakeSlot(armorTemplate, new Color(0.14f, 0.17f, 0.23f, 1f), 0.18f, 0.42f);
            Material armorMat = MakeSlot(armorTemplate, GetHeroArmorTint(heroName), 0.58f, 0.66f);
            Material cloakMat = MakeSlot(armorTemplate, GetHeroCloakColor(heroName), 0.04f, 0.28f);
            Material skinMat = MakeSlot(null, new Color(0.86f, 0.66f, 0.52f, 1f), 0.0f, 0.34f);
            Material accentMat = MakeSlot(armorTemplate, new Color(0.90f, 0.66f, 0.22f, 1f), 0.85f, 0.78f);
            Material energyMat = MakeSlot(glowTemplate != null ? glowTemplate : armorTemplate, energyColor, 0.10f, 0.90f, energyColor * 3.4f);

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var origMats = r.sharedMaterials;
                if (origMats == null || origMats.Length == 0) continue;

                var mapped = new Material[origMats.Length];
                for (int i = 0; i < origMats.Length; i++)
                {
                    string slotName = origMats[i] != null ? origMats[i].name.ToLowerInvariant() : r.gameObject.name.ToLowerInvariant();
                    if (slotName.Contains("energy") || slotName.Contains("core") || slotName.Contains("blade") || slotName.Contains("lens"))
                        mapped[i] = energyMat;
                    else if (slotName.Contains("skin") || slotName.Contains("face"))
                        mapped[i] = skinMat;
                    else if (slotName.Contains("cloak") || slotName.Contains("cape") || slotName.Contains("scarf"))
                        mapped[i] = cloakMat;
                    else if (slotName.Contains("accent") || slotName.Contains("gold") || slotName.Contains("trim"))
                        mapped[i] = accentMat;
                    else if (slotName.Contains("suit") || slotName.Contains("undersuit"))
                        mapped[i] = suitMat;
                    else
                        mapped[i] = armorMat;
                }
                r.sharedMaterials = mapped;
            }
        }

        /// <summary>
        /// Applies multi-part URP Lit PBR materials to Boss_ForgottenGuardian.glb
        /// (Weathered Bronze, Dark Titanium, HDR Cyan Core, HDR Amber Vents).
        /// </summary>
        public static void ApplyBossMultiPartMaterials(
            GameObject root,
            Material bronzeMat,
            Material titaniumMat,
            Material cyanCoreMat,
            Material amberVentMat)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var origMats = r.sharedMaterials;
                if (origMats == null || origMats.Length == 0) continue;

                var mapped = new Material[origMats.Length];
                for (int i = 0; i < origMats.Length; i++)
                {
                    string slotName = origMats[i] != null ? origMats[i].name.ToLowerInvariant() : r.gameObject.name.ToLowerInvariant();
                    if (slotName.Contains("cyan") || slotName.Contains("core") || slotName.Contains("eye"))
                        mapped[i] = cyanCoreMat;
                    else if (slotName.Contains("amber") || slotName.Contains("vent"))
                        mapped[i] = amberVentMat;
                    else if (slotName.Contains("bronze") || slotName.Contains("gold"))
                        mapped[i] = bronzeMat;
                    else
                        mapped[i] = titaniumMat;
                }
                r.sharedMaterials = mapped;
            }
        }
    }
}
