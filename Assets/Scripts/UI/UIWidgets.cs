using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace InkRoads
{
    /// <summary>
    /// Fixed-base virtual joystick. Captures a single pointer id; other touches fall through
    /// to their own zones, preventing multi-touch crosstalk. Output is normalized [-1,1].
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Vector2 Value { get; private set; }
        public float Radius = 80f;
        public RectTransform Knob;
        public bool HorizontalOnly;

        private RectTransform _rt;
        private int _pointerId = -1;

        private void Awake()
        {
            _rt = (RectTransform)transform;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointerId != -1) return;
            _pointerId = eventData.pointerId;
            UpdateKnob(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId) return;
            UpdateKnob(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId) return;
            _pointerId = -1;
            Value = Vector2.zero;
            if (Knob != null) Knob.anchoredPosition = Vector2.zero;
        }

        private void UpdateKnob(PointerEventData eventData)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rt, eventData.position, eventData.pressEventCamera, out local);

            Vector2 p = Vector2.ClampMagnitude(local, Radius);
            if (HorizontalOnly) p.y = 0f;
            Value = p / Radius;
            if (Knob != null) Knob.anchoredPosition = p;
        }
    }

    /// <summary>
    /// Push-to-hold button: fires onDown on press, onUp on release/exit. Used for pedals
    /// and handbrake so held state maps to a continuous analog/bool input.
    /// </summary>
    public sealed class HoldButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public event Action OnDown;
        public event Action OnUp;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (OnDown != null) OnDown();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (OnUp != null) OnUp();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (OnUp != null) OnUp();
        }
    }

    /// <summary>
    /// Transparent right-side observe zone. Tracks its own drag pointer and accumulates
    /// frame delta; the HUD consumes and zeroes it every frame.
    /// </summary>
    public sealed class LookZone : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Vector2 Delta { get; private set; }

        private int _pointerId = -1;
        private Vector2 _last;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_pointerId != -1) return;
            _pointerId = eventData.pointerId;
            _last = eventData.position;
            Delta = Vector2.zero;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId) return;
            Delta += eventData.position - _last;
            _last = eventData.position;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == _pointerId) _pointerId = -1;
        }

        public Vector2 ConsumeDelta()
        {
            Vector2 d = Delta;
            Delta = Vector2.zero;
            return d;
        }
    }
}
