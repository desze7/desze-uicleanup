using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

// hi! :3

namespace desze.UICleanup
{
    [BepInPlugin("com.desze.uicleanup", "desze ⁺ ₊ ˚.⋆ UI Cleanup", "1.1.0")]
    public class Plugin : BasePlugin
    {
        internal static ConfigEntry<bool> HideExpansions;
        internal static ConfigEntry<bool> HidePveZone;
        internal static ConfigEntry<bool> HideSurvey;
        internal static ConfigEntry<bool> HideWatermarkMenu;
        internal static ConfigEntry<bool> HideWatermarkRaid;
        internal static ConfigEntry<string> KordBreachDisplay;

        public override void Load()
        {
            HideExpansions = Config.Bind("General", "Expansions", true,
                "Tick to hide the Expansions button on the bottom left, untick to show it.");

            HidePveZone = Config.Bind("General", "PVE Zone", true,
                "Tick to hide the PVE Zone button on the bottom right, untick to show it.");

            HideSurvey = Config.Bind("General", "Survey", true,
                "Tick to hide the Survey button, untick it to show it.");

            HideWatermarkMenu = Config.Bind("Watermark", "Main Menu", true,
                "Tick to hide the version watermark while in the main menu, untick to show it.");

            HideWatermarkRaid = Config.Bind("Watermark", "In Raid", true,
                "Tick to hide the version watermark while in a raid, untick to show it.");

            KordBreachDisplay = Config.Bind("General", "Kord Breach", "Taskbar",
                new ConfigDescription(
                    "'Default' keeps the original center banner; 'Hidden' hides the banner; 'Taskbar' creates a compact button in the taskbar at the bottom of the screen.",
                    new AcceptableValueList<string>("Default", "Hidden", "Taskbar")));

            ClassInjector.RegisterTypeInIl2Cpp<HideRunner>();

            var go = new GameObject("desze.UICleanup");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<HideRunner>();
        }
    }

    internal sealed class HideTarget
    {
        private readonly string _path;
        private readonly float _searchInterval;
        private GameObject _object;
        private bool _hiddenByUs;
        private float _nextSearch;

        public HideTarget(string path, float searchInterval)
        {
            _path = path;
            _searchInterval = searchInterval;
        }

        public void Apply(bool hide)
        {
            if (_object == null)
            {
                _hiddenByUs = false;
                if (!hide || Time.unscaledTime < _nextSearch)
                    return;

                _nextSearch = Time.unscaledTime + _searchInterval;
                _object = GameObject.Find(_path);
                if (_object == null)
                    return;
            }

            if (hide)
            {
                if (_object.activeSelf)
                {
                    _object.SetActive(false);
                    _hiddenByUs = true;
                }
            }
            else if (_hiddenByUs)
            {
                _object.SetActive(true);
                _hiddenByUs = false;
            }
        }
    }

    public class HideRunner : MonoBehaviour
    {
        private const string MenuSceneName = "MenuUIScene";
        private const float SceneCheckInterval = 0.25f;
        private const string KordBreachPath = "Common UI/Common UI/MenuScreen/SeasonsButton";
        private const string TabsPath = "Preloader UI/Preloader UI/BottomPanel/Content/TaskBar/Tabs";
        private const string ExpansionsEntryPath = "Preloader UI/Preloader UI/BottomPanel/Content/TaskBar/Tabs/Expansions";
        private const string ExpansionsButtonPath = "Preloader UI/Preloader UI/BottomPanel/Content/TaskBar/Tabs/Expansions/ExpansionsButton";
        private const string ExpansionsTextPath = "Preloader UI/Preloader UI/BottomPanel/Content/TaskBar/Tabs/Expansions/ExpansionsButton/Text";

        private static readonly HideTarget Expansions = new HideTarget("Common UI/Common UI/MenuScreen/ToggleShopButton", 1f);
        private static readonly HideTarget PveZone = new HideTarget("Common UI/Common UI/MenuScreen/ChangeGameModeButton", 1f);
        private static readonly HideTarget Survey = new HideTarget("Preloader UI/Preloader UI/BottomPanel/Content/TaskBar/Tabs/News/NewsButton", 1f);
        private static readonly HideTarget Watermark = new HideTarget("AlphaLabel", 2f);

