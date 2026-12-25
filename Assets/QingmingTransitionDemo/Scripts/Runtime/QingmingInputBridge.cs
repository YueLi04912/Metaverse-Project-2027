using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Input abstraction compatible with both the New Input System (activeInputHandler = 1)
    /// and Legacy Input Manager so InvalidOperationException can never occur.
    /// Keybindings aligned with the proposal:
    /// - Tab: Original painting reference window
    /// - E: Enter face-to-face mediation near NPC (Shift+E quick resolve & exit)
    /// - Hold Alt / Toggle C: Free cursor in 3D
    /// - Hold Space: Simulate voice input inside dialogue
    /// - Q / Backspace / Esc: Exit back to 2D scroll
    /// - F12: Full demo reset
    /// </summary>
    public static class QingmingInputBridge
    {
        public static bool IsAnyInputFieldFocused()
        {
            EventSystem es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null)
            {
                return false;
            }

            UnityEngine.UI.InputField inputField = es.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>();
            return inputField != null && inputField.isFocused;
        }

        public static void ClearSelectedUI()
        {
            EventSystem es = EventSystem.current;
            if (es != null)
            {
                es.SetSelectedGameObject(null);
            }
        }

        public static Vector2 GetMoveWASD()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return Vector2.zero;
            }

            float x = 0f;
            float y = 0f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;

            Vector2 dir = new Vector2(x, y);
            return dir.sqrMagnitude > 1f ? dir.normalized : dir;
#elif ENABLE_LEGACY_INPUT_MANAGER
            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            Vector2 dir = new Vector2(x, y);
            return dir.sqrMagnitude > 1f ? dir.normalized : dir;
#else
            return Vector2.zero;
#endif
        }

        public static Vector2 GetMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxis("Mouse X") * 10f, Input.GetAxis("Mouse Y") * 10f);
#else
            return Vector2.zero;
#endif
        }

        public static Vector2 GetMousePosition()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse != null ? mouse.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
#elif ENABLE_LEGACY_INPUT_MANAGER
            Vector3 p = Input.mousePosition;
            return new Vector2(p.x, p.y);
#else
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
#endif
        }

        public static float GetScrollDelta()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return 0f;
            }
            return mouse.scroll.ReadValue().y / 120f;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.mouseScrollDelta.y;
#else
            return 0f;
#endif
        }

        public static bool IsLeftMouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.leftButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(0);
#else
            return false;
#endif
        }

        public static bool IsShiftHeld()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#else
            return false;
#endif
        }

        public static bool WasInteractPressed()
        {
            if (IsAnyInputFieldFocused() || IsShiftHeld())
            {
                return false;
            }
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }

        public static bool WasQuickResolvePressed()
        {
            if (IsAnyInputFieldFocused() || !IsShiftHeld())
            {
                return false;
            }
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }

        public static bool WasReferenceTogglePressed()
        {
            if (IsAnyInputFieldFocused())
            {
                return false;
            }
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.tabKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Tab);
#else
            return false;
#endif
        }

        public static bool IsCursorUnlockHeld()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
#else
            return false;
#endif
        }

        public static bool WasCursorTogglePressed()
        {
            if (IsAnyInputFieldFocused())
            {
                return false;
            }
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.cKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.C);
#else
            return false;
#endif
        }

        public static bool WasExitPressed()
        {
            if (IsAnyInputFieldFocused())
            {
                return false;
            }
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return false;
            }
            return kb.qKey.wasPressedThisFrame
                || kb.backspaceKey.wasPressedThisFrame
                || kb.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Q)
                || Input.GetKeyDown(KeyCode.Backspace)
                || Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }

        public static bool WasEscapeOnlyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }

        public static bool WasResetPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.f12Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F12);
#else
            return false;
#endif
        }

        public static bool IsVoiceSimulateHeld()
        {
            if (IsAnyInputFieldFocused())
            {
                return false;
            }
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.spaceKey.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(KeyCode.Space);
#else
            return false;
#endif
        }

        public static bool WasVoiceSimulateReleased()
        {
            if (IsAnyInputFieldFocused())
            {
                return false;
            }
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.spaceKey.wasReleasedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyUp(KeyCode.Space);
#else
            return false;
#endif
        }

        public static bool WasSubmitPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return false;
            }
            return kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#else
            return false;
#endif
        }

        public static bool HasAnyUserActivityThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame)
            {
                return true;
            }
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
                {
                    return true;
                }
                if (mouse.scroll.ReadValue().sqrMagnitude > 0.01f)
                {
                    return true;
                }
                if (mouse.delta.ReadValue().sqrMagnitude > 2.25f)
                {
                    return true;
                }
            }
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.anyKeyDown
                || Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f
                || Mathf.Abs(Input.GetAxisRaw("Mouse X")) > 0.05f
                || Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0.05f;
#else
            return false;
#endif
        }
    }
}
