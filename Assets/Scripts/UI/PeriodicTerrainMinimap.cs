using System.Collections;
using TerraIncognita.Core;
using TerraIncognita.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TerraIncognita.UI
{
    [DisallowMultipleComponent]
    public sealed class PeriodicTerrainMinimap : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IDragHandler
    {
        private const int TextureWidth = 160;
        private const int TextureHeight = 90;
        private const int SamplesPerFrame = 128;
        private const int WrappedViewportCopies = 3;
        private const float ViewportLineThickness = 2f;
        private const float MapAspectRatio = 16f / 9f;

        [SerializeField] private PeriodicTerrainWorld terrainWorld;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private int mapHeight = 135;

        private PeriodicTerrainCameraController cameraController;
        private RawImage mapImage;
        private RectTransform mapRect;
        private Texture2D mapTexture;
        private float[] heightSamples;
        private bool[] oceanSamples;
        private Image[] viewportLines;
        private bool isDraggingMap;

        private IEnumerator Start()
        {
            if (terrainWorld == null)
                terrainWorld = FindFirstObjectByType<PeriodicTerrainWorld>();
            if (mainCamera == null)
                mainCamera = Camera.main;
            if (mainCamera != null)
                cameraController =
                    mainCamera.GetComponent<PeriodicTerrainCameraController>();

            if (terrainWorld == null || mainCamera == null || cameraController == null)
            {
                Debug.LogError(
                    "[PeriodicTerrainMinimap] The terrain world, main camera, and camera controller are required.",
                    this);
                enabled = false;
                yield break;
            }

            CreateInterface();
            yield return CacheMapSamples();
            UpdateMapTexture();
        }

        private void Update()
        {
            UpdateCameraViewport();
        }

        private void OnDestroy()
        {
            if (mapTexture != null)
                Destroy(mapTexture);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left ||
                mapRect == null ||
                !RectTransformUtility.RectangleContainsScreenPoint(
                    mapRect,
                    eventData.position,
                    eventData.pressEventCamera))
            {
                return;
            }

            isDraggingMap = true;
            MoveCameraToPointer(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                isDraggingMap = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (isDraggingMap)
                MoveCameraToPointer(eventData);
        }

        private void CreateInterface()
        {
            float mapWidth = mapHeight * MapAspectRatio;
            RectTransform panel = CreateRectTransform(
                "Terrain Minimap Panel",
                transform,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-16f, 16f),
                new Vector2(mapWidth + 32f, mapHeight + 48f));
            Image panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.color = new Color(0.035f, 0.05f, 0.065f, 0.94f);
            panelImage.raycastTarget = true;

            Text title = CreateText(
                "Minimap Title",
                panel,
                "WORLD MINIMAP",
                11,
                TextAnchor.MiddleCenter);
            SetAnchoredRect(
                title.rectTransform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -10f),
                new Vector2(mapWidth, 18f));

            mapRect = CreateRectTransform(
                "World Minimap",
                panel,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -24f),
                new Vector2(mapWidth, mapHeight));
            mapImage = mapRect.gameObject.AddComponent<RawImage>();
            mapImage.color = Color.white;
            mapImage.raycastTarget = true;
            mapRect.gameObject.AddComponent<RectMask2D>();

            viewportLines = new Image[WrappedViewportCopies * 4];
            for (int i = 0; i < viewportLines.Length; i++)
            {
                GameObject lineObject = new GameObject(
                    $"Camera Viewport Edge {i}",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                lineObject.layer = gameObject.layer;
                lineObject.transform.SetParent(mapRect, false);
                Image line = lineObject.GetComponent<Image>();
                RectTransform lineRect = line.rectTransform;
                lineRect.anchorMin = new Vector2(0.5f, 0.5f);
                lineRect.anchorMax = new Vector2(0.5f, 0.5f);
                lineRect.pivot = new Vector2(0.5f, 0.5f);
                line.color = new Color(1f, 0.95f, 0.58f, 0.95f);
                line.raycastTarget = false;
                viewportLines[i] = line;
            }
        }

        private IEnumerator CacheMapSamples()
        {
            int sampleCount = TextureWidth * TextureHeight;
            heightSamples = new float[sampleCount];
            oceanSamples = new bool[sampleCount];

            mapTexture = new Texture2D(
                TextureWidth,
                TextureHeight,
                TextureFormat.RGBA32,
                false);
            mapTexture.name = "Periodic Terrain Minimap";
            mapTexture.filterMode = FilterMode.Bilinear;
            mapTexture.wrapMode = TextureWrapMode.Clamp;
            mapImage.texture = mapTexture;

            float mapWorldHeight = terrainWorld.WorldWidth / MapAspectRatio;
            float halfWidth = terrainWorld.WorldWidth * 0.5f;
            float halfHeight = mapWorldHeight * 0.5f;
            int samplesSinceYield = 0;
            for (int y = 0; y < TextureHeight; y++)
            {
                float worldZ = -halfHeight + (y + 0.5f) *
                    mapWorldHeight / TextureHeight;
                for (int x = 0; x < TextureWidth; x++)
                {
                    float worldX = -halfWidth + (x + 0.5f) *
                        terrainWorld.WorldWidth / TextureWidth;
                    int index = y * TextureWidth + x;
                    heightSamples[index] = terrainWorld.GetHeight(worldX, worldZ);
                    oceanSamples[index] = terrainWorld.IsOcean(worldX, worldZ);

                    samplesSinceYield++;
                    if (samplesSinceYield >= SamplesPerFrame)
                    {
                        samplesSinceYield = 0;
                        yield return null;
                    }
                }
            }
        }

        private void UpdateMapTexture()
        {
            if (mapTexture == null || heightSamples == null)
                return;

            Color[] pixels = new Color[heightSamples.Length];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = GetMapColor(i);
            mapTexture.SetPixels(pixels);
            mapTexture.Apply(false, false);
        }

        private Color GetMapColor(int index)
        {
            float height = heightSamples[index];
            float seaLevel = terrainWorld.SeaLevel;
            if (oceanSamples[index])
            {
                float depth = Mathf.Clamp01((seaLevel - height) / 18f);
                return Color.Lerp(
                    new Color(0.09f, 0.34f, 0.46f),
                    new Color(0.04f, 0.18f, 0.32f),
                    depth);
            }

            float elevation = Mathf.Clamp01((height - seaLevel) / 18f);
            if (elevation < 0.18f)
            {
                return Color.Lerp(
                    new Color(0.74f, 0.66f, 0.46f),
                    new Color(0.35f, 0.53f, 0.25f),
                    elevation / 0.18f);
            }

            Color land = new Color(0.35f, 0.53f, 0.25f);
            Color rock = new Color(0.48f, 0.46f, 0.44f);
            Color snow = new Color(0.85f, 0.88f, 0.9f);
            Color mountain = Color.Lerp(rock, snow, Mathf.Clamp01((elevation - 0.65f) * 2.8f));
            return Color.Lerp(land, mountain, Mathf.Clamp01((elevation - 0.35f) * 1.5f));
        }

        private void MoveCameraToPointer(PointerEventData eventData)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    mapRect,
                    eventData.position,
                    eventData.pressEventCamera,
                    out Vector2 localPosition))
            {
                return;
            }

            Rect rect = mapRect.rect;
            float normalizedX = Mathf.Clamp01((localPosition.x - rect.xMin) / rect.width);
            float normalizedZ = Mathf.Clamp01((localPosition.y - rect.yMin) / rect.height);
            float worldX = (normalizedX - 0.5f) * terrainWorld.WorldWidth;
            float worldZ = (normalizedZ - 0.5f) *
                           (terrainWorld.WorldWidth / MapAspectRatio);
            cameraController.MoveFocusToWorldPosition(worldX, worldZ);
        }

        private void UpdateCameraViewport()
        {
            if (viewportLines == null ||
                !cameraController.TryGetFocusPosition(out Vector3 focus))
            {
                return;
            }

            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            Plane worldPlane = new Plane(
                Vector3.up,
                new Vector3(0f, terrainWorld.SeaLevel, 0f));
            for (int i = 0; i < 4; i++)
            {
                Ray ray = mainCamera.ViewportPointToRay(
                    new Vector3(i == 1 || i == 2 ? 1f : 0f, i >= 2 ? 1f : 0f));
                if (!worldPlane.Raycast(ray, out float distance))
                {
                    SetViewportLinesActive(false);
                    return;
                }

                Vector3 point = ray.GetPoint(distance);
                float deltaX = Mathf.Repeat(
                    point.x - focus.x + terrainWorld.WorldWidth * 0.5f,
                    terrainWorld.WorldWidth) - terrainWorld.WorldWidth * 0.5f;
                point.x = focus.x + deltaX;
                min = Vector2.Min(min, new Vector2(point.x, point.z));
                max = Vector2.Max(max, new Vector2(point.x, point.z));
            }

            for (int copy = 0; copy < WrappedViewportCopies; copy++)
            {
                float offset = (copy - 1) * terrainWorld.WorldWidth;
                Vector2 bottomLeft = WorldToMap(min.x + offset, min.y);
                Vector2 bottomRight = WorldToMap(max.x + offset, min.y);
                Vector2 topRight = WorldToMap(max.x + offset, max.y);
                Vector2 topLeft = WorldToMap(min.x + offset, max.y);
                int lineStart = copy * 4;
                SetViewportLine(lineStart, bottomLeft, bottomRight);
                SetViewportLine(lineStart + 1, bottomRight, topRight);
                SetViewportLine(lineStart + 2, topRight, topLeft);
                SetViewportLine(lineStart + 3, topLeft, bottomLeft);
            }

            SetViewportLinesActive(true);
        }

        private Vector2 WorldToMap(float worldX, float worldZ)
        {
            float mapWorldHeight = terrainWorld.WorldWidth / MapAspectRatio;
            return new Vector2(
                (worldX + terrainWorld.WorldWidth * 0.5f) / terrainWorld.WorldWidth,
                (worldZ + mapWorldHeight * 0.5f) / mapWorldHeight);
        }

        private void SetViewportLine(int index, Vector2 start, Vector2 end)
        {
            Vector2 size = mapRect.rect.size;
            Vector2 startLocal = new Vector2(
                (start.x - 0.5f) * size.x,
                (start.y - 0.5f) * size.y);
            Vector2 endLocal = new Vector2(
                (end.x - 0.5f) * size.x,
                (end.y - 0.5f) * size.y);
            Vector2 delta = endLocal - startLocal;
            RectTransform line = viewportLines[index].rectTransform;
            line.anchoredPosition = (startLocal + endLocal) * 0.5f;
            line.sizeDelta = new Vector2(delta.magnitude, ViewportLineThickness);
            line.localRotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        private void SetViewportLinesActive(bool active)
        {
            for (int i = 0; i < viewportLines.Length; i++)
                viewportLines[i].gameObject.SetActive(active);
        }

        private RectTransform CreateRectTransform(
            string objectName,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            GameObject child = new GameObject(objectName, typeof(RectTransform));
            child.layer = gameObject.layer;
            child.transform.SetParent(parent, false);
            RectTransform rect = child.GetComponent<RectTransform>();
            SetAnchoredRect(
                rect,
                anchorMin,
                anchorMax,
                pivot,
                anchoredPosition,
                size);
            return rect;
        }

        private static void SetAnchoredRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        private Text CreateText(
            string objectName,
            Transform parent,
            string value,
            int fontSize,
            TextAnchor alignment)
        {
            GameObject textObject = new GameObject(
                objectName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text));
            textObject.layer = gameObject.layer;
            textObject.transform.SetParent(parent, false);
            Text text = textObject.GetComponent<Text>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = new Color(0.9f, 0.93f, 0.95f, 1f);
            text.raycastTarget = false;
            return text;
        }
    }
}
