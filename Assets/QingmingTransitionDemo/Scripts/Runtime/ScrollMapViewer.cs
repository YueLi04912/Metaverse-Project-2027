using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Handles left-drag panning, smooth cursor-anchored wheel zooming, multi-slice high-res scroll stitching,
    /// viewport resize re-clamping, and hotspot marker counter-scale synchronization.
    /// </summary>
    public class ScrollMapViewer : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IPointerClickHandler
    {
        private const float MaxFrameDt = 1f / 30f;

        [Header("视口与内容节点")]
        [SerializeField] private RectTransform viewportRect;
        [SerializeField] private RectTransform contentRect;
        [SerializeField] private UnityEngine.UI.Image scrollMapImage;
        [SerializeField] private RectTransform slicesContainer;

        [Header("缩放与阻尼参数")]
        [SerializeField] private float minZoom = 1.0f;
        [SerializeField] private float maxZoom = 3.5f;
        [SerializeField] private float zoomStep = 0.28f;
        [SerializeField] private float zoomSmoothSpeed = 12f;

        private bool interactionEnabled = true;
        private bool isDragging;
        private Vector2 dragLastLocalPos;
        private float currentScale = 1.0f;
        private float targetScale = 1.0f;
        private Vector2 targetAnchoredPos;
        private Vector2 lastZoomFocusViewportLocal;
        private bool hasPendingZoomFocus;
        private IReadOnlyList<ScrollHotspotItem> linkedHotspots;
        private readonly List<UnityEngine.UI.Image> runtimeSliceImages = new List<UnityEngine.UI.Image>();

        public event Action BackgroundClicked;

        public float CurrentScale => currentScale;
        public Vector2 CurrentAnchoredPosition => contentRect != null ? contentRect.anchoredPosition : Vector2.zero;
        public float EffectiveMinZoom => ComputeMinZoomToCover();

        private void Awake()
        {
            if (viewportRect == null)
            {
                viewportRect = transform as RectTransform;
            }
            ResetViewImmediate();
        }

        private void Update()
        {
            if (!interactionEnabled || contentRect == null)
            {
                return;
            }

            if (hasPendingZoomFocus || Mathf.Abs(currentScale - targetScale) > 0.0005f)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, MaxFrameDt);
                float lerpFactor = 1f - Mathf.Exp(-zoomSmoothSpeed * dt);
                float nextScale = Mathf.Lerp(currentScale, targetScale, lerpFactor);
                if (Mathf.Abs(nextScale - targetScale) < 0.0008f)
                {
                    nextScale = targetScale;
                    hasPendingZoomFocus = false;
                }

                Vector2 contentLocalAtCursor = (lastZoomFocusViewportLocal - contentRect.anchoredPosition) / Mathf.Max(currentScale, 0.001f);
                Vector2 newAnchoredPos = lastZoomFocusViewportLocal - contentLocalAtCursor * nextScale;

                currentScale = nextScale;
                targetAnchoredPos = ClampAnchoredPosition(newAnchoredPos, currentScale);
                contentRect.localScale = Vector3.one * currentScale;
                contentRect.anchoredPosition = targetAnchoredPos;
                SyncHotspotMarkerScales();
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (contentRect == null || !isActiveAndEnabled)
            {
                return;
            }

            float minZ = EffectiveMinZoom;
            if (currentScale < minZ)
            {
                currentScale = minZ;
                targetScale = Mathf.Max(targetScale, minZ);
                contentRect.localScale = Vector3.one * currentScale;
            }
            targetAnchoredPos = ClampAnchoredPosition(contentRect.anchoredPosition, currentScale);
            contentRect.anchoredPosition = targetAnchoredPos;
            SyncHotspotMarkerScales();
        }

        public void SetHotspotsForScaleSync(IReadOnlyList<ScrollHotspotItem> hotspots)
        {
            linkedHotspots = hotspots;
            SyncHotspotMarkerScales();
        }

        private void SyncHotspotMarkerScales()
        {
            if (linkedHotspots == null)
            {
                return;
            }
            for (int i = 0; i < linkedHotspots.Count; i++)
            {
                if (linkedHotspots[i] != null)
                {
                    linkedHotspots[i].UpdateMarkerScaleForZoom(currentScale);
                }
            }
        }

        public void SetInteractionEnabled(bool enabledState)
        {
            interactionEnabled = enabledState;
            if (!enabledState)
            {
                isDragging = false;
                hasPendingZoomFocus = false;
            }
            else if (contentRect != null)
            {
                currentScale = contentRect.localScale.x;
                targetScale = currentScale;
                targetAnchoredPos = ClampAnchoredPosition(contentRect.anchoredPosition, currentScale);
                contentRect.anchoredPosition = targetAnchoredPos;
                SyncHotspotMarkerScales();
            }
        }

        public void ApplyScrollSprite(Sprite sprite)
        {
            if (scrollMapImage != null && sprite != null)
            {
                scrollMapImage.sprite = sprite;
                scrollMapImage.enabled = true;
            }
            ClearRuntimeSlices();
        }

        public void ApplyScrollSlices(Sprite[] slices, Sprite fallbackSingle)
        {
            bool hasValidSlices = false;
            if (slices != null && slices.Length > 0)
            {
                for (int i = 0; i < slices.Length; i++)
                {
                    if (slices[i] != null)
                    {
                        hasValidSlices = true;
                        break;
                    }
                }
            }

            if (!hasValidSlices || slicesContainer == null)
            {
                ClearRuntimeSlices();
                if (fallbackSingle != null)
                {
                    ApplyScrollSprite(fallbackSingle);
                }
                return;
            }

            if (scrollMapImage != null)
            {
                scrollMapImage.enabled = false;
            }

            ClearRuntimeSlices();

            // Count non-null slices preserving order
            List<Sprite> valid = new List<Sprite>();
            for (int i = 0; i < slices.Length; i++)
            {
                if (slices[i] != null)
                {
                    valid.Add(slices[i]);
                }
            }

            int count = valid.Count;
            for (int i = 0; i < count; i++)
            {
                GameObject sliceGO = new GameObject($"ScrollSlice_{i:00}", typeof(RectTransform));
                sliceGO.transform.SetParent(slicesContainer, false);
                RectTransform rt = sliceGO.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2((float)i / count, 0f);
                rt.anchorMax = new Vector2((float)(i + 1) / count, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;

                UnityEngine.UI.Image img = sliceGO.AddComponent<UnityEngine.UI.Image>();
                img.sprite = valid[i];
                img.color = Color.white;
                img.preserveAspect = false;
                img.raycastTarget = false;
                runtimeSliceImages.Add(img);
            }
        }

        private void ClearRuntimeSlices()
        {
            for (int i = 0; i < runtimeSliceImages.Count; i++)
            {
                if (runtimeSliceImages[i] != null)
                {
                    Destroy(runtimeSliceImages[i].gameObject);
                }
            }
            runtimeSliceImages.Clear();

            if (slicesContainer != null)
            {
                for (int i = slicesContainer.childCount - 1; i >= 0; i--)
                {
                    Transform child = slicesContainer.GetChild(i);
                    if (child != null && Application.isPlaying)
                    {
                        Destroy(child.gameObject);
                    }
                }
            }
        }

        public void ResetViewImmediate()
        {
            if (contentRect == null)
            {
                return;
            }

            currentScale = EffectiveMinZoom;
            targetScale = currentScale;
            targetAnchoredPos = Vector2.zero;
            hasPendingZoomFocus = false;
            isDragging = false;

            contentRect.localScale = Vector3.one * currentScale;
            contentRect.anchoredPosition = ClampAnchoredPosition(Vector2.zero, currentScale);
            SyncHotspotMarkerScales();
        }

        public void SetTransformImmediate(Vector2 anchoredPos, float scale)
        {
            if (contentRect == null)
            {
                return;
            }

            currentScale = Mathf.Clamp(scale, EffectiveMinZoom, maxZoom * 1.15f);
            targetScale = currentScale;
            hasPendingZoomFocus = false;
            targetAnchoredPos = ClampAnchoredPosition(anchoredPos, currentScale);
            contentRect.localScale = Vector3.one * currentScale;
            contentRect.anchoredPosition = targetAnchoredPos;
            SyncHotspotMarkerScales();
        }

        public Vector2 ComputeAnchoredPositionForNormalizedU(float normalizedU, float scale)
        {
            if (contentRect == null)
            {
                return Vector2.zero;
            }

            float localX = (Mathf.Clamp01(normalizedU) - 0.5f) * contentRect.rect.width;
            Vector2 desired = new Vector2(-localX * scale, 0f);
            return ClampAnchoredPosition(desired, scale);
        }

        public Vector2 ComputeCenteredAnchoredPosition(RectTransform targetOnContent, float scale)
        {
            if (contentRect == null || targetOnContent == null)
            {
                return Vector2.zero;
            }

            Vector3 targetWorldCenter = targetOnContent.TransformPoint(targetOnContent.rect.center);
            Vector3 targetContentLocal = contentRect.InverseTransformPoint(targetWorldCenter);
            Vector2 desired = new Vector2(-targetContentLocal.x, -targetContentLocal.y) * scale;
            return ClampAnchoredPosition(desired, scale);
        }

        public Vector2 GetTargetScreenUV(RectTransform targetOnContent)
        {
            if (targetOnContent == null)
            {
                return new Vector2(0.5f, 0.5f);
            }

            Vector3 worldCenter = targetOnContent.TransformPoint(targetOnContent.rect.center);
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(null, worldCenter);
            float u = Mathf.Clamp01(screenPos.x / Mathf.Max(1f, Screen.width));
            float v = Mathf.Clamp01(screenPos.y / Mathf.Max(1f, Screen.height));
            return new Vector2(u, v);
        }

        public Vector2 ClampAnchoredPosition(Vector2 pos, float scale)
        {
            if (viewportRect == null || contentRect == null)
            {
                return pos;
            }

            Vector2 vpSize = viewportRect.rect.size;
            Vector2 contentSize = contentRect.rect.size * scale;

            float maxOffsetX = Mathf.Max(0f, (contentSize.x - vpSize.x) * 0.5f);
            float maxOffsetY = Mathf.Max(0f, (contentSize.y - vpSize.y) * 0.5f);

            pos.x = Mathf.Clamp(pos.x, -maxOffsetX, maxOffsetX);
            pos.y = Mathf.Clamp(pos.y, -maxOffsetY, maxOffsetY);
            return pos;
        }

        private float ComputeMinZoomToCover()
        {
            if (viewportRect == null || contentRect == null)
            {
                return minZoom;
            }

            Vector2 vpSize = viewportRect.rect.size;
            Vector2 cSize = contentRect.rect.size;
            if (cSize.x <= 1f || cSize.y <= 1f || vpSize.x <= 1f || vpSize.y <= 1f)
            {
                return minZoom;
            }

            float fitX = vpSize.x / cSize.x;
            float fitY = vpSize.y / cSize.y;
            return Mathf.Max(minZoom, Mathf.Max(fitX, fitY));
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!interactionEnabled || eventData.button != PointerEventData.InputButton.Left || viewportRect == null)
            {
                return;
            }

            isDragging = true;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewportRect, eventData.position, eventData.pressEventCamera, out dragLastLocalPos);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!interactionEnabled || !isDragging || viewportRect == null || contentRect == null)
            {
                return;
            }

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewportRect, eventData.position, eventData.pressEventCamera, out Vector2 currentLocal))
            {
                Vector2 delta = currentLocal - dragLastLocalPos;
                dragLastLocalPos = currentLocal;

                targetAnchoredPos = ClampAnchoredPosition(contentRect.anchoredPosition + delta, currentScale);
                contentRect.anchoredPosition = targetAnchoredPos;
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            isDragging = false;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (!interactionEnabled || viewportRect == null || contentRect == null)
            {
                return;
            }

            float delta = eventData.scrollDelta.y;
            if (Mathf.Abs(delta) < 0.001f)
            {
                return;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                viewportRect, eventData.position, eventData.enterEventCamera, out lastZoomFocusViewportLocal);

            float notches = Mathf.Clamp(delta, -3f, 3f);
            float factor = 1f + notches * zoomStep * 0.65f;
            float minZ = EffectiveMinZoom;
            targetScale = Mathf.Clamp(targetScale * factor, minZ, maxZoom);
            hasPendingZoomFocus = true;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (interactionEnabled && !eventData.dragging && eventData.button == PointerEventData.InputButton.Left)
            {
                QingmingInputBridge.ClearSelectedUI();
                BackgroundClicked?.Invoke();
            }
        }

        public void NotifyBackgroundClick()
        {
            if (interactionEnabled)
            {
                BackgroundClicked?.Invoke();
            }
        }
    }
}
