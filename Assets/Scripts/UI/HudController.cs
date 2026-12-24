using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace InkRoads
{
    /// <summary>
    /// Runtime-built adaptive landscape uGUI HUD: on-foot joystick + observe zone,
    /// driving pedals/handbrake, action buttons, objective/progress, speed/condition,
    /// seals/exploration, prompt, toast, result and pause pages.
    /// No TextMeshPro: built-in font with fallback. No scene-manual references required.
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        public static HudController Instance { get; private set; }
        public InkInput Input { get; private set; }

        // Ink-on-paper palette (local fallback; Art module may override visuals later).
        private readonly Color _paper = new Color(0.96f, 0.94f, 0.88f, 0.85f);
        private readonly Color _paperSolid = new Color(0.96f, 0.94f, 0.88f, 1f);
        private readonly Color _ink = new Color(0.12f, 0.12f, 0.13f, 1f);
        private readonly Color _inkSoft = new Color(0.12f, 0.12f, 0.13f, 0.75f);
        private readonly Color _jade = new Color(0.25f, 0.45f, 0.38f, 1f);
        private readonly Color _cinnabar = new Color(0.65f, 0.22f, 0.18f, 1f);
        private readonly Color _panelDark = new Color(0.08f, 0.08f, 0.09f, 0.72f);

        private const float LookSensitivity = 0.06f;

        private Font _font;
        private Canvas _canvas;
        private RectTransform _safeRoot;

        private bool _built;
        private bool _driving;

        // Widgets
        private VirtualJoystick _joystick;
        private LookZone _lookZone;
        private GameObject _driveCluster;

        // HUD texts / fills
        private Text _objectiveTitle;
        private Text _objectiveDetail;
        private Image _progressFill;
        private Text _resourceText;
        private Text _waypointText;
        private GameObject _waypointRoot;
        private Text _promptText;
        private Text _toastText;
        private Text _speedText;
        private Image _healthFill;
        private Text _healthText;

        // Full-screen pages
        private GameObject _resultPanel;
        private Text _resultTitle;
        private Text _resultDetail;
        private GameObject _pausePanel;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (Input == null)
            {
                Input = gameObject.GetComponent<InkInput>();
                if (Input == null) Input = gameObject.AddComponent<InkInput>();
            }

            EnsureUI();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Bootstrap wiring point. Safe to call repeatedly.</summary>
        public void Configure(InkInput input)
        {
            if (input != null) Input = input;
            if (Input == null)
            {
                Input = gameObject.GetComponent<InkInput>();
                if (Input == null) Input = gameObject.AddComponent<InkInput>();
            }
            EnsureUI();
            Input.SetDriving(false);
        }

        // ------------------------------------------------------------------ HUD API

        public void SetObjective(string title, string detail, float progress01)
        {
            if (_objectiveTitle != null) _objectiveTitle.text = title ?? string.Empty;
            if (_objectiveDetail != null) _objectiveDetail.text = detail ?? string.Empty;
            if (_progressFill != null) _progressFill.fillAmount = Mathf.Clamp01(progress01);
        }

        public void SetWaypoint(string text)
        {
            if (_waypointText != null)
            {
                _waypointText.text = text ?? string.Empty;
                bool show = !string.IsNullOrEmpty(_waypointText.text);
                _waypointText.gameObject.SetActive(show);
                if (_waypointRoot != null) _waypointRoot.SetActive(show);
            }
        }

        public void SetPrompt(string text)
        {
            if (_promptText != null)
            {
                _promptText.text = text ?? string.Empty;
                _promptText.gameObject.SetActive(!string.IsNullOrEmpty(_promptText.text));
            }
        }

        public void SetDriving(bool driving, float speedKph, float health01)
        {
            _driving = driving;
            if (Input != null) Input.SetDriving(driving);
            if (_driveCluster != null) _driveCluster.SetActive(driving);
            if (_joystick != null) _joystick.HorizontalOnly = driving;

            if (_speedText != null)
                _speedText.text = Mathf.RoundToInt(speedKph).ToString("0") + " km/h";
            if (_healthFill != null)
                _healthFill.fillAmount = Mathf.Clamp01(health01);
            if (_healthText != null)
                _healthText.text = "车况 " + Mathf.RoundToInt(Mathf.Clamp01(health01) * 100f) + "%";
        }

        public void SetResources(int seals, int discoveries)
        {
            if (_resourceText != null)
                _resourceText.text = "墨印 " + seals + "  ·  探索 " + discoveries;
        }

        public void Toast(string message)
        {
            if (_toastText == null) return;
            _toastText.text = message ?? string.Empty;
            StopCoroutine("_ToastRoutine");
            StartCoroutine("_ToastRoutine");
        }

        public void ShowResult(string title, string detail)
        {
            if (_resultTitle != null) _resultTitle.text = title ?? string.Empty;
            if (_resultDetail != null) _resultDetail.text = detail ?? string.Empty;
            if (_resultPanel != null) _resultPanel.SetActive(true);
        }

        public void HideResult()
        {
            if (_resultPanel != null) _resultPanel.SetActive(false);
        }

        public void SetPaused(bool value)
        {
            if (Input != null) Input.SetPaused(value);
            if (_pausePanel != null) _pausePanel.SetActive(value);
        }

        // ------------------------------------------------------------------ build

        private void EnsureUI()
        {
            if (_built) return;
            _built = true;

            _font = LoadBuiltinFont();

            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem",
                    typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }

            var canvasGo = new GameObject("HudCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _safeRoot = CreateRect("SafeArea", canvasGo.transform);
            ApplySafeArea();
            StartCoroutine("SafeAreaWatch");

            BuildObjective();
            BuildResources();
            BuildWaypoint();
            BuildPrompt();
            BuildToast();
            BuildJoystick();
            BuildLookZone();
            BuildDriveCluster();
            BuildActionButtons();
            BuildResultPanel();
            BuildPausePanel();
        }

        private static Font LoadBuiltinFont()
        {
            Font osFont = Font.CreateDynamicFontFromOSFont(new[]
            {
                "Noto Sans CJK SC", "Noto Sans SC", "Source Han Sans SC",
                "Microsoft YaHei", "PingFang SC", "WenQuanYi Micro Hei"
            }, 24);
            if (osFont != null) return osFont;

            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return f;
        }

        private void ApplySafeArea()
        {
            if (_safeRoot == null) return;
            Rect sa = Screen.safeArea;
            float w = Mathf.Max(1f, Screen.width);
            float h = Mathf.Max(1f, Screen.height);
            _safeRoot.anchorMin = new Vector2(sa.xMin / w, sa.yMin / h);
            _safeRoot.anchorMax = new Vector2(sa.xMax / w, sa.yMax / h);
            _safeRoot.offsetMin = Vector2.zero;
            _safeRoot.offsetMax = Vector2.zero;
        }

        private IEnumerator SafeAreaWatch()
        {
            yield return new WaitForEndOfFrame();
            while (true)
            {
                ApplySafeArea();
                yield return new WaitForSeconds(0.25f);
            }
        }

        // ------------------------------------------------------------- widgets

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Anchor(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private Text MakeText(RectTransform rt, string text, int fontSize,
            TextAnchor anchor, Color color)
        {
            // UGUI 规定每个 GameObject 只能有一个 Graphic：背景 Image 所在节点再 AddComponent<Text>()
            // 会抛 "Can't add 'Text' ... because a 'Image' is already added"，
            // 因此文字统一挂到名为 "Label" 的子节点上（铺满父节点）。
            RectTransform labelRt = CreateRect("Label", rt);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.pivot = new Vector2(0.5f, 0.5f);
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            var t = labelRt.gameObject.AddComponent<Text>();
            t.font = _font != null ? _font : LoadBuiltinFont();
            t.raycastTarget = false;
            t.fontSize = fontSize;
            t.alignment = anchor;
            t.color = color;
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = false;
            return t;
        }

        private Button MakeButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 pos, Vector2 size, Color bg, string label,
            int fontSize, Action onClick)
        {
            RectTransform rt = CreateRect(name, parent != null ? parent : _safeRoot);
            Anchor(rt, anchorMin, anchorMax, pivot, pos, size);

            Image img = rt.gameObject.AddComponent<Image>();
            img.color = bg;
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(delegate { onClick(); });

            Text t = MakeText(rt, label, fontSize, TextAnchor.MiddleCenter, _paperSolid);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(8f, 4f);
            t.rectTransform.offsetMax = new Vector2(-8f, -4f);
            return btn;
        }

        private HoldButton MakeHoldButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 pos, Vector2 size, Color bg, string label,
            int fontSize, Action onDown, Action onUp)
        {
            RectTransform rt = CreateRect(name, parent != null ? parent : _safeRoot);
            Anchor(rt, anchorMin, anchorMax, pivot, pos, size);

            Image img = rt.gameObject.AddComponent<Image>();
            img.color = bg;
            var hold = rt.gameObject.AddComponent<HoldButton>();
            hold.OnDown += onDown;
            hold.OnUp += onUp;

            Text t = MakeText(rt, label, fontSize, TextAnchor.MiddleCenter, _paperSolid);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(8f, 4f);
            t.rectTransform.offsetMax = new Vector2(-8f, -4f);
            return hold;
        }

        // ------------------------------------------------------------- layout

        private void BuildObjective()
        {
            RectTransform panel = CreateRect("ObjectivePanel", _safeRoot);
            Anchor(panel, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(520f, 168f));
            Image bg = panel.gameObject.AddComponent<Image>();
            bg.color = _paper;

            RectTransform titleRt = CreateRect("ObjectiveTitle", panel);
            Anchor(titleRt, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(488f, 38f));
            _objectiveTitle = MakeText(titleRt, string.Empty, 28, TextAnchor.MiddleLeft, _ink);

            RectTransform detailRt = CreateRect("ObjectiveDetail", panel);
            Anchor(detailRt, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(16f, -56f), new Vector2(488f, 56f));
            _objectiveDetail = MakeText(detailRt, string.Empty, 22, TextAnchor.UpperLeft, _inkSoft);

            RectTransform barBg = CreateRect("ProgressBarBg", panel);
            Anchor(barBg, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(16f, 18f), new Vector2(488f, 16f));
            Image barBgImg = barBg.gameObject.AddComponent<Image>();
            barBgImg.color = new Color(_ink.r, _ink.g, _ink.b, 0.18f);

            RectTransform barFill = CreateRect("ProgressBarFill", barBg);
            Anchor(barFill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _progressFill = barFill.gameObject.AddComponent<Image>();
            _progressFill.color = _jade;
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;
            _progressFill.fillAmount = 0f;
        }

        private void BuildResources()
        {
            RectTransform rt = CreateRect("ResourceText", _safeRoot);
            Anchor(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(380f, 44f));
            _resourceText = MakeText(rt, "墨印 0  ·  探索 0", 26, TextAnchor.MiddleCenter, _ink);
        }

        private void BuildWaypoint()
        {
            RectTransform rt = CreateRect("WaypointText", _safeRoot);
            Anchor(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -142f), new Vector2(360f, 40f));
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.color = _paper;
            _waypointText = MakeText(rt, string.Empty, 22, TextAnchor.MiddleCenter, _ink);
            _waypointRoot = rt.gameObject;
            _waypointText.gameObject.SetActive(false);
            _waypointRoot.SetActive(false);
        }

        private void BuildPrompt()
        {
            RectTransform rt = CreateRect("PromptText", _safeRoot);
            Anchor(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(620f, 54f));
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.color = _panelDark;
            _promptText = MakeText(rt, string.Empty, 24, TextAnchor.MiddleCenter, _paperSolid);
            _promptText.gameObject.SetActive(false);
        }

        private void BuildToast()
        {
            RectTransform rt = CreateRect("ToastText", _safeRoot);
            Anchor(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(520f, 50f));
            _toastText = MakeText(rt, string.Empty, 26, TextAnchor.MiddleCenter, _cinnabar);
        }

        private void BuildJoystick()
        {
            RectTransform baseRt = CreateRect("Joystick", _safeRoot);
            Anchor(baseRt, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(48f, 64f), new Vector2(240f, 240f));
            Image baseImg = baseRt.gameObject.AddComponent<Image>();
            baseImg.color = new Color(_ink.r, _ink.g, _ink.b, 0.22f);

            RectTransform knobRt = CreateRect("Knob", baseRt);
            Anchor(knobRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));
            Image knobImg = knobRt.gameObject.AddComponent<Image>();
            knobImg.color = new Color(_paperSolid.r, _paperSolid.g, _paperSolid.b, 0.9f);

            _joystick = baseRt.gameObject.AddComponent<VirtualJoystick>();
            _joystick.Radius = 80f;
            _joystick.Knob = knobRt;
        }

        private void BuildLookZone()
        {
            RectTransform rt = CreateRect("LookZone", _safeRoot);
            Anchor(rt, new Vector2(0.4f, 0f), new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Image ray = rt.gameObject.AddComponent<Image>();
            ray.color = new Color(0f, 0f, 0f, 0f); // transparent but raycast target
            _lookZone = rt.gameObject.AddComponent<LookZone>();
        }

        private void BuildDriveCluster()
        {
            _driveCluster = new GameObject("DriveCluster", typeof(RectTransform));
            _driveCluster.transform.SetParent(_safeRoot, false);
            var clusterRt = (RectTransform)_driveCluster.transform;
            clusterRt.anchorMin = Vector2.zero;
            clusterRt.anchorMax = Vector2.one;
            clusterRt.offsetMin = Vector2.zero;
            clusterRt.offsetMax = Vector2.zero;

            // Speed / condition panel (right side, above pedals)
            RectTransform speedRt = CreateRect("SpeedPanel", clusterRt);
            Anchor(speedRt, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-180f, 286f), new Vector2(320f, 108f));
            Image speedBg = speedRt.gameObject.AddComponent<Image>();
            speedBg.color = _paper;

            RectTransform speedTextRt = CreateRect("SpeedText", speedRt);
            Anchor(speedTextRt, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(320f, 44f));
            _speedText = MakeText(speedTextRt, "0 km/h", 32, TextAnchor.MiddleCenter, _ink);

            RectTransform healthBg = CreateRect("HealthBarBg", speedRt);
            Anchor(healthBg, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(260f, 14f));
            Image healthBgImg = healthBg.gameObject.AddComponent<Image>();
            healthBgImg.color = new Color(_ink.r, _ink.g, _ink.b, 0.18f);

            RectTransform healthFill = CreateRect("HealthBarFill", healthBg);
            Anchor(healthFill, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _healthFill = healthFill.gameObject.AddComponent<Image>();
            _healthFill.color = _jade;
            _healthFill.type = Image.Type.Filled;
            _healthFill.fillMethod = Image.FillMethod.Horizontal;
            _healthFill.fillAmount = 1f;

            RectTransform healthTextRt = CreateRect("HealthText", speedRt);
            Anchor(healthTextRt, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(320f, 26f));
            _healthText = MakeText(healthTextRt, "车况 100%", 20, TextAnchor.MiddleCenter, _inkSoft);

            // Pedals: throttle (right), brake (left of throttle), handbrake above.
            MakeHoldButton("Throttle", clusterRt, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-40f, 64f), new Vector2(150f, 150f),
                _jade, "油门", 26,
                delegate { if (Input != null) Input.SetTouchThrottle(1f); },
                delegate { if (Input != null) Input.SetTouchThrottle(0f); });

            MakeHoldButton("Brake", clusterRt, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-210f, 64f), new Vector2(130f, 130f),
                _inkSoft, "刹车", 26,
                delegate { if (Input != null) Input.SetTouchBrake(true); },
                delegate { if (Input != null) Input.SetTouchBrake(false); });

            MakeHoldButton("Handbrake", clusterRt, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-40f, 234f), new Vector2(110f, 100f),
                _cinnabar, "手刹", 24,
                delegate { if (Input != null) Input.SetTouchHandbrake(true); },
                delegate { if (Input != null) Input.SetTouchHandbrake(false); });

            _driveCluster.SetActive(false);
        }

        private void BuildActionButtons()
        {
            // Pause (top-right corner), reset beside it.
            MakeButton("PauseButton", _safeRoot, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(90f, 90f),
                _ink, "暂停", 24, delegate { OnPausePressed(); });

            MakeButton("ResetButton", _safeRoot, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-130f, -24f), new Vector2(90f, 90f),
                _inkSoft, "复位", 24, delegate { OnResetPressed(); });

            // Interact button (right side, above pedals).
            MakeButton("InteractButton", _safeRoot, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-40f, 430f), new Vector2(130f, 130f),
                _cinnabar, "交互", 26, delegate { OnInteractPressed(); });
        }

        private void BuildResultPanel()
        {
            _resultPanel = new GameObject("ResultPanel", typeof(RectTransform), typeof(Image));
            _resultPanel.transform.SetParent(_safeRoot, false);
            var rt = (RectTransform)_resultPanel.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = _resultPanel.GetComponent<Image>();
            img.color = _panelDark;

            RectTransform titleRt = CreateRect("ResultTitle", _resultPanel.transform);
            Anchor(titleRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -260f), new Vector2(900f, 80f));
            _resultTitle = MakeText(titleRt, string.Empty, 44, TextAnchor.MiddleCenter, _paperSolid);

            RectTransform detailRt = CreateRect("ResultDetail", _resultPanel.transform);
            Anchor(detailRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(900f, 120f));
            _resultDetail = MakeText(detailRt, string.Empty, 28, TextAnchor.UpperCenter, _paper);

            MakeButton("ResultContinue", _resultPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(-160f, 180f), new Vector2(220f, 72f),
                _jade, "继续沙盒", 28, delegate { HideResult(); });

            MakeButton("ResultRestart", _resultPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(160f, 180f), new Vector2(220f, 72f),
                _inkSoft, "重开切片", 28, delegate { OnRestartPressed(); });

            _resultPanel.SetActive(false);
        }

        private void BuildPausePanel()
        {
            _pausePanel = new GameObject("PausePanel", typeof(RectTransform), typeof(Image));
            _pausePanel.transform.SetParent(_safeRoot, false);
            var rt = (RectTransform)_pausePanel.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = _pausePanel.GetComponent<Image>();
            img.color = _panelDark;

            RectTransform titleRt = CreateRect("PauseTitle", _pausePanel.transform);
            Anchor(titleRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(600f, 80f));
            var title = MakeText(titleRt, "暂停", 44, TextAnchor.MiddleCenter, _paperSolid);

            MakeButton("PauseResume", _pausePanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(-160f, 220f), new Vector2(220f, 72f),
                _jade, "继续", 28, delegate { OnPausePressed(); });

            MakeButton("PauseRestart", _pausePanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(160f, 220f), new Vector2(220f, 72f),
                _inkSoft, "重开切片", 28, delegate { OnRestartPressed(); });

            _pausePanel.SetActive(false);
        }

        // ------------------------------------------------------------- polling

        private void Update()
        {
            if (Input == null) return;

            if (_joystick != null)
            {
                if (_driving)
                {
                    Input.SetTouchSteer(_joystick.Value.x);
                    Input.SetTouchMove(Vector2.zero);
                }
                else
                {
                    Input.SetTouchMove(_joystick.Value);
                }
            }

            if (_lookZone != null)
            {
                Vector2 delta = _lookZone.ConsumeDelta();
                Input.SetTouchLook(delta * LookSensitivity);
            }
        }

        // ------------------------------------------------------------- actions

        private void OnInteractPressed()
        {
            if (Input != null) Input.PressInteract();
        }

        private void OnResetPressed()
        {
            if (Input != null) Input.PressReset();
        }

        private void OnPausePressed()
        {
            // Edge only: the bootstrap coordinator routes PausePressed -> TogglePause.
            if (Input != null) Input.PressPause();
        }

        private void OnRestartPressed()
        {
            // Direct forward call; do not raise the reset edge (that maps to vehicle rescue).
            CallBootstrap("RestartSlice");
        }

        /// <summary>
        /// Forward call to the future Core GameBootstrap via reflection, so this module
        /// compiles before the bootstrap type exists. Falls back to input edges only.
        /// </summary>
        private static void CallBootstrap(string methodName)
        {
            Type bootstrapType = null;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                bootstrapType = assemblies[i].GetType("InkRoads.GameBootstrap");
                if (bootstrapType != null) break;
            }
            if (bootstrapType == null) return;

            PropertyInfo instanceProp = bootstrapType.GetProperty(
                "Instance", BindingFlags.Public | BindingFlags.Static);
            object instance = instanceProp != null ? instanceProp.GetValue(null, null) : null;
            if (instance == null) return;

            MethodInfo method = bootstrapType.GetMethod(
                methodName, BindingFlags.Public | BindingFlags.Instance);
            if (method != null) method.Invoke(instance, null);
        }

        private IEnumerator _ToastRoutine()
        {
            yield return new WaitForSeconds(2.5f);
            if (_toastText != null) _toastText.text = string.Empty;
        }
    }
}
