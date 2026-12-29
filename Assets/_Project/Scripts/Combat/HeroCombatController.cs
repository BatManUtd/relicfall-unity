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
    /// Frame-accurate mobile/tablet Action RPG Hero Controller with procedural slash/shockwave VFX,
    /// responsive run/swing motion, Auto-Target Assist, 3-Hit Combos, Hit-Stop, Perfect Dodge Slow-Mo,
    /// 3 Class Skills, and Ultimate Overdrive.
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
        public float UltimateCharge { get; private set; } = 35f;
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
        private int _attackPower = 140;
        private int _defense = 50;
        private float _moveSpeed = 9.8f;
        private float _critRate = 0.25f;

        private float _atkBonusMult;
        private float _spdBonusMult;
        private float _critBonusAdd;
        private float _cdReduction;
        private float _lifesteal;
        private float _ultChargeMult = 1f;

        private int _comboIndex;
        private float _comboResetTimer;
        private float _comboRankTimer;
        private float _attackCooldown;
        private float _dodgeCooldown;
        private float _dodgeTimer;
        private float _invulnTimer;
        private float _swingVisualTimer;
        private Vector3 _dodgeDir;
        private bool _isDowned;
        private Transform _visualChild;

        private static readonly int AnimMoveSpeed = Animator.StringToHash("MoveSpeed");
        private static readonly int AnimAttackIdx = Animator.StringToHash("ComboIndex");
        private static readonly int AnimAttackTrig = Animator.StringToHash("Attack");
        private static readonly int AnimDodgeTrig = Animator.StringToHash("Dodge");

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (transform.childCount > 0) _visualChild = transform.GetChild(0);
        }

        public void SetVisualChild(Transform visual)
        {
            _visualChild = visual;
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
            UltimateCharge = 35f;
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
            SpawnShockwaveVfx(transform.position, new Color(0.25f, 0.95f, 0.66f), 5.5f);
            OnStatsUpdated?.Invoke();
        }

        public void ResurrectWithReviveCore()
        {
            _isDowned = false;
            CurrentHp = MaxHp;
            CurrentShield = Mathf.RoundToInt(MaxHp * 0.35f);
            UltimateCharge = 100f;
            _invulnTimer = 2.0f;
            SpawnShockwaveVfx(transform.position, new Color(1f, 0.72f, 0.2f), 8.5f);
            OnStatusCallout?.Invoke("REVIVE OVERDRIVE!");
            GameBootstrap.Instance?.AudioDirector?.PlayUltimate();
            OnCameraImpulse?.Invoke(0.75f);
            OnStatsUpdated?.Invoke();
        }

        public void TriggerPrimaryAttack()
        {
            if (_isDowned || _attackCooldown > 0f || heroConfig == null) return;

            SnapToNearestTarget(12f);
            _comboIndex = (_comboIndex + 1) % 3;
            _comboResetTimer = 1.2f;
            _attackCooldown = heroConfig.isRanged ? 0.24f : 0.27f;
            _swingVisualTimer = 0.22f;

            if (animator != null)
            {
                animator.SetInteger(AnimAttackIdx, _comboIndex);
                animator.SetTrigger(AnimAttackTrig);
            }

            // Forward combat micro-lunge + glowing Slash Arc VFX
            if (!heroConfig.isRanged) _cc.Move(transform.forward * 0.55f);
            Color arcColor = _comboIndex == 2 ? heroConfig.accentEnergyColor : heroConfig.primaryEnergyColor;
            SpawnSlashVfx(transform.position + Vector3.up * 1.15f + transform.forward * 1.1f, transform.rotation, arcColor, _comboIndex == 2 ? 3.8f : 2.9f);

            GameBootstrap.Instance?.AudioDirector?.PlaySlash(_comboIndex);
            float mult = _comboIndex == 2 ? 1.55f : (_comboIndex == 1 ? 1.18f : 1.0f);
            Vector3 hitOrigin = transform.position + transform.forward * (heroConfig.isRanged ? 5.5f : 2.1f);
            float radius = heroConfig.isRanged ? 4.0f : (_comboIndex == 2 ? 4.2f : 3.4f);
            DealAreaDamage(hitOrigin, radius, mult, 10f);
        }

        public void TriggerDodge()
        {
            if (_isDowned || _dodgeCooldown > 0f) return;

            _dodgeCooldown = 1.0f;
            _dodgeTimer = 0.22f;
            _invulnTimer = 0.38f;

            _dodgeDir = _moveInput.sqrMagnitude > 0.04f
                ? new Vector3(_moveInput.x, 0f, _moveInput.y).normalized
                : transform.forward;
            transform.rotation = Quaternion.LookRotation(_dodgeDir, Vector3.up);

            if (animator != null) animator.SetTrigger(AnimDodgeTrig);

            bool perfect = false;
            foreach (var hazard in FindObjectsByType<TelegraphHazard>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(transform.position, hazard.transform.position);
                if (d <= hazard.Radius + 1.25f && hazard.NormalizedProgress >= 0.42f)
                {
                    perfect = true;
                    break;
                }
            }

            Color dodgeColor = heroConfig != null ? heroConfig.primaryEnergyColor : new Color(0.21f, 0.89f, 0.97f);
            SpawnShockwaveVfx(transform.position, perfect ? new Color(0.21f, 0.92f, 1f) : dodgeColor, perfect ? 5.2f : 2.4f);
            if (perfect)
            {
                UltimateCharge = Mathf.Min(100f, UltimateCharge + 20f);
                OnStatusCallout?.Invoke("PERFECT DODGE!");
                GameBootstrap.Instance?.AudioDirector?.PlayPerfectDodge();
                StartCoroutine(TimeDilationRoutine(0.32f, 0.42f));
                OnStatsUpdated?.Invoke();
            }
            else
            {
                GameBootstrap.Instance?.AudioDirector?.PlaySlash(0);
            }
        }

        public void TriggerSkill(int slot)
        {
            if (_isDowned || heroConfig == null || slot < 0 || slot >= 3) return;
            if (SkillCooldowns[slot] > 0f) return;

            bool hasDef = heroConfig.skills != null && slot < heroConfig.skills.Length && !string.IsNullOrEmpty(heroConfig.skills[slot].skillId);
            float baseCd = hasDef ? Mathf.Max(2.5f, heroConfig.skills[slot].cooldownSec) : (4.5f + slot * 2.0f);
            float dmgMult = hasDef ? Mathf.Max(1.8f, heroConfig.skills[slot].damageMultiplier) : (2.2f + slot * 0.45f);
            float aoe = hasDef ? Mathf.Max(3.5f, heroConfig.skills[slot].aoeRadius) : (4.2f + slot * 0.7f);
            Color tint = hasDef && heroConfig.skills[slot].energyTint.a > 0.01f ? heroConfig.skills[slot].energyTint : heroConfig.primaryEnergyColor;

            SkillCooldowns[slot] = Mathf.Max(1.5f, baseCd * (1f - _cdReduction));
            _swingVisualTimer = 0.3f;

            SnapToNearestTarget(12f);
            if (slot == 0)
            {
                _invulnTimer = Math.Max(_invulnTimer, 0.3f);
                _cc.Move(transform.forward * 4.2f);
            }
            else if (slot == 2)
            {
                CurrentShield = Mathf.Min(Mathf.RoundToInt(MaxHp * 0.45f), CurrentShield + Mathf.RoundToInt(MaxHp * 0.22f));
            }

            SpawnSlashVfx(transform.position + Vector3.up * 1.25f, transform.rotation, tint, aoe);
            SpawnShockwaveVfx(transform.position, tint, aoe);
            DealAreaDamage(transform.position + transform.forward * 1.4f, aoe, dmgMult, 26f);
            GameBootstrap.Instance?.AudioDirector?.PlayCritImpact();
            OnCameraImpulse?.Invoke(0.42f);
            OnStatsUpdated?.Invoke();
        }

        public void TriggerUltimate()
        {
            if (_isDowned || heroConfig == null || UltimateCharge < 100f) return;

            UltimateCharge = 0f;
            _invulnTimer = 1.3f;
            _swingVisualTimer = 0.5f;
            SnapToNearestTarget(14f);

            string ultName = !string.IsNullOrEmpty(heroConfig.ultimateSkill.displayName)
                ? heroConfig.ultimateSkill.displayName
                : "HELIOS OVERDRIVE";
            float ultMult = heroConfig.ultimateSkill.damageMultiplier > 1f ? heroConfig.ultimateSkill.damageMultiplier : 6.5f;
            float ultRadius = heroConfig.ultimateSkill.aoeRadius > 2f ? heroConfig.ultimateSkill.aoeRadius : 8.8f;

            SpawnShockwaveVfx(transform.position, new Color(1f, 0.72f, 0.18f), ultRadius);
            SpawnSlashVfx(transform.position + Vector3.up * 1.5f, transform.rotation, new Color(0.21f, 0.92f, 1f), ultRadius * 0.85f);

            OnStatusCallout?.Invoke($"{ultName} UNLEASHED!");
            GameBootstrap.Instance?.AudioDirector?.PlayUltimate();
            OnCameraImpulse?.Invoke(0.95f);
            StartCoroutine(TimeDilationRoutine(0.15f, 0.08f));
            DealAreaDamage(transform.position + transform.forward * 2.0f, ultRadius, ultMult, 58f);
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
                OnFloatingNumber?.Invoke(transform.position + Vector3.up * 2.1f, mitigated, false, false);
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
            _swingVisualTimer = Mathf.Max(0f, _swingVisualTimer - dt);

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
                velocity = _dodgeDir * (effSpeed * 2.35f);
            }
            else
            {
                Vector3 dir = new(_moveInput.x, 0f, _moveInput.y);
                velocity = dir * effSpeed;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 14f);
                }
            }

            velocity.y = -9.81f;
            _cc.Move(velocity * dt);

            // Clamp inside combat arena radius cleanly
            Vector2 flat = new(transform.position.x, transform.position.z);
            if (flat.magnitude > 20f)
            {
                flat = flat.normalized * 20f;
                transform.position = new Vector3(flat.x, transform.position.y, flat.y);
            }

            if (animator != null)
            {
                animator.SetFloat(AnimMoveSpeed, _moveInput.magnitude);
            }
            else if (_visualChild != null)
            {
                // Crisp procedural stride bob & combat lean when sculpted mesh has no Animator clips yet
                float bob = _moveInput.sqrMagnitude > 0.02f ? Mathf.Abs(Mathf.Sin(Time.time * 14f)) * 0.14f : Mathf.Sin(Time.time * 2.4f) * 0.03f;
                float swingYaw = _swingVisualTimer > 0f ? Mathf.Sin((_swingVisualTimer / 0.24f) * Mathf.PI) * (_comboIndex % 2 == 0 ? 42f : -42f) : 0f;
                _visualChild.localPosition = new Vector3(0f, bob, 0f);
                _visualChild.localRotation = Quaternion.Euler(_moveInput.magnitude * 8f, swingYaw, 0f);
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
                int dmg = Mathf.Max(14, Mathf.RoundToInt(effAtk * dmgMult * variance * (isCrit ? 1.75f : 1f)));

                target.TakeDamage(dmg, isCrit, staggerAmt);
                OnFloatingNumber?.Invoke(target.Transform.position + Vector3.up * 2.2f, dmg, isCrit, false);

                if (_lifesteal > 0f)
                {
                    CurrentHp = Mathf.Min(MaxHp, CurrentHp + Mathf.RoundToInt(dmg * _lifesteal));
                }

                ComboCount += 1;
                MaxCombo = Mathf.Max(MaxCombo, ComboCount);
                _comboRankTimer = 4.2f;
                UltimateCharge = Mathf.Min(100f, UltimateCharge + (isCrit ? 6.5f : 4.2f) * _ultChargeMult);

                if (isCrit)
                {
                    GameBootstrap.Instance?.AudioDirector?.PlayCritImpact();
                    StartCoroutine(TimeDilationRoutine(0.12f, 0.035f));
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

        private static Material CreateGuaranteedVfxMaterial(Color hdrColor)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor", hdrColor);
            return mat;
        }

        private void SpawnSlashVfx(Vector3 pos, Quaternion rot, Color color, float scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(pos, rot * Quaternion.Euler(14f, 0f, 0f));
            go.transform.localScale = new Vector3(scale, 0.04f, scale * 0.55f);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color hdr = new Color(color.r * 2.1f, color.g * 2.1f, color.b * 2.1f, 0.78f);
            r.sharedMaterial = CreateGuaranteedVfxMaterial(hdr);
            StartCoroutine(AnimateTransientVfx(go, 0.24f, new Vector3(scale * 1.45f, 0.02f, scale * 0.85f), true, hdr));
        }

        private void SpawnShockwaveVfx(Vector3 pos, Color color, float maxRadius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(new Vector3(pos.x, 0.12f, pos.z), Quaternion.identity);
            go.transform.localScale = new Vector3(0.6f, 0.03f, 0.6f);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color hdr = new Color(color.r * 1.8f, color.g * 1.8f, color.b * 1.8f, 0.62f);
            r.sharedMaterial = CreateGuaranteedVfxMaterial(hdr);
            StartCoroutine(AnimateTransientVfx(go, 0.36f, new Vector3(maxRadius * 1.7f, 0.02f, maxRadius * 1.7f), false, hdr));
        }

        private IEnumerator AnimateTransientVfx(GameObject go, float duration, Vector3 targetScale, bool spin, Color startColor)
        {
            float t = 0f;
            Vector3 startScale = go.transform.localScale;
            var r = go.GetComponent<Renderer>();
            var mat = r != null ? r.sharedMaterial : null;
            while (t < duration && go != null)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                go.transform.localScale = Vector3.Lerp(startScale, targetScale, 1f - Mathf.Pow(1f - k, 3f));
                if (spin) go.transform.Rotate(0f, 520f * Time.deltaTime, 0f, Space.Self);
                if (mat != null)
                {
                    Color c = startColor;
                    c.a = startColor.a * (1f - k);
                    mat.SetColor("_BaseColor", c);
                }
                yield return null;
            }
            if (mat != null) Destroy(mat);
            if (go != null) Destroy(go);
        }

        private IEnumerator TimeDilationRoutine(float scale, float unscaledDuration)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(unscaledDuration);
            Time.timeScale = 1f;
        }
    }
}