        private GameObject _kordButton;
        private Transform _originalParent;
        private int _originalSiblingIndex = -1;
        private Vector3 _originalLocalScale;
        private Quaternion _originalLocalRotation;
        private Vector2 _originalAnchoredPosition;
        private Vector2 _originalSizeDelta;
        private Vector2 _originalAnchorMin;
        private Vector2 _originalAnchorMax;
        private Vector2 _originalPivot;
        private readonly List<GameObject> _originalChildren = new List<GameObject>();
        private readonly List<bool> _originalChildStates = new List<bool>();
        private VerticalLayoutGroup _originalVerticalLayout;
        private bool _originalVerticalLayoutEnabled;
        private LayoutElement _layoutElement;
        private GameObject _generatedContent;
        private GameObject _generatedButton;
        private Transform _appliedTabs;
        private Image _kordIconImage;
        private UnityAction<bool> _kordToggleAction;
        private bool _bottomApplied;
        private bool _hiddenByUs;
        private float _nextKordSearch;
        private bool _inMenu;
        private float _nextSceneCheck;

        public HideRunner(IntPtr ptr) : base(ptr) { }

        private void Update()
        {
            Expansions.Apply(Plugin.HideExpansions.Value);
            PveZone.Apply(Plugin.HidePveZone.Value);
            Survey.Apply(Plugin.HideSurvey.Value);
            Watermark.Apply(ShouldHideWatermark());
            ApplyKordBreachDisplay();
        }

        private void LateUpdate()
        {
            if (_generatedButton == null || _kordIconImage == null ||
                !_generatedButton.activeInHierarchy || !_kordIconImage.enabled)
                return;

            RectTransform buttonRect = _generatedButton.GetComponent<RectTransform>();
            bool pointerOver = buttonRect != null &&
                RectTransformUtility.RectangleContainsScreenPoint(buttonRect, Input.mousePosition);

            Color hoverColor = new Color(0f, 0f, 0f);       // black
            Color normalColor = new Color(0.357f, 0.749f, 0.600f);      // teal

            _kordIconImage.color = pointerOver ? hoverColor : normalColor;
        }

        private void ApplyKordBreachDisplay()
        {
            string mode = Plugin.KordBreachDisplay.Value;

            if (_kordButton == null)
            {
                if (_bottomApplied || _generatedContent != null || _layoutElement != null)
                    ClearDestroyedBannerState();

                if (Time.unscaledTime < _nextKordSearch)
                    return;

                _nextKordSearch = Time.unscaledTime + 0.5f;
                _kordButton = GameObject.Find(KordBreachPath);
                if (_kordButton == null)
                    return;

                CaptureOriginalBannerState();
            }

            if (mode == "Hidden")
            {
                if (_bottomApplied)
                    RestoreOriginalBanner();
                if (_kordButton.activeSelf)
                {
                    _kordButton.SetActive(false);
                    _hiddenByUs = true;
                }
                return;
            }

            if (mode == "Taskbar")
            {
                GameObject currentTabs = GameObject.Find(TabsPath);

                if (_bottomApplied)
                {
                    bool taskbarWasRecreated = currentTabs != null &&
                        _appliedTabs != currentTabs.transform;
                    bool generatedEntryWasLost = _generatedContent == null ||
                        _generatedButton == null ||
                        _generatedContent.transform.parent != _kordButton.transform ||
                        !_generatedContent.activeSelf || !_generatedButton.activeSelf;

                    if (taskbarWasRecreated || generatedEntryWasLost)
                        RestoreOriginalBanner();
                }

                if (!_bottomApplied && currentTabs != null)
                {
                    try
                    {
                        MoveToTaskbar();
                    }
                    catch
                    {
                        RestoreOriginalBanner();
                        throw;
                    }
                }
                return;
            }

            if (_bottomApplied)
                RestoreOriginalBanner();
            if (_hiddenByUs && !_kordButton.activeSelf)
                _kordButton.SetActive(true);
            _hiddenByUs = false;
        }

