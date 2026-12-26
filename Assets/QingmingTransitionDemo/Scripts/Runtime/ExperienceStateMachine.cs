using System;
using System.Collections.Generic;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Explicit 7-state machine specified in PROJECT_CONTEXT.md v1.1.
    /// Strictly enforces UI raycast locking on entering 3D and complete 3D isolation
    /// (player input, CharacterController, world/NPC scripts, close-range 3D AudioSources)
    /// while in 2D states (IdleScroll / Colophon).
    /// </summary>
    public enum ExperienceState
    {
        IdleScroll,
        TransitionTo3D,
        Explore3D,
        Dialogue,
        TransitionTo2DAndSwap,
        Colophon,
        Reset
    }

    public class ExperienceStateMachine : MonoBehaviour
    {
        [Header("状态隔离核心引用")]
        [SerializeField] private UnityEngine.UI.GraphicRaycaster scrollCanvasRaycaster;
        [SerializeField] private SimpleFirstPersonController playerController;
        [SerializeField] private CharacterController playerCharacterController;
        [SerializeField] private QingmingWorldAnimator worldAnimator;
        [SerializeField] private AudioCrossfadeController audioController;
        [SerializeField] private List<MonoBehaviour> npcScripts = new List<MonoBehaviour>();

        private ExperienceState currentState = ExperienceState.IdleScroll;
        private bool initialized;

        public ExperienceState CurrentState => currentState;
        public event Action<ExperienceState, ExperienceState> StateChanged;

        public void Initialize(ExperienceState initialState)
        {
            ExperienceState previous = currentState;
            currentState = initialState;
            initialized = true;
            ApplyEnterHooks(initialState);
            StateChanged?.Invoke(previous, initialState);
        }

        public void TransitionTo(ExperienceState nextState)
        {
            if (initialized && currentState == nextState)
            {
                return;
            }

            ExperienceState previous = currentState;
            if (initialized)
            {
                ApplyExitHooks(previous);
            }

            currentState = nextState;
            initialized = true;
            ApplyEnterHooks(nextState);
            StateChanged?.Invoke(previous, nextState);
        }

        private void ApplyExitHooks(ExperienceState exitingState)
        {
            if (exitingState == ExperienceState.Explore3D)
            {
                if (playerController != null)
                {
                    playerController.SetControlEnabled(false);
                }
                if (playerCharacterController != null)
                {
                    playerCharacterController.enabled = false;
                }
            }
        }

        private void ApplyEnterHooks(ExperienceState enteringState)
        {
            switch (enteringState)
            {
                case ExperienceState.IdleScroll:
                case ExperienceState.Colophon:
                    SetScrollRaycasterEnabled(true);
                    Set3DIsolated(isolated: true);
                    break;

                case ExperienceState.TransitionTo3D:
                    // Immediately lock 2D UI raycasts so 【入画】 cannot be double-clicked.
                    SetScrollRaycasterEnabled(false);
                    SetWorldScriptsEnabled(true);
                    if (audioController != null)
                    {
                        audioController.Set3DSpatialSourcesEnabled(true);
                    }
                    if (playerController != null)
                    {
                        playerController.enabled = true;
                        playerController.SetControlEnabled(false);
                    }
                    if (playerCharacterController != null)
                    {
                        playerCharacterController.enabled = false;
                    }
                    break;

                case ExperienceState.Explore3D:
                    SetScrollRaycasterEnabled(false);
                    SetWorldScriptsEnabled(true);
                    if (audioController != null)
                    {
                        audioController.Set3DSpatialSourcesEnabled(true);
                    }
                    if (playerCharacterController != null)
                    {
                        playerCharacterController.enabled = true;
                    }
                    if (playerController != null)
                    {
                        playerController.enabled = true;
                        playerController.SetControlEnabled(true);
                        playerController.SetCursorLocked(true);
                    }
                    break;

                case ExperienceState.Dialogue:
                    SetScrollRaycasterEnabled(false);
                    SetWorldScriptsEnabled(true);
                    if (audioController != null)
                    {
                        audioController.Set3DSpatialSourcesEnabled(true);
                    }
                    if (playerCharacterController != null)
                    {
                        playerCharacterController.enabled = false;
                    }
                    if (playerController != null)
                    {
                        playerController.enabled = true;
                        playerController.SetControlEnabled(false);
                        playerController.SetCursorLocked(false);
                    }
                    break;

                case ExperienceState.TransitionTo2DAndSwap:
                    SetScrollRaycasterEnabled(false);
                    if (playerController != null)
                    {
                        playerController.SetControlEnabled(false);
                        playerController.SetCursorLocked(false);
                    }
                    if (playerCharacterController != null)
                    {
                        playerCharacterController.enabled = false;
                    }
                    break;

                case ExperienceState.Reset:
                    SetScrollRaycasterEnabled(false);
                    Set3DIsolated(isolated: true);
                    if (audioController != null)
                    {
                        audioController.StopAllAudio();
                    }
                    break;
            }
        }

        private void SetScrollRaycasterEnabled(bool enabledState)
        {
            if (scrollCanvasRaycaster != null)
            {
                scrollCanvasRaycaster.enabled = enabledState;
            }
        }

        private void Set3DIsolated(bool isolated)
        {
            bool active3D = !isolated;
            if (playerController != null)
            {
                playerController.SetControlEnabled(false);
                playerController.SetCursorLocked(false);
                playerController.enabled = active3D;
            }
            if (playerCharacterController != null)
            {
                playerCharacterController.enabled = active3D;
            }
            SetWorldScriptsEnabled(active3D);
            if (audioController != null)
            {
                audioController.Set3DSpatialSourcesEnabled(active3D);
            }
        }

        private void SetWorldScriptsEnabled(bool enabledState)
        {
            if (worldAnimator != null)
            {
                worldAnimator.enabled = enabledState;
            }
            if (npcScripts == null)
            {
                return;
            }
            for (int i = 0; i < npcScripts.Count; i++)
            {
                if (npcScripts[i] != null)
                {
                    npcScripts[i].enabled = enabledState;
                }
            }
        }
    }
}
