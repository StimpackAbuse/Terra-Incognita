using UnityEngine;

namespace TerraIncognita.World
{
    [DefaultExecutionOrder(200)]
    [DisallowMultipleComponent]
    public sealed class PeriodicHexWorldObject : MonoBehaviour
    {
        [SerializeField] private ProceduralHexWorld world;
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform logicalTransform;
        [SerializeField] private Transform wrappedTransform;
        private float appliedWrapOffset;

        public void Configure(
            ProceduralHexWorld owningWorld,
            Camera camera,
            Transform logicalPosition,
            Transform wrappedPosition)
        {
            world = owningWorld;
            targetCamera = camera;
            logicalTransform = logicalPosition;
            wrappedTransform = wrappedPosition;
            appliedWrapOffset = 0f;
        }

        private void LateUpdate()
        {
            if (world == null)
                world = FindFirstObjectByType<ProceduralHexWorld>();
            if (targetCamera == null)
                targetCamera = Camera.main;
            if (world == null || targetCamera == null)
                return;

            Transform source = logicalTransform != null ? logicalTransform : transform;
            Transform target = wrappedTransform != null ? wrappedTransform : transform;
            Vector3 position = world.GetNearestWrappedPosition(
                targetCamera.transform.position,
                source.position);
            if (target == source)
            {
                target.position = position;
                return;
            }

            float wrapOffset = position.x - source.position.x;
            target.position += Vector3.right * (wrapOffset - appliedWrapOffset);
            appliedWrapOffset = wrapOffset;
        }
    }
}
