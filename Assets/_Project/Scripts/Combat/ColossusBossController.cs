using System;
using Relicfall.Data;
using UnityEngine;
using UnityEngine.AI;

namespace Relicfall.Combat
{
    /// <summary>
    /// Multi-Phase Colossus Boss & Elite Automaton AI Controller.
    /// Drives NavMesh pursuit, Animator combat states, ArcaneStylizedLit _HitFlash feedback,
    /// 50% Phase II Overdrive transitions, Armor Break stagger, and shader Telegraph barrages.
    /// </summary>
    public sealed class ColossusBossController : MonoBehaviour, IDamageable
    {
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");

        [Header("Runtime Wiring")]
        [SerializeField] private NavMeshAgent navAgent;
        [SerializeField] private Animator animator;
        [SerializeField] private TelegraphHazard telegraphPrefab;

        public Transform Transform => transform;
        public bool IsAlive => CurrentHp > 0;
        public bool IsBoss { get; private set; }
        public string DisplayName { get; private set; }
        public int CurrentHp { get; private set; }
        public int MaxHp { get; private set; }
        public int CurrentPhase { get; private set; } = 1;
        public float StaggerNormalized => _staggerMax > 0f ? Mathf.Clamp01(_stagger / _staggerMax) : 0f;

        public event Action<ColossusBossController> OnDefeated;
        public event Action<ColossusBossController> OnPhaseChanged;
        public event Action<ColossusBossController> OnHealthChanged;

        private HeroCombatController _heroTarget;
        private int _attackDamage;
        private float _stagger;
        private float _staggerMax = 140f;
        private float _phaseTwoRatio = 0.5f;
        private float _stunTimer;
        private float _attackCooldown = 1.6f;
        private float _specialCooldown = 5.0f;
        private float _hitFlashTimer;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            if (navAgent == null) navAgent = GetComponent<NavMeshAgent>();
            _renderers = GetComponentsInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public void InitializeAsBoss(BossDefinition def, HeroCombatController hero, TelegraphHazard telegraphTemplate)
        {
            IsBoss = true;
            DisplayName = def.displayName;
            MaxHp = def.maxHp;
            CurrentHp = def.maxHp;
            _attackDamage = def.attackDamage;
            _staggerMax = Mathf.Max(80f, def.staggerThreshold);
            _phaseTwoRatio = def.phaseTwoHpRatio;
            _heroTarget = hero;
            if (telegraphTemplate != null) telegraphPrefab = telegraphTemplate;
            if (navAgent != null) navAgent.speed = def.moveSpeed;
            CurrentPhase = 1;
            OnHealthChanged?.Invoke(this);
        }

        public void InitializeAsMob(string label, int hp, int attack, float speed, HeroCombatController hero, TelegraphHazard telegraphTemplate)
        {
            IsBoss = false;
            DisplayName = label;
            MaxHp = hp;
            CurrentHp = hp;
            _attackDamage = attack;
            _staggerMax = 100f;
            _heroTarget = hero;
            if (telegraphTemplate != null) telegraphPrefab = telegraphTemplate;
            if (navAgent != null) navAgent.speed = speed;
        }

        public void TakeDamage(int amount, bool isCrit, float staggerDamage)
        {
            if (!IsAlive) return;
            CurrentHp = Mathf.Max(0, CurrentHp - amount);
            _hitFlashTimer = 0.12f;

            _stagger += staggerDamage;
            if (IsBoss && _stagger >= _staggerMax)
            {
                _stagger = 0f;
                _stunTimer = 2.6f;
                if (animator != null) animator.SetTrigger("ArmorBreak");
            }

            if (IsBoss && CurrentPhase == 1 && (float)CurrentHp / MaxHp <= _phaseTwoRatio)
            {
                CurrentPhase = 2;
                if (navAgent != null) navAgent.speed *= 1.18f;
                if (animator != null) animator.SetTrigger("PhaseTwoRoar");
                OnPhaseChanged?.Invoke(this);
            }

            OnHealthChanged?.Invoke(this);

            if (CurrentHp <= 0)
            {
                if (navAgent != null) navAgent.isStopped = true;
                if (animator != null) animator.SetTrigger("Death");
                OnDefeated?.Invoke(this);
                Destroy(gameObject, IsBoss ? 1.2f : 0.4f);
            }
        }

