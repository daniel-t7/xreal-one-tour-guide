#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

namespace GlassGuide
{
    /// <summary>
    /// Editor-only head-look fallback so the HUD and info panel can be tested without XR.
    /// Hold the right mouse button to look, or use A/D to turn.
    /// </summary>
    public sealed class EditorHeadLook : MonoBehaviour
    {
        private float _yaw;
        private float _pitch;

        private void Start()
        {
            Vector3 euler = transform.eulerAngles;
            _yaw = euler.y;
            _pitch = euler.x;
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * 0.18f;
                _pitch -= delta.y * 0.18f;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed)
                {
                    _yaw -= 60f * Time.deltaTime;
                }

                if (keyboard.dKey.isPressed)
                {
                    _yaw += 60f * Time.deltaTime;
                }
            }

            _pitch = Mathf.Clamp(_pitch, -60f, 60f);
            transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }
    }
}
#endif
