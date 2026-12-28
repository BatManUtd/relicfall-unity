using Relicfall.Cameras;
using Relicfall.Data;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Relicfall.Combat
{
    /// <summary>
    /// Auto-starts the Combat scene immediately when pressing Play in Unity Editor
    /// or transitioning from HangarHub, binding Input System (or Legacy Input) keyboard controls.
    /// </summary>
    public sealed class CombatSceneEntry : MonoBehaviour
    {
        [SerializeField] private HeroConfigSO defaultHero;
        [SerializeField] private LevelConfigSO defaultLevel;
        [SerializeField] private HeroCombatController heroController;
        [SerializeField] private RunDirector runDirector;
        [SerializeField] private CombatCameraRig cameraRig;

        private void Start()
        {
            if (heroController != null && defaultHero != null)
            {
                heroController.InitializeHero(defaultHero, 200, 36, 20, 0.05f);
                if (cameraRig != null)
                {
                    cameraRig.SetTargets(heroController.transform);
                    heroController.OnCameraImpulse += cameraRig.AddImpulse;
                }
            }

            if (runDirector != null && defaultLevel != null)
            {
                runDirector.OnBossSpawned += boss =>
                {
                    if (cameraRig != null && heroController != null && boss != null)
                    {
                        cameraRig.SetTargets(heroController.transform, boss.transform);
                    }
                };
                runDirector.BeginExpedition(defaultLevel);
            }
        }

        private void Update()
        {
            if (heroController == null) return;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;

            Vector2 move = Vector2.zero;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
            if (move.sqrMagnitude > 0.01f) heroController.SetMoveInput(move.normalized);
            else if (kb.aKey.wasReleasedThisFrame || kb.dKey.wasReleasedThisFrame || kb.wKey.wasReleasedThisFrame || kb.sKey.wasReleasedThisFrame)
                heroController.SetMoveInput(Vector2.zero);

            if (kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame) heroController.TriggerPrimaryAttack();
            if (kb.leftShiftKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame) heroController.TriggerDodge();
            if (kb.qKey.wasPressedThisFrame || kb.digit1Key.wasPressedThisFrame) heroController.TriggerSkill(0);
            if (kb.eKey.wasPressedThisFrame || kb.digit2Key.wasPressedThisFrame) heroController.TriggerSkill(1);
            if (kb.rKey.wasPressedThisFrame || kb.digit3Key.wasPressedThisFrame) heroController.TriggerSkill(2);
            if (kb.fKey.wasPressedThisFrame || kb.digit4Key.wasPressedThisFrame) heroController.TriggerUltimate();
#else
            Vector2 move = new(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            heroController.SetMoveInput(move.sqrMagnitude > 1f ? move.normalized : move);
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.J)) heroController.TriggerPrimaryAttack();
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.K)) heroController.TriggerDodge();
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.Alpha1)) heroController.TriggerSkill(0);
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Alpha2)) heroController.TriggerSkill(1);
            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Alpha3)) heroController.TriggerSkill(2);
            if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Alpha4)) heroController.TriggerUltimate();
#endif
        }
    }
}