        private void CaptureOriginalBannerState()
        {
            _originalParent = _kordButton.transform.parent;
            _originalSiblingIndex = _kordButton.transform.GetSiblingIndex();
            RectTransform rect = _kordButton.GetComponent<RectTransform>();
            if (rect != null)
            {
                _originalLocalScale = rect.localScale;
                _originalLocalRotation = rect.localRotation;
                _originalAnchoredPosition = rect.anchoredPosition;
                _originalSizeDelta = rect.sizeDelta;
                _originalAnchorMin = rect.anchorMin;
                _originalAnchorMax = rect.anchorMax;
                _originalPivot = rect.pivot;
            }
        }

        private void ClearDestroyedBannerState()
        {
            if (_generatedContent != null)
                UnityEngine.Object.Destroy(_generatedContent);
            if (_originalVerticalLayout != null)
                _originalVerticalLayout.enabled = _originalVerticalLayoutEnabled;
            if (_layoutElement != null)
                UnityEngine.Object.Destroy(_layoutElement);

            _generatedContent = null;
            _generatedButton = null;
            _kordIconImage = null;
            _kordToggleAction = null;
            _originalVerticalLayout = null;
            _layoutElement = null;
            _appliedTabs = null;
            _originalParent = null;
            _originalSiblingIndex = -1;
            _originalChildren.Clear();
            _originalChildStates.Clear();
            _bottomApplied = false;
            _hiddenByUs = false;
        }

        private void MoveToTaskbar()
        {
            GameObject tabsObject = GameObject.Find(TabsPath);
            GameObject expansionsEntry = GameObject.Find(ExpansionsEntryPath);
            if (tabsObject == null || expansionsEntry == null ||
                expansionsEntry.transform.parent != tabsObject.transform ||
                !tabsObject.activeInHierarchy || !expansionsEntry.activeInHierarchy)
                return;

            Transform tabs = tabsObject.transform;
            Transform kordTransform = _kordButton.transform;
            if (kordTransform.parent != tabs)
                kordTransform.SetParent(tabs, false);
            kordTransform.SetSiblingIndex(expansionsEntry.transform.GetSiblingIndex());

            _originalChildren.Clear();
            _originalChildStates.Clear();
            for (int i = 0; i < kordTransform.childCount; i++)
            {
                GameObject child = kordTransform.GetChild(i).gameObject;
                _originalChildren.Add(child);
                _originalChildStates.Add(child.activeSelf);
                child.SetActive(false);
            }

            // clones the complete vanilla entry
            _generatedContent = UnityEngine.Object.Instantiate(expansionsEntry, kordTransform, false);
            _generatedContent.name = "KordBreachVanillaTaskbarEntry";
            _generatedContent.SetActive(true);

            _generatedButton = _generatedContent.transform.Find("ExpansionsButton")?.gameObject;
            if (_generatedButton == null)
            {
                Transform found = _generatedContent.transform.Find("Content/ExpansionsButton");
                if (found != null)
                    _generatedButton = found.gameObject;
            }
            if (_generatedButton == null)
            {
                RestoreOriginalBanner();
                return;
            }

            RectTransform rootRect = _kordButton.GetComponent<RectTransform>();
            RectTransform sourceRect = expansionsEntry.GetComponent<RectTransform>();
            float buttonWidth = 178f;
            float buttonHeight = 42f;
            if (sourceRect != null && sourceRect.rect.width > 1f)
            {
                buttonWidth = sourceRect.rect.width;
                buttonHeight = sourceRect.rect.height;
            }

            if (rootRect != null)
            {
                rootRect.localScale = Vector3.one;
                rootRect.localRotation = Quaternion.identity;
                rootRect.anchorMin = new Vector2(0.5f, 0.5f);
                rootRect.anchorMax = new Vector2(0.5f, 0.5f);
                rootRect.pivot = new Vector2(0.5f, 0.5f);
                rootRect.anchoredPosition = Vector2.zero;
                rootRect.sizeDelta = new Vector2(buttonWidth, buttonHeight);
            }

            RectTransform visualRect = _generatedContent.GetComponent<RectTransform>();
            if (visualRect != null)
            {
                visualRect.anchorMin = Vector2.zero;
                visualRect.anchorMax = Vector2.one;
                visualRect.offsetMin = Vector2.zero;
                visualRect.offsetMax = Vector2.zero;
                visualRect.localScale = Vector3.one;
            }

            Toggle clonedToggle = _generatedButton.GetComponent<Toggle>();
            if (clonedToggle != null)
            {
                clonedToggle.onValueChanged.RemoveAllListeners();
                _kordToggleAction = DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(OnKordTaskbarToggleChanged));
                clonedToggle.onValueChanged.AddListener(_kordToggleAction);
            }

