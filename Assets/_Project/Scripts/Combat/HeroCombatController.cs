using System;
using System.Collections;
using Relicfall.Core;
using Relicfall.Data;
using UnityEngine;

namespace Relicfall.Combat
{
    public interface IDamageable
    {
        Transform Transform { get; }
        bool IsAlive { get; }
        void TakeDamage(int amount, bool isCrit, float staggerDamage);
    }

    /// <summary>
    /// Frame-accurate mobile/tablet Action RPG Hero Controller.
    /// Supports Virtual Thumbstick, Bluetooth Gamepads, and Keyboard; features Auto-Target Assist,
    /// 3-Hit Combo Chains, Hit-Stop Freeze, Perfect Dodge Slow-Motion, 3 Skills, and Ultimate Overdrive.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class HeroCombatController : MonoBehaviour
    {
        [Header("Config & References")]
        [SerializeField] private HeroConfigSO heroConfig;
        [SerializeField] private Animator animator;
        [SerializeField] private LayerMask enemyLayerMask = ~0;

        public HeroConfigSO Config => heroConfig;
        public int CurrentHp { get; private set; }
        public int MaxHp { get; private set; }
        public int CurrentShield { get; private set; }
        public float UltimateCharge { get; private set; } = 30f; // 0..100
        public int ComboCount { get; private set; }
        public int MaxCombo { get; private set; }
        public float[] SkillCooldowns { get; } = new float[3];

        public event Action OnStatsUpdated;
        public event Action<Vector3, int, bool, bool> OnFloatingNumber;
        public event Action<string> OnStatusCallout;
        public event Action OnHeroDowned;
        public event Action<float> OnCameraImpulse;

        private CharacterController _cc;
        private Vector2 _moveInput;
        private int _attackPower;
        private int _defense;
        private float _moveSpeed;
        private float _critRate;

        // Augment accumulators
        private float _atkBonusMult;
        private float _spdBonusMult;
        private float _critBonusAdd;
        private float _cdReduction;
        private float _lifesteal;
        private float _ultChargeMult = 1f;

        // Combat state timers
        private int _comboIndex;
        private float _comboResetTimer;
        private float _comboRankTimer;
        private float _attackCooldown;
        private float _dodgeCooldown;
        private float _dodgeTimer;
        private float _invulnTimer;
        private Vector3 _dodgeDir;
        private bool _isDowned;

        private static readonly int AnimMoveSpeed = Animator.StringToHash("MoveSpeed");
        private static readonly int AnimAttackIdx = Animator.StringToHash("ComboIndex");
        private static readonly int AnimAttackTrig = Animator.StringToHash("Attack");
        private static readonly int AnimDodgeTrig = Animator.StringToHash("Dodge");

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
        }

        public void InitializeHero(HeroConfigSO config, int bonusHp, int bonusAtk, int bonusDef, float bonusCrit)
        {
            heroConfig = config;
            MaxHp = config.baseMaxHp + bonusHp;
            CurrentHp = MaxHp;
            CurrentShield = 0;
            _attackPower = config.baseAttack + bonusAtk;
            _defense = config.baseDefense + bonusDef;
            _moveSpeed = config.moveSpeed;
            _critRate = Mathf.Clamp(config.baseCritRate + bonusCrit, 0.05f, 0.85f);
            UltimateCharge = 30f;
            _isDowned = false;
            OnStatsUpdated?.Invoke();
        }

        public void SetMoveInput(Vector2 input)
        {
            _moveInput = Vector2.ClampMagnitude(input, 1f);
        }

        public void ApplyAugment(AugmentConfigSO aug)
        {
            if (aug == null) return;
            _atkBonusMult += aug.attackMultiplierBonus;
            _spdBonusMult += aug.moveSpeedBonus;
            _critBonusAdd += aug.critRateBonus;
            _cdReduction = Mathf.Clamp(_cdReduction + aug.cooldownReductionBonus, 0f, 0.5f);
            _lifesteal += aug.lifestealRatio;
            _ultChargeMult += aug.ultimateChargeBonus;

            if (aug.immediateHealPercent > 0f)
            {
                int heal = Mathf.RoundToInt(MaxHp * aug.immediateHealPercent);
                CurrentHp = Mathf.Min(MaxHp, CurrentHp + heal);
                OnFloatingNumber?.Invoke(transform.position + Vector3.up * 2f, heal, false, true);
            }
            OnStatsUpdated?.Invoke();
        }

        public void ResurrectWithReviveCore()
        {
            _isDowned = false;
            CurrentHp = MaxHp;
            CurrentShield = Mathf.RoundToInt(MaxHp * 0.35f);
            UltimateCharge = 100f;
            _invulnTimer = 2.0f;
            OnStatusCallout?.Invoke("REVIVE OVERDRIVE!");
            GameBootstrap.Instance?.AudioDirector?.PlayUltimate();
            OnCameraImpulse?.Invoke(0.75f);
            OnStatsUpdated?.Invoke();
        }

