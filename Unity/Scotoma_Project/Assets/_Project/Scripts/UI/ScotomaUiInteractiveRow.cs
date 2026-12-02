using Scotoma.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Scotoma.UI
{
    /// <summary>
    /// 암실 무테 에디토리얼 버튼·탭 전용 경량 인터랙션 컴포넌트 (0-GC, Time.unscaledDeltaTime).
    /// 마우스 호버와 키보드/게임패드 포커스(ISelectHandler)를 통합 처리하며,
    /// 현기증 완화 옵션(ReduceMotionSickness) 활성화 시 수평 슬라이드를 생략하고 즉시 스냅합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ScotomaUiInteractiveRow : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        ISelectHandler,
        IDeselectHandler
    {
        private Graphic labelGraphic;
        private RectTransform labelRect;
        private Graphic indicatorGraphic;
        private Graphic washGraphic;

        private Color normalTextColor = ScotomaUiTheme.BoneIvory;
        private Color focusTextColor = ScotomaUiTheme.PaleTungsten;
        private Color indicatorColor = ScotomaUiTheme.PaleTungsten;
        private Color washColor = ScotomaUiTheme.PaleTungstenWash;

        private float baseLabelX;
        private float slideOffsetX = 6.0f;
        private float currentBlend;
        private float targetBlend;
        private bool hasCapturedBaseX;
        private bool isHovered;
        private bool isSelected;
        private bool isPressed;
        private bool isActiveState;

        public void Configure(
            Graphic label,
            Graphic indicator,
            Graphic hoverWash,
            Color normalColor,
            Color focusColor,
            Color markerColor,
            Color washTint,
            float hoverSlidePixels = 6.0f)
        {
            labelGraphic = label;
            labelRect = label != null ? label.rectTransform : null;
            indicatorGraphic = indicator;
            washGraphic = hoverWash;
            normalTextColor = normalColor;
            focusTextColor = focusColor;
            indicatorColor = markerColor;
            washColor = washTint;
            slideOffsetX = hoverSlidePixels;

            if (labelRect != null && !hasCapturedBaseX)
            {
                baseLabelX = labelRect.anchoredPosition.x;
                hasCapturedBaseX = true;
            }

            RecomputeTargetAndSnap(true);
        }

        public void SetActiveState(bool active)
        {
            if (isActiveState == active) return;
            isActiveState = active;
            RecomputeTargetAndSnap(false);
        }

        public void RefreshColors(Color normalColor, Color focusColor, Color markerColor)
        {
            normalTextColor = normalColor;
            focusTextColor = focusColor;
            indicatorColor = markerColor;
            ApplyVisuals(currentBlend);
        }

        private void OnEnable()
        {
            isHovered = false;
            isPressed = false;
            isSelected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            RecomputeTargetAndSnap(true);
        }

        private void OnDisable()
        {
            isHovered = false;
            isSelected = false;
            isPressed = false;
            currentBlend = isActiveState ? 0.85f : 0.0f;
            targetBlend = currentBlend;
            ApplyVisuals(currentBlend);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            RecomputeTargetAndSnap(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            isPressed = false;
            RecomputeTargetAndSnap(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            isPressed = true;
            ApplyVisuals(currentBlend);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            isPressed = false;
            ApplyVisuals(currentBlend);
        }

        public void OnSelect(BaseEventData eventData)
        {
            isSelected = true;
            RecomputeTargetAndSnap(false);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            isSelected = false;
            isPressed = false;
            RecomputeTargetAndSnap(false);
        }

        private void Update()
        {
            if (Mathf.Abs(currentBlend - targetBlend) <= 0.002f)
            {
                if (currentBlend != targetBlend)
                {
                    currentBlend = targetBlend;
                    ApplyVisuals(currentBlend);
                }
                return;
            }

            if (ScotomaUserSettings.ReduceMotionSickness)
            {
                currentBlend = targetBlend;
                ApplyVisuals(currentBlend);
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = 1.0f - Mathf.Exp(-18.0f * dt);
            currentBlend = Mathf.Lerp(currentBlend, targetBlend, t);
            ApplyVisuals(currentBlend);
        }

        private void RecomputeTargetAndSnap(bool immediate)
        {
            if (isHovered || isSelected)
            {
                targetBlend = 1.0f;
            }
            else if (isActiveState)
            {
                targetBlend = 0.82f;
            }
            else
            {
                targetBlend = 0.0f;
            }

            if (immediate || ScotomaUserSettings.ReduceMotionSickness)
            {
                currentBlend = targetBlend;
            }

            ApplyVisuals(currentBlend);
        }

        private void ApplyVisuals(float blend)
        {
            float pressDim = isPressed ? 0.84f : 1.0f;

            if (labelGraphic != null)
            {
                Color c = Color.Lerp(normalTextColor, focusTextColor, blend);
                c.r *= pressDim;
                c.g *= pressDim;
                c.b *= pressDim;
                labelGraphic.color = c;
            }

            if (indicatorGraphic != null)
            {
                Color ic = indicatorColor;
                ic.a = indicatorColor.a * blend * pressDim;
                indicatorGraphic.color = ic;
            }

            if (washGraphic != null)
            {
                Color wc = washColor;
                float washFactor = isPressed ? Mathf.Min(1.35f, blend + 0.35f) : blend;
                wc.a = washColor.a * washFactor;
                washGraphic.color = wc;
            }

            if (labelRect != null && hasCapturedBaseX && Mathf.Abs(slideOffsetX) > 0.01f)
            {
                float offset = ScotomaUserSettings.ReduceMotionSickness ? 0.0f : slideOffsetX * blend;
                Vector2 pos = labelRect.anchoredPosition;
                if (Mathf.Abs(pos.x - (baseLabelX + offset)) > 0.01f)
                {
                    pos.x = baseLabelX + offset;
                    labelRect.anchoredPosition = pos;
                }
            }
        }
    }
}
