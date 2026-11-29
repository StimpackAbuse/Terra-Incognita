using TerraIncognita.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace TerraIncognita.Core
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class PeriodicTerrainCameraController : MonoBehaviour
    {
        [SerializeField] private PeriodicTerrainWorld terrainWorld;
        [SerializeField] private float panSpeed = 35f;
        [SerializeField] private float zoomSpeed = 5f;
        [SerializeField] private float minZoom = 12f;
        [SerializeField] private float maxZoom = 60f;
        [SerializeField] private bool enableEdgeScroll = true;
        [SerializeField] private float edgeMargin = 15f;

        private Camera controlledCamera;

        private void Awake()
        {
            controlledCamera = GetComponent<Camera>();
            if (terrainWorld == null)
                terrainWorld = FindFirstObjectByType<PeriodicTerrainWorld>();
        }

        private void Update()
        {
            HandlePan();
            HandleZoom();
            ClampCameraNorthSouth();
            WrapCameraX();
        }

        private void HandlePan()
        {
            Vector2 input = Vector2.zero;
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.isPressed) input.x -= 1f;
                if (keyboard.rightArrowKey.isPressed) input.x += 1f;
                if (keyboard.downArrowKey.isPressed) input.y -= 1f;
                if (keyboard.upArrowKey.isPressed) input.y += 1f;
            }

            bool pointerOverUi = EventSystem.current != null &&
                                 EventSystem.current.IsPointerOverGameObject();
            if (enableEdgeScroll && !pointerOverUi && Mouse.current != null)
            {
                Vector2 mousePosition = Mouse.current.position.ReadValue();
                if (mousePosition.x >= 0f && mousePosition.x <= Screen.width &&
                    mousePosition.y >= 0f && mousePosition.y <= Screen.height)
                {
                    if (mousePosition.x <= edgeMargin) input.x -= 1f;
                    else if (mousePosition.x >= Screen.width - edgeMargin) input.x += 1f;

                    if (mousePosition.y <= edgeMargin) input.y -= 1f;
                    else if (mousePosition.y >= Screen.height - edgeMargin) input.y += 1f;
                }
            }

            if (input.sqrMagnitude < 0.001f)
                return;

            input.Normalize();
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = transform.right;
            right.y = 0f;
            right.Normalize();

            transform.position +=
                (right * input.x + forward * input.y) * (panSpeed * Time.unscaledDeltaTime);
        }

        private void HandleZoom()
        {
            if (Mouse.current == null || !controlledCamera.orthographic ||
                EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
                return;

            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) < 0.01f)
                return;

            controlledCamera.orthographicSize = Mathf.Clamp(
                controlledCamera.orthographicSize - Mathf.Sign(scroll) *
                zoomSpeed * Time.unscaledDeltaTime * 10f,
                minZoom,
                maxZoom);
        }

        private void WrapCameraX()
        {
            if (terrainWorld == null)
                return;

            Vector3 position = transform.position;
            float halfWidth = terrainWorld.WorldWidth * 0.5f;
            float wrappedX = Mathf.Repeat(position.x + halfWidth, terrainWorld.WorldWidth) - halfWidth;
            if (!Mathf.Approximately(position.x, wrappedX))
            {
                position.x = wrappedX;
                transform.position = position;
            }
        }

        private void ClampCameraNorthSouth()
        {
            if (terrainWorld == null || controlledCamera == null)
                return;

            float halfWorldSpan = terrainWorld.PlanetNorthSouthSpan * 0.5f;
            float correction;
            if (TryGetViewportZBounds(out float minZ, out float maxZ))
            {
                if (maxZ - minZ >= terrainWorld.PlanetNorthSouthSpan)
                {
                    if (!TryGetFocusPosition(out Vector3 focusPosition))
                        return;

                    correction = -focusPosition.z;
                }
                else if (minZ < -halfWorldSpan)
                {
                    correction = -halfWorldSpan - minZ;
                }
                else if (maxZ > halfWorldSpan)
                {
                    correction = halfWorldSpan - maxZ;
                }
                else
                {
                    return;
                }
            }
            else
            {
                if (!TryGetFocusPosition(out Vector3 focusPosition))
                    return;

                correction = Mathf.Clamp(
                    focusPosition.z,
                    -halfWorldSpan,
                    halfWorldSpan) - focusPosition.z;
            }

            transform.position += Vector3.forward * correction;
        }

        private bool TryGetViewportZBounds(out float minZ, out float maxZ)
        {
            minZ = float.PositiveInfinity;
            maxZ = float.NegativeInfinity;
            Plane worldPlane = new Plane(
                Vector3.up,
                new Vector3(0f, terrainWorld.SeaLevel, 0f));

            for (int i = 0; i < 4; i++)
            {
                Ray ray = controlledCamera.ViewportPointToRay(
                    new Vector3(i == 1 || i == 2 ? 1f : 0f, i >= 2 ? 1f : 0f));
                if (!worldPlane.Raycast(ray, out float distance))
                    return false;

                float z = ray.GetPoint(distance).z;
                minZ = Mathf.Min(minZ, z);
                maxZ = Mathf.Max(maxZ, z);
            }

            return true;
        }

        public void MoveFocusToWorldPosition(float worldX, float worldZ)
        {
            if (terrainWorld == null || controlledCamera == null)
                return;

            if (TryGetFocusPosition(out Vector3 focusPosition))
            {
                float halfWidth = terrainWorld.WorldWidth * 0.5f;
                float deltaX = Mathf.Repeat(
                    worldX - focusPosition.x + halfWidth,
                    terrainWorld.WorldWidth) - halfWidth;
                transform.position += new Vector3(
                    deltaX,
                    0f,
                    worldZ - focusPosition.z);
            }
            else
            {
                transform.position = new Vector3(
                    worldX,
                    transform.position.y,
                    worldZ);
            }

            WrapCameraX();
            ClampCameraNorthSouth();
        }

        public bool TryGetFocusPosition(out Vector3 focusPosition)
        {
            focusPosition = default;
            if (controlledCamera == null || terrainWorld == null)
                return false;

            Ray ray = controlledCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            Plane worldPlane = new Plane(
                Vector3.up,
                new Vector3(0f, terrainWorld.SeaLevel, 0f));
            if (!worldPlane.Raycast(ray, out float distance))
                return false;

            focusPosition = ray.GetPoint(distance);
            return true;
        }
    }
}