        private void Update()
        {
            UpdateHitFlash();
            if (!IsAlive || _heroTarget == null) return;

            if (_stunTimer > 0f)
            {
                _stunTimer -= Time.deltaTime;
                if (navAgent != null && navAgent.isOnNavMesh) navAgent.isStopped = true;
                return;
            }

            float dist = Vector3.Distance(transform.position, _heroTarget.transform.position);
            float stopDist = IsBoss ? 4.8f : 2.3f;

            if (navAgent != null && navAgent.isOnNavMesh)
            {
                navAgent.isStopped = dist <= stopDist;
                if (dist > stopDist) navAgent.SetDestination(_heroTarget.transform.position);
            }
            else if (dist > stopDist)
            {
                Vector3 dir = (_heroTarget.transform.position - transform.position).normalized;
                dir.y = 0f;
                transform.position += dir * ((IsBoss ? 4.5f : 5f) * Time.deltaTime);
                if (dir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
                }
            }

            _attackCooldown -= Time.deltaTime;
            if (IsBoss)
            {
                _specialCooldown -= Time.deltaTime;
                if (_specialCooldown <= 0f)
                {
                    _specialCooldown = CurrentPhase == 2 ? 4.2f : 6.0f;
                    int rings = CurrentPhase == 2 ? 4 : 2;
                    for (int i = 0; i < rings; i++)
                    {
                        Vector3 pos = i == 0
                            ? _heroTarget.transform.position
                            : _heroTarget.transform.position + new Vector3(UnityEngine.Random.Range(-5f, 5f), 0f, UnityEngine.Random.Range(-5f, 5f));
                        SpawnTelegraph(pos, CurrentPhase == 2 ? 3.8f : 3.2f, 1.3f, Mathf.RoundToInt(_attackDamage * 1.25f));
                    }
                }
                else if (_attackCooldown <= 0f && dist < 8.5f)
                {
                    _attackCooldown = CurrentPhase == 2 ? 2.0f : 2.7f;
                    SpawnTelegraph(_heroTarget.transform.position, 3.2f, 1.1f, _attackDamage);
                }
            }
            else if (_attackCooldown <= 0f && dist < 3.5f)
            {
                _attackCooldown = 2.2f;
                SpawnTelegraph(_heroTarget.transform.position, 2.2f, 0.95f, _attackDamage);
            }
        }

        private void SpawnTelegraph(Vector3 groundPos, float radius, float duration, int damage)
        {
            if (telegraphPrefab == null)
            {
                if (_heroTarget != null && Vector3.Distance(_heroTarget.transform.position, groundPos) <= radius)
                {
                    _heroTarget.TakeDamage(damage);
                }
                return;
            }

            groundPos.y = 0.06f;
            var hazard = Instantiate(telegraphPrefab, groundPos, Quaternion.Euler(90f, 0f, 0f));
            hazard.Initialize(radius, duration, damage, new Color(1.5f, 0.22f, 0.3f, 1f), (pos, r, dmg) =>
            {
                if (_heroTarget != null && Vector3.Distance(_heroTarget.transform.position, pos) <= r + 0.5f)
                {
                    _heroTarget.TakeDamage(dmg);
                }
            });
        }

        private void UpdateHitFlash()
        {
            if (_hitFlashTimer <= 0f) return;
            _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - Time.deltaTime);
            float val = _hitFlashTimer > 0f ? 0.65f : 0f;
            foreach (var r in _renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(HitFlashId, val);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
