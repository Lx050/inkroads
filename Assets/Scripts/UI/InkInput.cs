using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// Unified input source: on-screen touch HUD merged with desktop keyboard/mouse.
    /// Analog axes are recomputed every frame; edge presses are one-frame pulses that
    /// auto-release (the coordinator may still drop them sooner via <see cref="ClearEdges"/>).
    /// Idempotent: an edge flag is a bool, not a counter, so repeated presses in one frame
    /// do not stack.
    /// </summary>
    public sealed class InkInput : MonoBehaviour
    {
        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public float Throttle { get; private set; }
        public float Steer { get; private set; }
        public bool Brake { get; private set; }
        public bool Handbrake { get; private set; }
        public bool InteractPressed { get; private set; }
        public bool ResetPressed { get; private set; }
        public bool PausePressed { get; private set; }

        private bool _driving;
        private bool _paused;

        // Touch state written by the HUD layer (UI module only).
        internal Vector2 TouchMove;
        internal Vector2 TouchLook;
        internal float TouchThrottle;
        internal float TouchSteer;
        internal bool TouchBrake;
        internal bool TouchHandbrake;
        internal bool TouchInteract;
        internal bool TouchReset;
        internal bool TouchPause;

        private Vector2 _keyMove;
        private float _keySteer;
        private float _keyThrottle;
        private bool _keyBrake;
        private Vector2 _keyLook;

        /// <summary>Switch axis mapping between on-foot movement and vehicle driving.</summary>
        public void SetDriving(bool value)
        {
            _driving = value;
            if (!value)
            {
                TouchThrottle = 0f;
                TouchBrake = false;
                TouchHandbrake = false;
            }
        }

        /// <summary>Suppress analog input while paused; edge inputs still pass through so Esc can resume.</summary>
        public void SetPaused(bool value)
        {
            _paused = value;
            if (value) ReleaseAnalogs();
        }

        /// <summary>Clear one-frame edge flags after the coordinator has consumed them.</summary>
        public void ClearEdges()
        {
            InteractPressed = false;
            ResetPressed = false;
            PausePressed = false;
            TouchInteract = false;
            TouchReset = false;
            TouchPause = false;
        }

        // --- Touch edge buttons (called from HUD; idempotent) ---

        public void PressInteract() { TouchInteract = true; }
        public void PressReset() { TouchReset = true; }
        public void PressPause() { TouchPause = true; }

        // --- Touch analog state written by HUD widgets ---

        internal void SetTouchMove(Vector2 value) { TouchMove = value; }
        internal void SetTouchLook(Vector2 value) { TouchLook = value; }
        internal void SetTouchThrottle(float value) { TouchThrottle = Mathf.Clamp01(value); }
        internal void SetTouchSteer(float value) { TouchSteer = Mathf.Clamp(value, -1f, 1f); }
        internal void SetTouchBrake(bool value) { TouchBrake = value; }
        internal void SetTouchHandbrake(bool value) { TouchHandbrake = value; }

        private void Update()
        {
            PollKeyboard();
            Combine();
        }

        private void PollKeyboard()
        {
            float h = 0f;
            float v = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) h -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) h += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;

            _keyMove = new Vector2(h, v);
            _keySteer = h;
            _keyThrottle = Mathf.Max(0f, v);
            _keyBrake = v < 0f;
            _keyLook = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));

            if (Input.GetKeyDown(KeyCode.E)) TouchInteract = true;
            if (Input.GetKeyDown(KeyCode.R)) TouchReset = true;
            if (Input.GetKeyDown(KeyCode.Escape)) TouchPause = true;
        }

        private void Combine()
        {
            if (_paused)
            {
                Move = Vector2.zero;
                Look = Vector2.zero;
                Throttle = 0f;
                Steer = 0f;
                Brake = false;
                Handbrake = false;
            }
            else if (_driving)
            {
                float steer = Mathf.Clamp(_keySteer + TouchSteer, -1f, 1f);
                float thr = Mathf.Clamp01(_keyThrottle + TouchThrottle);
                bool brake = _keyBrake || TouchBrake;

                Move = Vector2.zero;
                Steer = steer;
                Throttle = thr;
                Brake = brake;
                Handbrake = TouchHandbrake || Input.GetKey(KeyCode.Space);
                Look = _keyLook + TouchLook;
            }
            else
            {
                Vector2 m = _keyMove + TouchMove;
                if (m.sqrMagnitude > 1f) m.Normalize();

                Move = m;
                Steer = 0f;
                Throttle = 0f;
                Brake = false;
                Handbrake = false;
                Look = _keyLook + TouchLook;
            }

            TouchLook = Vector2.zero;

            // Edge pulse: copied to the property this frame, then released. A consumer
            // running earlier in the execution order still sees the pulse for one frame;
            // ClearEdges() can drop it sooner. Repeated presses within one frame stay
            // idempotent (the flag is a bool, not a counter).
            InteractPressed = TouchInteract;
            ResetPressed = TouchReset;
            PausePressed = TouchPause;
            TouchInteract = false;
            TouchReset = false;
            TouchPause = false;
        }

        private void ReleaseAnalogs()
        {
            TouchMove = Vector2.zero;
            TouchLook = Vector2.zero;
            TouchThrottle = 0f;
            TouchSteer = 0f;
            TouchBrake = false;
            TouchHandbrake = false;
        }
    }
}