        public void TriggerPrimaryAttack()
        {
            if (_isDowned || _attackCooldown > 0f || heroConfig == null) return;

            SnapToNearestTarget(11f);
            _comboIndex = (_comboIndex + 1) % 3;
            _comboResetTimer = 1.2f;
            _attackCooldown = heroConfig.isRanged ? 0.24f : 0.28f;

            if (animator != null)
            {
                animator.SetInteger(AnimAttackIdx, _comboIndex);
                animator.SetTrigger(AnimAttackTrig);
            }

            GameBootstrap.Instance?.AudioDirector?.PlaySlash(_comboIndex);
            float mult = _comboIndex == 2 ? 1.55f : (_comboIndex == 1 ? 1.18f : 1.0f);
            Vector3 hitOrigin = transform.position + transform.forward * (heroConfig.isRanged ? 6.5f : 2.1f);
            float radius = heroConfig.isRanged ? 3.5f : (_comboIndex == 2 ? 3.8f : 3.1f);
            DealAreaDamage(hitOrigin, radius, mult, 9f);
        }

        public void TriggerDodge()
        {
            if (_isDowned || _dodgeCooldown > 0f) return;

            _dodgeCooldown = 1.05f;
            _dodgeTimer = 0.22f;
            _invulnTimer = 0.36f;

            _dodgeDir = _moveInput.sqrMagnitude > 0.04f
                ? new Vector3(_moveInput.x, 0f, _moveInput.y).normalized
                : transform.forward;
            transform.rotation = Quaternion.LookRotation(_dodgeDir, Vector3.up);

            if (animator != null) animator.SetTrigger(AnimDodgeTrig);

            // Detect Perfect Dodge inside any telegraph >= 45% charged
            bool perfect = false;
            foreach (var hazard in FindObjectsByType<TelegraphHazard>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(transform.position, hazard.transform.position);
                if (d <= hazard.Radius + 1.15f && hazard.NormalizedProgress >= 0.45f)
                {
                    perfect = true;
                    break;
                }
            }

            if (perfect)
            {
                UltimateCharge = Mathf.Min(100f, UltimateCharge + 18f);
                OnStatusCallout?.Invoke("PERFECT DODGE!");
                GameBootstrap.Instance?.AudioDirector?.PlayPerfectDodge();
                StartCoroutine(TimeDilationRoutine(0.32f, 0.42f));
                OnStatsUpdated?.Invoke();
            }
        }

        public void TriggerSkill(int slot)
        {
            if (_isDowned || heroConfig == null || slot < 0 || slot >= heroConfig.skills.Length) return;
            if (SkillCooldowns[slot] > 0f) return;

            var skill = heroConfig.skills[slot];
            SkillCooldowns[slot] = Mathf.Max(1.5f, skill.cooldownSec * (1f - _cdReduction));

            SnapToNearestTarget(skill.range + 3f);
            if (animator != null && !string.IsNullOrEmpty(skill.animatorTrigger))
            {
                animator.SetTrigger(skill.animatorTrigger);
            }
            if (skill.vfxPrefab != null)
            {
                Instantiate(skill.vfxPrefab, transform.position + transform.forward * 1.4f, transform.rotation);
            }

            if (skill.deliveryType == SkillDeliveryType.DashSlash || skill.deliveryType == SkillDeliveryType.ShieldBash)
            {
                _invulnTimer = Mathf.Max(_invulnTimer, 0.3f);
                _cc.Move(transform.forward * Mathf.Min(5f, skill.range * 0.7f));
                if (skill.deliveryType == SkillDeliveryType.ShieldBash)
                {
                    CurrentShield = Mathf.Min(Mathf.RoundToInt(MaxHp * 0.45f), CurrentShield + Mathf.RoundToInt(MaxHp * 0.22f));
                }
            }

            DealAreaDamage(transform.position + transform.forward * 1.5f, skill.aoeRadius, skill.damageMultiplier, 24f);
            GameBootstrap.Instance?.AudioDirector?.PlayCritImpact();
            OnCameraImpulse?.Invoke(0.38f);
            OnStatsUpdated?.Invoke();
        }

        public void TriggerUltimate()
        {
            if (_isDowned || heroConfig == null || UltimateCharge < 100f) return;

            UltimateCharge = 0f;
            _invulnTimer = 1.25f;
            var ult = heroConfig.ultimateSkill;
            SnapToNearestTarget(ult.range);

            if (animator != null && !string.IsNullOrEmpty(ult.animatorTrigger))
            {
                animator.SetTrigger(ult.animatorTrigger);
            }
            if (ult.vfxPrefab != null)
            {
                Instantiate(ult.vfxPrefab, transform.position, transform.rotation);
            }

            OnStatusCallout?.Invoke(ult.displayName);
            GameBootstrap.Instance?.AudioDirector?.PlayUltimate();
            OnCameraImpulse?.Invoke(0.9f);
            StartCoroutine(TimeDilationRoutine(0.12f, 0.08f));
            DealAreaDamage(transform.position + transform.forward * 2.5f, ult.aoeRadius, ult.damageMultiplier, 55f);
            OnStatsUpdated?.Invoke();
        }