            TextMeshProUGUI label = _generatedButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                foreach (Component component in label.GetComponents<Component>())
                {
                    if (component != null && component.GetIl2CppType().Name == "LocalizedText")
                    {
                        Behaviour localizedBehaviour = component.TryCast<Behaviour>();
                        if (localizedBehaviour != null)
                            localizedBehaviour.enabled = false;
                    }
                }
                label.text = "KORD BREACH";
                label.enableWordWrapping = false;
                label.enableAutoSizing = false;
                label.raycastTarget = false;
                label.ForceMeshUpdate();
            }

            float textWidth = label != null ? label.preferredWidth : buttonWidth;

            if (label != null)
            {
                LayoutElement textLayout = label.GetComponent<LayoutElement>();
                if (textLayout != null)
                {
                    textLayout.minWidth = textWidth;
                    textLayout.preferredWidth = textWidth;
                }
            }

            Sprite kordSprite = LoadKordSprite();
            Image buttonBackground = _generatedButton.GetComponent<Image>();
            _kordIconImage = null;
            Image[] childImages = _generatedButton.GetComponentsInChildren<Image>(true);
            foreach (Image candidate in childImages)
            {
                if (candidate != null && candidate.gameObject != _generatedButton)
                {
                    _kordIconImage = candidate;
                    break;
                }
            }

            if (_kordIconImage != null && kordSprite != null)
            {
                _kordIconImage.sprite = kordSprite;
                _kordIconImage.preserveAspect = true;
                _kordIconImage.raycastTarget = false;
                _kordIconImage.color = Color.white;
            }

            if (buttonBackground != null)
                buttonBackground.raycastTarget = true;

            // centers the icon and text inside the button
            HorizontalLayoutGroup horizontalLayout =
                _generatedButton.GetComponent<HorizontalLayoutGroup>();

            if (horizontalLayout != null)
            {
                horizontalLayout.childAlignment = TextAnchor.MiddleCenter;
                horizontalLayout.childControlWidth = false;
                horizontalLayout.childControlHeight = false;
                horizontalLayout.childForceExpandWidth = false;
                horizontalLayout.childForceExpandHeight = false;
                horizontalLayout.spacing = 15f;
            }

            _originalVerticalLayout = _kordButton.GetComponent<VerticalLayoutGroup>();
            if (_originalVerticalLayout != null)
            {
                _originalVerticalLayoutEnabled = _originalVerticalLayout.enabled;
                _originalVerticalLayout.enabled = false;
            }

            _layoutElement = _kordButton.GetComponent<LayoutElement>();
            if (_layoutElement == null)
                _layoutElement = _kordButton.AddComponent<LayoutElement>();
            float iconWidth = 24f;
            float spacing = 8f;
            float padding = 18f;

            float requiredWidth = textWidth + iconWidth + spacing + padding;

            _layoutElement.minWidth = requiredWidth;
            _layoutElement.preferredWidth = requiredWidth;
            _layoutElement.minHeight = buttonHeight;
            _layoutElement.preferredHeight = buttonHeight;
            _layoutElement.flexibleWidth = 0f;

            LayoutElement clonedButtonLayout = _generatedButton.GetComponent<LayoutElement>();
            if (clonedButtonLayout != null)
            {
                clonedButtonLayout.minWidth = requiredWidth;
                clonedButtonLayout.preferredWidth = requiredWidth;
                clonedButtonLayout.flexibleWidth = 0f;
            }

            _hiddenByUs = false;
            if (!_kordButton.activeSelf)
                _kordButton.SetActive(true);

