// Tiny input layer that works with either the new Input System package or the
// legacy Input Manager, whichever the project's "Active Input Handling" uses.
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EinsteinFrank
{
    public enum K { W, A, S, D, Up, Down, Left, Right, Shift, E, Q, R, Esc, D1, D2, D3, D4 }

    public static class Inp
    {
#if ENABLE_INPUT_SYSTEM
        static Key Map(K k)
        {
            switch (k)
            {
                case K.W: return Key.W; case K.A: return Key.A; case K.S: return Key.S; case K.D: return Key.D;
                case K.Up: return Key.UpArrow; case K.Down: return Key.DownArrow; case K.Left: return Key.LeftArrow; case K.Right: return Key.RightArrow;
                case K.Shift: return Key.LeftShift; case K.E: return Key.E; case K.Q: return Key.Q; case K.R: return Key.R;
                case K.Esc: return Key.Escape;
                case K.D1: return Key.Digit1; case K.D2: return Key.Digit2; case K.D3: return Key.Digit3; default: return Key.Digit4;
            }
        }
        public static bool Held(K k)
        {
            var kb = Keyboard.current; if (kb == null) return false;
            if (k == K.Shift) return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            return kb[Map(k)].isPressed;
        }
        public static bool Down(K k) { var kb = Keyboard.current; return kb != null && kb[Map(k)].wasPressedThisFrame; }
        public static Vector2 MouseDelta => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        public static Vector2 MousePos => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static bool LeftDown => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool LeftHeld => Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool RightDown => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
        static KeyCode Map(K k)
        {
            switch (k)
            {
                case K.W: return KeyCode.W; case K.A: return KeyCode.A; case K.S: return KeyCode.S; case K.D: return KeyCode.D;
                case K.Up: return KeyCode.UpArrow; case K.Down: return KeyCode.DownArrow; case K.Left: return KeyCode.LeftArrow; case K.Right: return KeyCode.RightArrow;
                case K.Shift: return KeyCode.LeftShift; case K.E: return KeyCode.E; case K.Q: return KeyCode.Q; case K.R: return KeyCode.R;
                case K.Esc: return KeyCode.Escape;
                case K.D1: return KeyCode.Alpha1; case K.D2: return KeyCode.Alpha2; case K.D3: return KeyCode.Alpha3; default: return KeyCode.Alpha4;
            }
        }
        public static bool Held(K k) => k == K.Shift ? Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) : Input.GetKey(Map(k));
        public static bool Down(K k) => Input.GetKeyDown(Map(k));
        // The legacy mouse axes are roughly pixels / 10, so scale them to match the new system.
        public static Vector2 MouseDelta => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        public static Vector2 MousePos => Input.mousePosition;
        public static bool LeftDown => Input.GetMouseButtonDown(0);
        public static bool LeftHeld => Input.GetMouseButton(0);
        public static bool RightDown => Input.GetMouseButtonDown(1);
#endif
    }
}