        public void TakeDamage(int rawDamage)
        {
            if (_isDowned || _invulnTimer > 0f) return;

            int mitigated = Mathf.Max(10, Mathf.RoundToInt(rawDamage * (100f / (100f + _defense))));
            if (CurrentShield > 0)
            {
                int absorbed = Mathf.Min(CurrentShield, mitigated);
                CurrentShield -= absorbed;
                mitigated -= absorbed;
            }

            if (mitigated > 0)
            {
                CurrentHp = Mathf.Max(0, CurrentHp - mitigated);
                OnFloatingNumber?.Invoke(transform.position + Vector3.up * 2f, mitigated, false, false);
                OnCameraImpulse?.Invoke(0.4f);
            }

            if (CurrentHp <= 0)
            {
                _isDowned = true;
                OnHeroDowned?.Invoke();
            }
            OnStatsUpdated?.Invoke();
        }

        private void Update()
        {
            if (_isDowned) return;

            float dt = Time.deltaTime;
            _attackCooldown = Mathf.Max(0f, _attackCooldown - dt);
            _dodgeCooldown = Mathf.Max(0f, _dodgeCooldown - dt);
            _invulnTimer = Mathf.Max(0f, _invulnTimer - dt);

            for (int i = 0; i < 3; i++)
            {
                SkillCooldowns[i] = Mathf.Max(0f, SkillCooldowns[i] - dt);
            }

            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= dt;
                if (_comboResetTimer <= 0f) _comboIndex = 0;
            }

            if (_comboRankTimer > 0f)
            {
                _comboRankTimer -= Time.unscaledDeltaTime;
                if (_comboRankTimer <= 0f)
                {
                    ComboCount = 0;
                    OnStatsUpdated?.Invoke();
                }
            }

            float effSpeed = _moveSpeed * (1f + _spdBonusMult);
            Vector3 velocity;
            if (_dodgeTimer > 0f)
            {
                _dodgeTimer -= dt;
                velocity = _dodgeDir * (effSpeed * 2.3f);
            }
            else
            {
                Vector3 dir = new Vector3(_moveInput.x, 0f, _moveInput.y);
                velocity = dir * effSpeed;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 14f);
                }
            }

            velocity.y = -9.81f;
            _cc.Move(velocity * dt);
            if (animator != null)
            {
                animator.SetFloat(AnimMoveSpeed, _moveInput.magnitude);
            }
        }

        private void DealAreaDamage(Vector3 center, float radius, float dmgMult, float staggerAmt)
        {
            Collider[] hits = Physics.OverlapSphere(center, radius, enemyLayerMask);
            float effAtk = _attackPower * (1f + _atkBonusMult);
            float effCrit = Mathf.Clamp(_critRate + _critBonusAdd, 0.05f, 0.95f);

            foreach (var col in hits)
            {
                var target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive) continue;

                bool isCrit = UnityEngine.Random.value < effCrit;
                float variance = UnityEngine.Random.Range(0.92f, 1.08f);
                int dmg = Mathf.Max(12, Mathf.RoundToInt(effAtk * dmgMult * variance * (isCrit ? 1.75f : 1f)));

                target.TakeDamage(dmg, isCrit, staggerAmt);
                OnFloatingNumber?.Invoke(target.Transform.position + Vector3.up * 2.1f, dmg, isCrit, false);

                if (_lifesteal > 0f)
                {
                    CurrentHp = Mathf.Min(MaxHp, CurrentHp + Mathf.RoundToInt(dmg * _lifesteal));
                }

                ComboCount += 1;
                MaxCombo = Mathf.Max(MaxCombo, ComboCount);
                _comboRankTimer = 4.2f;
                UltimateCharge = Mathf.Min(100f, UltimateCharge + (isCrit ? 5.5f : 3.5f) * _ultChargeMult);

                if (isCrit)
                {
                    GameBootstrap.Instance?.AudioDirector?.PlayCritImpact();
                    StartCoroutine(TimeDilationRoutine(0.08f, 0.04f));
                }
            }
            OnStatsUpdated?.Invoke();
        }

        private void SnapToNearestTarget(float maxRange)
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, maxRange, enemyLayerMask);
            Transform best = null;
            float bestDist = maxRange;
            foreach (var col in hits)
            {
                var dmg = col.GetComponentInParent<IDamageable>();
                if (dmg == null || !dmg.IsAlive) continue;
                float d = Vector3.Distance(transform.position, dmg.Transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = dmg.Transform;
                }
            }
            if (best != null)
            {
                Vector3 toTarget = best.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                }
            }
        }

        private IEnumerator TimeDilationRoutine(float scale, float unscaledDuration)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(unscaledDuration);
            Time.timeScale = 1f;
        }
    }
}
