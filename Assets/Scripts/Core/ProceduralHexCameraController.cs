using TerraIncognita.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TerraIncognita.Core
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ProceduralHexCameraController : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float panSpeed = 24f;
        [SerializeField, Min(0.1f)] private float zoomSpeed = 8f;
        [SerializeField, Min(1f)] private float minimumZoom = 8f;
        [SerializeField, Min(1f)] private float maximumZoom = 100f;
        [SerializeField] private ProceduralHexWorld world;

        private Camera controlledCamera;

        public float MaximumZoom => maximumZoom;

        private void Awake()
        {
            controlledCamera = GetComponent<Camera>();
            if (controlledCamera == null)
            {
                Debug.LogError(
                    "[ProceduralHexCameraController] A Camera component is required.",
                    this);
                enabled = false;
                return;
            }

            if (world == null)
                world = FindFirstObjectByType<ProceduralHexWorld>();
        }

        private void Update()
        {
            if (controlledCamera == null)
                return;

            HandlePan();
            HandleZoom();
        }

        private void LateUpdate()
        {
            if (world == null)
                return;

            float width = world.WorldWidth;
            Vector3 position = transform.position;
            float wrappedX = Mathf.Repeat(position.x + width * 0.5f, width) - width * 0.5f;
            if (!Mathf.Approximately(position.x, wrappedX))
            {
                position.x = wrappedX;
                transform.position = position;
            }
        }

        private void HandlePan()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            Vector2 input = Vector2.zero;
            if (keyboard.leftArrowKey.isPressed) input.x -= 1f;
            if (keyboard.rightArrowKey.isPressed) input.x += 1f;
            if (keyboard.downArrowKey.isPressed) input.y -= 1f;
            if (keyboard.upArrowKey.isPressed) input.y += 1f;
            if (input.sqrMagnitude < 0.001f)
                return;

            input.Normalize();
            Vector3 translation = transform.right * input.x + transform.up * input.y;
            translation.y = 0f;
            translation.Normalize();
            transform.position += translation * (panSpeed * Time.unscaledDeltaTime);
        }

        private void HandleZoom()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !controlledCamera.orthographic)
                return;

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) < 0.01f)
                return;

            controlledCamera.orthographicSize = Mathf.Clamp(
                controlledCamera.orthographicSize -
                Mathf.Sign(scroll) * zoomSpeed * Time.unscaledDeltaTime * 10f,
                minimumZoom,
                maximumZoom);
        }
    }
}
