using System;
using UnityEngine;

namespace Relicfall.Data
{
    public enum HeroClassId { Hunter, Vanguard, Recon, Tech }
    public enum GearSlot { Weapon, Armor, Gauntlet, Core }
    public enum ItemRarity { Common, Rare, Epic, Legendary }
    public enum BiomeId { SunkenCanyons, GlassSaltFlats, OvergrownSpire, AshfallCaldera }
    public enum BossArchetype { SpiderMech, RingSentinel, BioStalker, CoreTitan }
    public enum SkillDeliveryType { DashSlash, ArcBurst, Shockwave, PierceBeam, ShieldBash, UltimateOverdrive }

    [Serializable]
    public struct SkillDefinition
    {
        public string skillId;
        public string displayName;
        [TextArea] public string description;
        public SkillDeliveryType deliveryType;
        public float cooldownSec;
        public float damageMultiplier;
        public float range;
        public float aoeRadius;
        public Color energyTint;
        public string animatorTrigger;
        public GameObject vfxPrefab;
    }

    [CreateAssetMenu(fileName = "HeroConfig", menuName = "RELICFALL/Hero Config")]
    public sealed class HeroConfigSO : ScriptableObject
    {
        [Header("Identity")]
        public HeroClassId classId;
        public string heroName;
        public string heroTitle;
        [TextArea] public string lore;
        public int unlockTokenCost;

        [Header("AAA Art & Sculpted 3D Rig")]
        public Sprite portraitSprite;
        public GameObject sculptedHeroPrefab;
        public Color primaryEnergyColor = new(0.21f, 0.89f, 0.97f);
        public Color accentEnergyColor = new(0.96f, 0.65f, 0.14f);

        [Header("Base Combat Stats")]
        public int baseMaxHp = 1150;
        public int baseAttack = 128;
        public int baseDefense = 48;
        public float moveSpeed = 9.5f;
        [Range(0f, 1f)] public float baseCritRate = 0.24f;
        public bool isRanged;

        [Header("Skill Kit & Ultimate")]
        public SkillDefinition[] skills = new SkillDefinition[3];
        public SkillDefinition ultimateSkill;
    }
}
