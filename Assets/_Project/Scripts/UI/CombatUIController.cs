using Relicfall.Combat;
using Relicfall.Core;
using Relicfall.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Relicfall.UI
{
    /// <summary>
    /// Full live Combat HUD Controller:
    /// - Ergonomic multi-touch virtual thumbstick & action arc
    /// - Boss multi-phase HP & Stagger bar + S/SS/SSS Combo display
    /// - Floating Damage/CRIT popups, Relic Surge Augment Picker, Downed Revive Prompt,
    ///   Pause Menu, and Victory/Extraction Summary with Return to Hangar.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CombatUIController : MonoBehaviour
    {
        [SerializeField] private HeroCombatController heroController;
        [SerializeField] private RunDirector runDirector;

        private UIDocument _doc;
        private VisualElement _root;
        private VisualElement _hpFill;
        private VisualElement _ultFill;
        private VisualElement _bossPanel;
        private VisualElement _bossHpFill;
        private VisualElement _bossStaggerFill;
        private VisualElement _modalOverlay;
        private Label _bossNameLabel;
        private Label _actLabel;
        private Label _timerLabel;
        private Label _comboCount;
        private Label _comboRank;
        private Label _bannerLabel;
        private Button[] _skillBtns;
        private Button _ultBtn;

        private VisualElement _joyZone;
        private VisualElement _joyKnob;
        private bool _joyDragging;
        private int _joyPointerId = -1;
        private float _bannerTimer;

        private void OnEnable()
        {
            _doc = GetComponent<UIDocument>();
            _root = _doc.rootVisualElement;
            HangarUIController.ApplySafeArea(_root.Q<VisualElement>("SafeAreaRoot"));

            _hpFill = _root.Q<VisualElement>("HeroHpFill");
            _ultFill = _root.Q<VisualElement>("HeroUltFill");
            _bossPanel = _root.Q<VisualElement>("BossBarPanel");
            _bossHpFill = _root.Q<VisualElement>("BossHpFill");
            _bossStaggerFill = _root.Q<VisualElement>("BossStaggerFill");
            _bossNameLabel = _root.Q<Label>("BossNameLabel");
            _actLabel = _root.Q<Label>("ActStatusLabel");
            _timerLabel = _root.Q<Label>("RunTimerLabel");
            _comboCount = _root.Q<Label>("ComboCountLabel");
            _comboRank = _root.Q<Label>("ComboRankLabel");

            _skillBtns = new[]
            {
                _root.Q<Button>("Skill0Btn"),
                _root.Q<Button>("Skill1Btn"),
                _root.Q<Button>("Skill2Btn")
            };
            _ultBtn = _root.Q<Button>("UltBtn");

            _root.Q<Button>("AttackBtn")?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerPrimaryAttack());
            _root.Q<Button>("DodgeBtn")?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerDodge());
            _skillBtns[0]?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerSkill(0));
            _skillBtns[1]?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerSkill(1));
            _skillBtns[2]?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerSkill(2));
            _ultBtn?.RegisterCallback<PointerDownEvent>(_ => heroController?.TriggerUltimate());
            _root.Q<Button>("PauseBtn")?.RegisterCallback<ClickEvent>(_ => TogglePauseModal());

            // Center Status Banner
            _bannerLabel = new Label();
            _bannerLabel.style.position = Position.Absolute;
            _bannerLabel.style.top = Length.Percent(20);
            _bannerLabel.style.alignSelf = Align.Center;
            _bannerLabel.style.fontSize = 22;
            _bannerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bannerLabel.style.color = new Color(1f, 0.88f, 0.62f);
            _bannerLabel.style.backgroundColor = new Color(0.05f, 0.07f, 0.11f, 0.82f);
            _bannerLabel.style.paddingLeft = 24;
            _bannerLabel.style.paddingRight = 24;
            _bannerLabel.style.paddingTop = 8;
            _bannerLabel.style.paddingBottom = 8;
            _bannerLabel.style.display = DisplayStyle.None;
            _bannerLabel.pickingMode = PickingMode.Ignore;
            _root.Add(_bannerLabel);

            BindVirtualThumbstick(_root);

            if (heroController != null)
            {
                heroController.OnFloatingNumber += SpawnFloatingNumber;
                heroController.OnStatusCallout += text => ShowBanner(text, 1.8f);
                heroController.OnHeroDowned += ShowReviveModal;
            }

            if (runDirector != null)
            {
                runDirector.OnActChanged += (_, label) =>
                {
                    if (_actLabel != null) _actLabel.text = label;
                    ShowBanner(label, 2.4f);
                };
                runDirector.OnBossSpawned += HandleBossSpawned;
                runDirector.OnRequestAugmentChoice += ShowAugmentModal;
                runDirector.OnRunCompleted += ShowExtractionModal;
            }
        }

        private void ShowBanner(string text, float duration)
        {
            if (_bannerLabel == null) return;
            _bannerLabel.text = text;
            _bannerLabel.style.display = DisplayStyle.Flex;
            _bannerTimer = duration;
        }

        private void SpawnFloatingNumber(Vector3 worldPos, int value, bool isCrit, bool isHeal)
        {
            if (_root == null || Camera.main == null) return;
            Vector3 sp = Camera.main.WorldToScreenPoint(worldPos);
            if (sp.z < 0f) return;

            var lbl = new Label(isHeal ? $"+{value}" : (isCrit ? $"CRIT {value}" : value.ToString()));
            lbl.style.position = Position.Absolute;
            lbl.style.left = sp.x;
            lbl.style.top = Screen.height - sp.y;
            lbl.style.fontSize = isCrit ? 24 : 18;
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.color = isHeal ? new Color(0.25f, 0.95f, 0.66f) : (isCrit ? new Color(1f, 0.72f, 0.18f) : Color.white);
            lbl.pickingMode = PickingMode.Ignore;
            _root.Add(lbl);
            lbl.schedule.Execute(() => lbl.RemoveFromHierarchy()).StartingIn(750);
        }

        private void ShowAugmentModal(AugmentConfigSO[] choices)
        {
            ClearModal();
            var box = CreateModalBox("RELIC SURGE // CHOOSE AN AUGMENT", "Act I cleared — select your combat boost before the Warden Ambush");
            foreach (var aug in choices)
            {
                if (aug == null) continue;
                var btn = new Button(() =>
                {
                    ClearModal();
                    runDirector?.ConfirmAugmentChoice(aug);
                })
                {
                    text = $"{aug.displayName} ({aug.rarity})\n{aug.description}"
                };
                btn.AddToClassList("class-btn");
                btn.AddToClassList("class-btn--active");
                btn.style.height = 56;
                box.Add(btn);
            }
        }

        private void ShowReviveModal()
        {
            ClearModal();
            int cores = GameBootstrap.Instance?.SaveService?.Data?.reviveCores ?? 0;
            var box = CreateModalBox("DRIFTER DOWNED", $"Use a Revive Core ({cores} owned) for 100% HP & Full Ultimate Overdrive.");
            if (cores > 0)
            {
                var revBtn = new Button(() =>
                {
                    if (GameBootstrap.Instance.SaveService.TryConsumeReviveCore())
                    {
                        ClearModal();
                        heroController?.ResurrectWithReviveCore();
                    }
                }) { text = $"REVIVE NOW ({cores} CORES)" };
                revBtn.AddToClassList("deploy-btn");
                box.Add(revBtn);
            }
            var extBtn = new Button(() =>
            {
                ClearModal();
                runDirector?.CompleteForfeit();
            }) { text = "EXTRACT TO HANGAR" };
            extBtn.AddToClassList("class-btn");
            box.Add(extBtn);
        }

        private void TogglePauseModal()
        {
            if (_modalOverlay != null)
            {
                Time.timeScale = 1f;
                ClearModal();
                return;
            }
            Time.timeScale = 0f;
            var box = CreateModalBox("EXPEDITION PAUSED", "Offline local pause — resume anytime.");
            var resumeBtn = new Button(() =>
            {
                Time.timeScale = 1f;
                ClearModal();
            }) { text = "RESUME COMBAT" };
            resumeBtn.AddToClassList("deploy-btn");
            var hangarBtn = new Button(() =>
            {
                Time.timeScale = 1f;
                GameBootstrap.Instance?.BiomeLoader?.LoadSceneOffline("HangarHub");
            }) { text = "RETURN TO HANGAR" };
            hangarBtn.AddToClassList("class-btn");
            box.Add(resumeBtn);
            box.Add(hangarBtn);
        }

        private void ShowExtractionModal(bool victory, int stars, int shards, int tokens)
        {
            ClearModal();
            string starStr = victory ? new string('★', stars) : "";
            var box = CreateModalBox(
                victory ? $"EXTRACTION COMPLETE {starStr}" : "SIGNAL LOST",
                $"Shards Earned: +{shards}   •   Relic Tokens: +{tokens}"
            );
            var backBtn = new Button(() =>
            {
                Time.timeScale = 1f;
                GameBootstrap.Instance?.BiomeLoader?.LoadSceneOffline("HangarHub");
            }) { text = "RETURN TO HANGAR" };
            backBtn.AddToClassList("deploy-btn");
            box.Add(backBtn);
        }

        private VisualElement CreateModalBox(string title, string subtitle)
        {
            _modalOverlay = new VisualElement();
            _modalOverlay.style.position = Position.Absolute;
            _modalOverlay.style.left = 0;
            _modalOverlay.style.right = 0;
            _modalOverlay.style.top = 0;
            _modalOverlay.style.bottom = 0;
            _modalOverlay.style.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 0.78f);
            _modalOverlay.style.justifyContent = Justify.Center;
            _modalOverlay.style.alignItems = Align.Center;

            var card = new VisualElement();
            card.AddToClassList("glass-panel");
            card.style.width = 480;
            card.style.paddingLeft = 24;
            card.style.paddingRight = 24;
            card.style.paddingTop = 20;
            card.style.paddingBottom = 20;

            var h = new Label(title);
            h.style.fontSize = 22;
            h.style.unityFontStyleAndWeight = FontStyle.Bold;
            h.style.color = new Color(0.95f, 0.72f, 0.32f);
            h.style.marginBottom = 6;
            card.Add(h);

            var p = new Label(subtitle);
            p.style.fontSize = 13;
            p.style.color = new Color(0.75f, 0.80f, 0.88f);
            p.style.marginBottom = 14;
            card.Add(p);

            _modalOverlay.Add(card);
            _root.Add(_modalOverlay);
            return card;
        }

        private void ClearModal()
        {
            if (_modalOverlay != null)
            {
                _modalOverlay.RemoveFromHierarchy();
                _modalOverlay = null;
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
                if (_joyDragging && evt.pointerId == _joyPointerId) UpdateThumbstick(evt.localPosition);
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
            Vector2 delta = new(localPos.x - halfW, localPos.y - halfH);
            Vector2 clamped = Vector2.ClampMagnitude(delta, maxR);
            _joyKnob.style.translate = new Translate(clamped.x, clamped.y);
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
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f && _bannerLabel != null) _bannerLabel.style.display = DisplayStyle.None;
            }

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
