using Relicfall.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace Relicfall.UI
{
    /// <summary>
    /// Drives the ergonomic mobile/tablet Combat HUD in Unity UI Toolkit:
    /// Virtual touch thumbstick, curved skill/attack/dodge/ult buttons,
    /// Boss multi-phase HP & stagger bars, and live S/SS/SSS Combo display.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CombatUIController : MonoBehaviour
    {
        [SerializeField] private HeroCombatController heroController;
        [SerializeField] private RunDirector runDirector;

        private UIDocument _doc;
        private VisualElement _hpFill;
        private VisualElement _ultFill;
        private VisualElement _bossPanel;
        private VisualElement _bossHpFill;
        private VisualElement _bossStaggerFill;
        private Label _bossNameLabel;
        private Label _actLabel;
        private Label _timerLabel;
        private Label _comboCount;
        private Label _comboRank;
        private Button[] _skillBtns;
        private Button _ultBtn;

        private VisualElement _joyZone;
        private VisualElement _joyKnob;
        private bool _joyDragging;
        private int _joyPointerId = -1;

        private void OnEnable()
        {
            _doc = GetComponent<UIDocument>();
            var root = _doc.rootVisualElement;
            HangarUIController.ApplySafeArea(root.Q<VisualElement>("SafeAreaRoot"));

            _hpFill = root.Q<VisualElement>("HeroHpFill");
            _ultFill = root.Q<VisualElement>("HeroUltFill");
            _bossPanel = root.Q<VisualElement>("BossBarPanel");
            _bossHpFill = root.Q<VisualElement>("BossHpFill");
            _bossStaggerFill = root.Q<VisualElement>("BossStaggerFill");
            _bossNameLabel = root.Q<Label>("BossNameLabel");
            _actLabel = root.Q<Label>("ActStatusLabel");
            _timerLabel = root.Q<Label>("RunTimerLabel");
            _comboCount = root.Q<Label>("ComboCountLabel");
            _comboRank = root.Q<Label>("ComboRankLabel");

            _skillBtns = new[]
            {
                root.Q<Button>("Skill0Btn"),
                root.Q<Button>("Skill1Btn"),
                root.Q<Button>("Skill2Btn")
            };
            _ultBtn = root.Q<Button>("UltBtn");

            root.Q<Button>("AttackBtn")?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerPrimaryAttack());
            root.Q<Button>("DodgeBtn")?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerDodge());
            _skillBtns[0]?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerSkill(0));
            _skillBtns[1]?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerSkill(1));
            _skillBtns[2]?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerSkill(2));
            _ultBtn?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerUltimate());

            BindVirtualThumbstick(root);

            if (runDirector != null)
            {
                runDirector.OnActChanged += (_, label) => { if (_actLabel != null) _actLabel.text = label; };
                runDirector.OnBossSpawned += HandleBossSpawned;
            }
        }

        private void BindVirtualThumbstick(VisualElement root)
        {
            _joyZone = root.Q<VisualElement>("VirtualJoystickZone");
            _joyKnob = root.Q<VisualElement>("VirtualJoystickKnob");
            if (_joyZone == null || _joyKnob == null) return;

            _joyZone.RegisterCallback<PointerDownEvent>(evt =>
            {
                _joyDragging = true;
                _joyPointerId = evt.pointerId;
                _joyZone.CapturePointer(evt.pointerId);
                UpdateThumbstick(evt.localPosition);
            });
            _joyZone.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (_joyDragging && evt.pointerId == _joyPointerId)
                {
                    UpdateThumbstick(evt.localPosition);
                }
            });
            _joyZone.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (evt.pointerId == _joyPointerId) ReleaseThumbstick();
            });
            _joyZone.RegisterCallback<PointerCancelEvent>(_ => ReleaseThumbstick());
        }

        private void UpdateThumbstick(Vector3 localPos)
        {
            float halfW = _joyZone.resolvedStyle.width * 0.5f;
            float halfH = _joyZone.resolvedStyle.height * 0.5f;
            float maxR = Mathf.Max(20f, halfW - 28f);
            Vector2 delta = new Vector2(localPos.x - halfW, localPos.y - halfH);
            Vector2 clamped = Vector2.ClampMagnitude(delta, maxR);

            _joyKnob.style.translate = new Translate(clamped.x, clamped.y);
            // Invert Y because UI Toolkit +Y is down while 3D forward is +Z
            heroController?.SetMoveInput(new Vector2(clamped.x / maxR, -clamped.y / maxR));
        }

        private void ReleaseThumbstick()
        {
            if (_joyPointerId != -1 && _joyZone != null && _joyZone.HasPointerCapture(_joyPointerId))
            {
                _joyZone.ReleasePointer(_joyPointerId);
            }
            _joyDragging = false;
            _joyPointerId = -1;
            if (_joyKnob != null) _joyKnob.style.translate = new Translate(0f, 0f);
            heroController?.SetMoveInput(Vector2.zero);
        }

        private void HandleBossSpawned(ColossusBossController boss)
        {
            if (_bossPanel != null) _bossPanel.style.display = DisplayStyle.Flex;
            if (_bossNameLabel != null) _bossNameLabel.text = $"{boss.DisplayName} • PHASE {boss.CurrentPhase}";
            boss.OnHealthChanged += UpdateBossBar;
            boss.OnPhaseChanged += UpdateBossBar;
            UpdateBossBar(boss);
        }

        private void UpdateBossBar(ColossusBossController boss)
        {
            if (boss == null) return;
            float hpPct = Mathf.Clamp01((float)boss.CurrentHp / Mathf.Max(1, boss.MaxHp)) * 100f;
            if (_bossHpFill != null) _bossHpFill.style.width = Length.Percent(hpPct);
            if (_bossStaggerFill != null) _bossStaggerFill.style.width = Length.Percent(boss.StaggerNormalized * 100f);
            if (_bossNameLabel != null) _bossNameLabel.text = $"{boss.DisplayName} • PHASE {boss.CurrentPhase}";
        }

        private void Update()
        {
            if (heroController == null) return;

            float hpPct = Mathf.Clamp01((float)heroController.CurrentHp / Mathf.Max(1, heroController.MaxHp)) * 100f;
            if (_hpFill != null) _hpFill.style.width = Length.Percent(hpPct);
            if (_ultFill != null) _ultFill.style.width = Length.Percent(heroController.UltimateCharge);
            if (_ultBtn != null) _ultBtn.text = heroController.UltimateCharge >= 100f ? "READY" : $"{Mathf.RoundToInt(heroController.UltimateCharge)}%";

            for (int i = 0; i < 3; i++)
            {
                if (_skillBtns[i] == null) continue;
                float cd = heroController.SkillCooldowns[i];
                _skillBtns[i].text = cd > 0.05f ? $"{cd:F1}s" : $"S{i + 1}";
            }

            if (runDirector != null && _timerLabel != null)
            {
                int sec = Mathf.FloorToInt(runDirector.ElapsedSeconds);
                _timerLabel.text = $"{sec / 60:00}:{sec % 60:00}";
            }

            if (_comboCount != null && _comboRank != null)
            {
                int c = heroController.ComboCount;
                _comboCount.text = c >= 2 ? c.ToString() : string.Empty;
                _comboRank.text = c >= 2 ? $"{GetRank(c)}-RANK COMBO" : string.Empty;
            }
        }

        private static string GetRank(int c) =>
            c >= 45 ? "SSS" : c >= 30 ? "SS" : c >= 20 ? "S" : c >= 12 ? "A" : c >= 6 ? "B" : "C";
    }
}
