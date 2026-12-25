using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Handles left-drag panning and smooth mouse-wheel cursor-anchored zooming on the 4:1 scroll canvas,
    /// with strict viewport boundary clamping so white margins never appear.
    /// </summary>
    public class ScrollMapViewer : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IPointerClickHandler
    {
        [Header("视口与内容节点")]
        [SerializeField] private RectTransform viewportRect;
        [SerializeField] private RectTransform contentRect;
        [SerializeField] private UnityEngine.UI.Image scrollMapImage;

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
                float lerpFactor = 1f - Mathf.Exp(-zoomSmoothSpeed * Time.unscaledDeltaTime);
                float nextScale = Mathf.Lerp(currentScale, targetScale, lerpFactor);
                if (Mathf.Abs(nextScale - targetScale) < 0.0008f)
                {
                    nextScale = targetScale;
                    hasPendingZoomFocus = false;
                }

                // Keep the pixel directly under the mouse cursor fixed during smooth zoom
                Vector2 contentLocalAtCursor = (lastZoomFocusViewportLocal - contentRect.anchoredPosition) / Mathf.Max(currentScale, 0.001f);
                Vector2 newAnchoredPos = lastZoomFocusViewportLocal - contentLocalAtCursor * nextScale;

                currentScale = nextScale;
                targetAnchoredPos = ClampAnchoredPosition(newAnchoredPos, currentScale);
                contentRect.localScale = Vector3.one * currentScale;
                contentRect.anchoredPosition = targetAnchoredPos;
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
            }
        }

        public void ApplyScrollSprite(Sprite sprite)
        {
            if (scrollMapImage != null && sprite != null)
            {
                scrollMapImage.sprite = sprite;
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