            // commit state only after the generated vanilla entry is complete
            _appliedTabs = tabs;
            _bottomApplied = true;
        }

        private void OnKordTaskbarToggleChanged(bool value)
        {
            if (!value || _kordButton == null || !_kordButton.activeInHierarchy)
                return;

            EFT.UI.SeasonWidget seasonWidget = _kordButton.GetComponent<EFT.UI.SeasonWidget>();
            if (seasonWidget == null)
                return;

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null)
            {
                PointerEventData pointerData = new PointerEventData(eventSystem);
                seasonWidget.OnPointerClick(pointerData);

                if (_generatedButton != null)
                {
                    Toggle clonedToggle = _generatedButton.GetComponent<Toggle>();
                    if (clonedToggle != null)
                        clonedToggle.SetIsOnWithoutNotify(false);

                    ExecuteEvents.Execute(
                        _generatedButton,
                        pointerData,
                        ExecuteEvents.pointerExitHandler);
                }
            }
        }

        private static Sprite LoadKordSprite()
        {
            try
            {
                using (var stream = typeof(Plugin).Assembly.GetManifestResourceStream("desze.UICleanup.kord_breach_icon.png"))
                {
                    if (stream == null)
                        return null;
                    byte[] bytes = new byte[(int)stream.Length];
                    stream.ReadExactly(bytes);
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(texture, bytes, false))
                    {
                        UnityEngine.Object.Destroy(texture);
                        return null;
                    }
                    Color[] sourcePixels = texture.GetPixels();
                    for (int i = 0; i < sourcePixels.Length; i++)
                        sourcePixels[i] = new Color(1f, 1f, 1f, sourcePixels[i].a);
                    texture.SetPixels(sourcePixels);
                    texture.Apply(false, false);
                    texture.name = "desze.UICleanup.KordBreachIconWhite";
                    texture.wrapMode = TextureWrapMode.Clamp;
                    return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void RestoreOriginalBanner()
        {
            if (_kordButton == null)
                return;

            Transform transform = _kordButton.transform;
            if (_originalParent != null)
            {
                transform.SetParent(_originalParent, false);
                int maxIndex = _originalParent.childCount - 1;
                transform.SetSiblingIndex(Math.Max(0, Math.Min(_originalSiblingIndex, maxIndex)));
            }

            RectTransform rect = _kordButton.GetComponent<RectTransform>();
            if (rect != null)
            {
                rect.localScale = _originalLocalScale;
                rect.localRotation = _originalLocalRotation;
                rect.anchorMin = _originalAnchorMin;
                rect.anchorMax = _originalAnchorMax;
                rect.pivot = _originalPivot;
                rect.anchoredPosition = _originalAnchoredPosition;
                rect.sizeDelta = _originalSizeDelta;
            }

            for (int i = 0; i < _originalChildren.Count; i++)
            {
                if (_originalChildren[i] != null)
                    _originalChildren[i].SetActive(_originalChildStates[i]);
            }

            if (_generatedContent != null)
                UnityEngine.Object.Destroy(_generatedContent);
            if (_originalVerticalLayout != null)
                _originalVerticalLayout.enabled = _originalVerticalLayoutEnabled;
            if (_layoutElement != null)
                UnityEngine.Object.Destroy(_layoutElement);
            _generatedContent = null;
            _generatedButton = null;
            _kordIconImage = null;
            _kordToggleAction = null;
            _originalVerticalLayout = null;
            _layoutElement = null;
            _appliedTabs = null;
            _originalChildren.Clear();
            _originalChildStates.Clear();
            _bottomApplied = false;
        }

        private bool ShouldHideWatermark()
        {
            bool hideInMenu = Plugin.HideWatermarkMenu.Value;
            bool hideInRaid = Plugin.HideWatermarkRaid.Value;
            if (hideInMenu == hideInRaid)
                return hideInMenu;

            if (Time.unscaledTime >= _nextSceneCheck)
            {
                _nextSceneCheck = Time.unscaledTime + SceneCheckInterval;
                _inMenu = SceneManager.GetSceneByName(MenuSceneName).isLoaded;
            }
            return _inMenu ? hideInMenu : hideInRaid;
        }
    }
}
