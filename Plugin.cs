#region UI Cleanup

// hi! :3

namespace desze.UICleanup
{
    using System;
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

    internal sealed class ConfigurationManagerAttributes
    {
        public Action<ConfigEntryBase> CustomDrawer;
        public bool? HideSettingName;
        public bool? HideDefaultButton;
        public int? Order;
    }

    [BepInPlugin("com.desze.uicleanup", "desze ⁺ ₊ ˚.⋆ UI Cleanup", "1.5.1")]
    public class Plugin : BasePlugin
    {
        internal static BepInEx.Logging.ManualLogSource Logger;
        internal static ConfigEntry<bool> SkipProfileSelection;
        internal static ConfigEntry<bool> HideExpansions;
        internal static ConfigEntry<bool> HideExpansionsBadge;
        internal static ConfigEntry<bool> HideStashLinesButton;
        internal static ConfigEntry<bool> HidePveZone;
        internal static ConfigEntry<bool> ShowTarcoins;
        internal static ConfigEntry<bool> HideSurvey;
        internal static ConfigEntry<bool> HideWatermarkMenu;
        internal static ConfigEntry<bool> HideWatermarkRaid;
        internal static ConfigEntry<string> SeasonDisplay;

        internal static ConfigEntry<bool> CompactTaskbar;
        internal static ConfigEntry<string> TaskbarOrder;

        private static void DrawOrderReset(ConfigEntryBase entry)
        {
            if (GUILayout.Button("Reset to default order", Array.Empty<GUILayoutOption>()))
                entry.BoxedValue = entry.DefaultValue;
        }

        public override void Load()
        {
            Logger = Log;
            CompactTaskbar = Config.Bind("Taskbar", "Compact Taskbar", false,
                new ConfigDescription("Enable to show only the icons on taskbar buttons.", null,
                    new ConfigurationManagerAttributes { Order = 40}));
            HideExpansionsBadge = Config.Bind("Taskbar", "Expansions Notification Badge", true,
                new ConfigDescription("Enable to hide the notification above the taskbar Expansions button. The button stays usable.", null,
                    new ConfigurationManagerAttributes { Order = 30 }));
            ShowTarcoins = Config.Bind("Taskbar", "Show Tarcoin Balance", true,
                new ConfigDescription("Enable to show your Tarcoin balance on top of the taskbar Expansions button.", null,
                    new ConfigurationManagerAttributes { Order = 25 }));
            HideSurvey = Config.Bind("Taskbar", "Survey", true,
                new ConfigDescription("Enable to hide the Survey button.", null,
                    new ConfigurationManagerAttributes { Order = 20 }));
            TaskbarOrder = Config.Bind("Taskbar", "Custom Taskbar Order", "Default",
                new ConfigDescription("Hold Left CTRL and drag the taskbar buttons to reorder them.", null,
                    new ConfigurationManagerAttributes { CustomDrawer = DrawOrderReset, HideSettingName = true, HideDefaultButton = true, Order = 10 }));

            SkipProfileSelection = Config.Bind("General", "Skip Profile Selection", true,
                new ConfigDescription("Automatically select your PvE profile at startup. Hold Left Shift while loading to choose manually, or disable this option.", null,
                    new ConfigurationManagerAttributes { Order = 50 }));
            HideExpansions = Config.Bind("General", "Expansions", true,
                new ConfigDescription("Enable to hide the Expansions button on the bottom left.", null,
                    new ConfigurationManagerAttributes { Order = 20 }));
            HideStashLinesButton = Config.Bind("General", "Buy Stash Lines", true,
                new ConfigDescription("Enable to hide the button for purchasing additional stash lines in the inventory.", null,
                    new ConfigurationManagerAttributes { Order = 10 }));
            HidePveZone = Config.Bind("General", "PVE Zone", true,
                new ConfigDescription("Enable to hide the PVE Zone button on the bottom right.", null,
                    new ConfigurationManagerAttributes { Order = 30 }));
            SeasonDisplay = Config.Bind("General", "Season Banner", "Taskbar",
                new ConfigDescription("'Default' keeps the original center banner; 'Hidden' hides the banner; 'Taskbar' moves it to a button in the taskbar at the bottom of the screen.",
                    new AcceptableValueList<string>("Default", "Hidden", "Taskbar"),
                    new ConfigurationManagerAttributes { Order = 40 }));

            HideWatermarkMenu = Config.Bind("Watermark", "Main Menu", true,
                new ConfigDescription("Enable to hide the version watermark while in the main menu.", null,
                    new ConfigurationManagerAttributes { Order = 20 }));
            HideWatermarkRaid = Config.Bind("Watermark", "In Raid", true,
                new ConfigDescription("Enable to hide the version watermark while in a raid.", null,
                    new ConfigurationManagerAttributes { Order = 10 }));

            ClassInjector.RegisterTypeInIl2Cpp<HideRunner>();

            var go = new GameObject("desze.UICleanup");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<HideRunner>();

            try
            {
                HarmonyLib.Harmony.CreateAndPatchAll(typeof(ProfileSelectionPatch), "com.desze.uicleanup.profile");
            }
            catch (Exception ex)
            {
                Log.LogError("Could not enable automatic PvE selection. " + ex);
            }

            try
            {
                HarmonyLib.Harmony.CreateAndPatchAll(typeof(SeasonRefreshPatch), "com.desze.uicleanup.banner");
            }
            catch (Exception ex)
            {
                Log.LogWarning("Season refresh hook unavailable. Falling back to menu visibility checks. " + ex);
            }
        }
    }

    // remember when Tarkov refreshes the banner, but let the season mod finish its changes first
    [HarmonyLib.HarmonyPatch(typeof(EFT.UI.MenuScreen), "RefreshSeasonWidget")]
    internal static class SeasonRefreshPatch
    {
        internal static GameObject PendingMenu;

        [HarmonyLib.HarmonyPostfix]
        private static void Postfix(EFT.UI.MenuScreen __instance)
        {
            if (__instance != null)
                PendingMenu = __instance.gameObject;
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

        internal GameObject Current => _object;

        public void Apply(bool hide, float now, bool allowSearch = true, bool keepAlive = false)
        {
            if (_object == null)
            {
                _hiddenByUs = false;
                if ((!hide && !keepAlive) || !allowSearch || now < _nextSearch)
                    return;

                _nextSearch = now + _searchInterval;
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
        // spacing between icon and label, measured in uGUI
        // '8' roughly matches the vanilla spacing between icon and label
        private const float KordIconSpacing = 8f;
        private const float UntarIconSpacing = 8f;

        private const string MenuSceneName = "MenuUIScene";
        private const float SceneCheckInterval = 0.25f;
        private const string MenuPath = "Common UI/Common UI/MenuScreen";
        private const string TabsPath = "Preloader UI/Preloader UI/BottomPanel/Content/TaskBar/Tabs";
        private const string UntarName = "SeasonWidget_Season2(Clone)";
        private const string KordName = "SeasonsButton";

        private static readonly HideTarget Expansions = new HideTarget("Common UI/Common UI/MenuScreen/ToggleShopButton", 1f);
        private static readonly HideTarget ExpansionsBadge = new HideTarget(
            TabsPath + "/Expansions/NewInformation/NewNodes/NewOfferLabelContainer", 0.5f);
        private static readonly HideTarget StashLinesButton = new HideTarget(
            "Common UI/Common UI/InventoryScreen/Items Panel/Stash Panel/Simple Panel/TopPanel/ExternalObtainButton", 0.5f);
        private static readonly HideTarget PveZone = new HideTarget("Common UI/Common UI/MenuScreen/ChangeGameModeButton", 1f);
        private static readonly HideTarget Survey = new HideTarget("Preloader UI/Preloader UI/BottomPanel/Content/TaskBar/Tabs/News/NewsButton", 1f);
        private static readonly HideTarget Watermark = new HideTarget("AlphaLabel", 2f);

        // leave both banners in the main menu so the mod can switch between them
        private sealed class BannerMask
        {
            private CanvasGroup _group;
            private bool _added;
            private float _alpha;
            private bool _raycasts;

            public void Set(GameObject banner)
            {
                if (_group != null && _group.gameObject != banner)
                    Clear();
                if (banner == null)
                    return;
                if (_group == null)
                {
                    _group = banner.GetComponent<CanvasGroup>();
                    _added = _group == null;
                    if (_added)
                        _group = banner.AddComponent<CanvasGroup>();
                    _alpha = _group.alpha;
                    _raycasts = _group.blocksRaycasts;
                }
                if (_group.alpha != 0f) _group.alpha = 0f;
                if (_group.blocksRaycasts) _group.blocksRaycasts = false;
                // make the banner invisible and let mouse clicks pass through it
            }

            public void Clear()
            {
                if (_group != null)
                {
                    _group.alpha = _alpha;
                    _group.blocksRaycasts = _raycasts;
                    if (_added)
                        UnityEngine.Object.Destroy(_group);
                }
                _group = null;
            }
        }

        private readonly BannerMask _kordMask = new BannerMask();
        private readonly BannerMask _untarMask = new BannerMask();
        private GameObject _menu, _seasonButton, _template;
        private Sprite _untarSprite, _kordSprite;
        private string _mode;
        private float _nextCheck, _nextWarning;
        private bool _isUntar;
        private GameObject _generatedContent;
        private GameObject _generatedButton;
        private Transform _appliedTabs;
        private Image _seasonIcon;
        private UnityAction<bool> _seasonAction;
        private bool _inMenu;
        private float _nextSceneCheck, _nextFallbackSearch, _nextBannerAudit;
        private RectTransform _buttonRect;
        private Transform _bannerParent;
        private GameObject _kordBanner, _untarBanner;
        private int _bannerChildCount = -1;
        private bool _menuWasVisible;
        private float _retryBannerAt;

        private readonly TaskbarLayout _taskbar = new TaskbarLayout();

        public HideRunner(IntPtr ptr) : base(ptr) { }

        private void Update()
        {
            _taskbar.HandleDrag(TabsPath, _generatedContent);
            ProfileSelectionPatch.Tick();
            float now = Time.unscaledTime;
            if (now >= _nextSceneCheck)
            {
                _nextSceneCheck = now + SceneCheckInterval;
                _inMenu = SceneManager.GetSceneByName(MenuSceneName).isLoaded;
            }

            string mode = Plugin.SeasonDisplay.Value;
            bool search = _inMenu || now >= _nextFallbackSearch || _mode != mode;
            // keep the original balance label running even when its menu shortcut is invisible
            bool coins = Plugin.ShowTarcoins.Value;
            bool hideShop = Plugin.HideExpansions.Value;
            Expansions.Apply(hideShop && !coins, now, search, coins);
            if (coins && hideShop) _shopMask.Set(Expansions.Current);
            else _shopMask.Clear();
            ExpansionsBadge.Apply(Plugin.HideExpansionsBadge.Value, now, search);
            StashLinesButton.Apply(Plugin.HideStashLinesButton.Value, now, search);
            PveZone.Apply(Plugin.HidePveZone.Value, now, search);
            Survey.Apply(Plugin.HideSurvey.Value, now, search);
            Watermark.Apply(_inMenu ? Plugin.HideWatermarkMenu.Value : Plugin.HideWatermarkRaid.Value, now);
            UpdateCoins(now, search);
            if (_mode == mode && now < _nextCheck)
                return;
            _mode = mode;
            _nextCheck = now + 0.2f;
            if (!_inMenu && search) _nextFallbackSearch = now + 4f;
            RefreshSeasonAndTaskbar(now, search);
        }

        private void RefreshSeasonAndTaskbar(float now, bool search)
        {
            try
            {
                ApplySeasonDisplay(now, search);
            }
            catch (Exception ex)
            {
                ResetDisplay();
                _retryBannerAt = _nextCheck = now + 2f;
                if (Time.unscaledTime >= _nextWarning)
                {
                    _nextWarning = Time.unscaledTime + 30f;
                    Debug.LogWarning("[UI Cleanup] Season button setup failed. " + ex);
                }
            }
            _taskbar.Refresh(TabsPath, _generatedContent, search);
        }

        #region Tarcoin taskbar badge

        private readonly BannerMask _shopMask = new BannerMask();
        private RectTransform _coinBadge;
        private TextMeshProUGUI _coinText, _balanceLabel;
        private GameObject _balanceShop;
        private Transform _coinEntry;
        private float _coinCheck, _coinAudit, _coinWarning;
        private string _lastAmount;

        // only accept a whole balance. Ignore TMP formatting, sprite tags and thousands separators
        private static string ReadAmount(TextMeshProUGUI label)
        {
            if (label == null || !label.enabled || !label.gameObject.activeSelf) return null;
            string value = label.text;
            if (string.IsNullOrWhiteSpace(value)) return null;
            if (value.Contains("<"))
                value = System.Text.RegularExpressions.Regex.Replace(value, "<[^>]*>", "");
            value = value.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(value,
                @"^(?:[0-9]+|[0-9]{1,3}(?:[.,'\s][0-9]{3})+)$")) return null;
            return System.Text.RegularExpressions.Regex.Replace(value, "[^0-9]", "");
        }

        private static TextMeshProUGUI FindBalance(GameObject shop)
        {
            TextMeshProUGUI only = null, named = null;
            int valid = 0, matches = 0;
            foreach (var label in shop.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (ReadAmount(label) == null) continue;
                bool currency = false;
                Transform item = label.transform;
                while (item != null && item != shop.transform)
                {
                    if (!item.gameObject.activeSelf) break;
                    string name = item.name.ToLowerInvariant();
                    currency |= name.Contains("coin") || name.Contains("balance") ||
                                name.Contains("currency") || name.Contains("wallet");
                    item = item.parent;
                }
                if (item != shop.transform) continue;
                only = label;
                valid++;
                if (currency) { named = label; matches++; }
            }
            if (matches == 1) return named;
            return valid == 1 ? only : null;
        }

        private const float CoinGlow = 4f;
        private Image _coinBackground;
        private Sprite _coinSprite;
        private Vector2 _coinSpriteSize;

        private void FitCoinBackground(Vector2 size)
        {
            if (_coinSprite == null || _coinSpriteSize != size)
            {
                const float radius = 1.6f;
                float fullWidth = size.x + 2f * CoinGlow;
                float fullHeight = size.y + CoinGlow;
                int width = Mathf.CeilToInt(fullWidth * 3f);
                int height = Mathf.CeilToInt(fullHeight * 3f);
                var pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                {
                    float py = (y + 0.5f) * fullHeight / height;
                    for (int x = 0; x < width; x++)
                    {
                        float px = (x + 0.5f) * fullWidth / width - CoinGlow;
                        float dx = Math.Max(0f, Math.Abs(px - size.x * 0.5f) - size.x * 0.5f + radius);
                        float dy = Math.Max(0f, Math.Abs(py - size.y * 0.5f) - size.y * 0.5f + radius);
                        float distance = (float)Math.Sqrt(dx * dx + dy * dy) - radius;
                        float fill = Math.Clamp(0.5f - distance * 2f, 0f, 1f);
                        float fade = Math.Clamp(1f - distance / CoinGlow, 0f, 1f);
                        float glow = 0.32f * fade * fade * Math.Min(1f, py / radius);
                        pixels[y * width + x] = new Color(1f, 0.81f, 0.09f, fill + (1f - fill) * glow);
                    }
                }

                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                var previous = _coinSprite;
                _coinSprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
                _coinSpriteSize = size;
                _coinBackground.sprite = _coinSprite;
                ReleaseSprite(previous);
            }
            else if (_coinBackground.sprite != _coinSprite)
                _coinBackground.sprite = _coinSprite;
        }

        private static RectTransform CoinLayer(Transform parent, string name, float spread)
        {
            var layer = new GameObject(name);
            var rect = layer.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-spread, 0f);
            rect.offsetMax = new Vector2(spread, spread);
            return rect;
        }

        private void CreateCoinBadge(Transform entry)
        {
            var root = new GameObject("UICleanupTarcoins");
            root.SetActive(false);
            _coinBadge = root.AddComponent<RectTransform>();
            root.AddComponent<LayoutElement>().ignoreLayout = true;
            _coinBadge.SetParent(entry, false);
            _coinBadge.anchorMin = _coinBadge.anchorMax = Vector2.one;
            _coinBadge.pivot = new Vector2(1f, 0f);

            var background = CoinLayer(_coinBadge, "Gold", CoinGlow);
            _coinBackground = background.gameObject.AddComponent<Image>();
            _coinBackground.raycastTarget = false;
            var textRect = CoinLayer(_coinBadge, "Balance", 0f);
            _coinText = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            _coinText.font = _balanceLabel.font;
            _coinText.raycastTarget = false;
            _coinText.alignment = TextAlignmentOptions.Center;
            _coinText.color = new Color(0.08f, 0.055f, 0.01f);
            _coinText.enableWordWrapping = false;
            _coinText.enableAutoSizing = true;
            _coinText.fontSizeMin = 4f;
            _lastAmount = null;
        }

        private void RemoveCoinBadge()
        {
            if (_coinBadge != null)
            {
                _coinBadge.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_coinBadge.gameObject);
            }
            _coinBackground = null;
            _coinBadge = null;
            _coinText = null;
            _coinEntry = null;
            _lastAmount = null;
        }

        private void UpdateCoins(float now, bool search)
        {
            if (!Plugin.ShowTarcoins.Value)
            {
                if (_coinBadge != null) RemoveCoinBadge();
                _balanceLabel = null;
                _balanceShop = null;
                return;
            }
            if (now < _coinCheck) return;
            _coinCheck = now + 0.4f;
            try
            {
                var shop = Expansions.Current;
                if (shop == null || !shop.activeSelf)
                {
                    if (_coinBadge != null) _coinBadge.gameObject.SetActive(false);
                    return;
                }
                if (_balanceShop != shop || _balanceLabel == null || now >= _coinAudit ||
                    !_balanceLabel.transform.IsChildOf(shop.transform))
                {
                    _balanceShop = shop;
                    _balanceLabel = FindBalance(shop);
                    _coinAudit = now + 3f;
                }
                string amount = ReadAmount(_balanceLabel);
                if (amount == null)
                {
                    if (_coinBadge != null) _coinBadge.gameObject.SetActive(false);
                    _balanceLabel = null;
                    if (now >= _coinWarning && shop.activeInHierarchy)
                    {
                        _coinWarning = now + 60f;
                        Plugin.Logger.LogWarning("Could not identify a unique Tarcoin balance under ToggleShopButton.");
                        foreach (var t in shop.GetComponentsInChildren<TextMeshProUGUI>(true))
                            if (t != null) Plugin.Logger.LogInfo("Shop label: " + t.name + ", numeric: " + (ReadAmount(t) != null));
                    }
                    return;
                }
                if (_coinEntry == null || !_coinEntry.gameObject.activeInHierarchy)
                {
                    if (!search) return;
                    var entry = GameObject.Find(TabsPath + "/Expansions");
                    if (entry == null) return;
                    if (_coinEntry != entry.transform) RemoveCoinBadge();
                    _coinEntry = entry.transform;
                }
                if (_coinBadge == null) CreateCoinBadge(_coinEntry);
                bool small = Plugin.CompactTaskbar.Value;
                float height = small ? 11f : 18f;
                float width = Mathf.Clamp(5f + height * 0.58f * amount.Length, height, small ? 42f : 110f);
                var size = new Vector2(width, height);
                if (_coinBadge.sizeDelta != size) _coinBadge.sizeDelta = size;
                FitCoinBackground(size);
                // stack above the original notification if the player wants both
                var offer = _coinEntry.Find("NewInformation/NewNodes/NewOfferLabelContainer");
                bool showOffer = offer != null && offer.gameObject.activeInHierarchy;
                var offset = new Vector2(0f, showOffer ? (small ? 17f : 26f) : 2f);
                if (_coinBadge.anchoredPosition != offset) _coinBadge.anchoredPosition = offset;
                if (_coinText.fontSizeMax != height) _coinText.fontSizeMax = height;
                if (_lastAmount != amount) { _coinText.text = amount; _lastAmount = amount; }
                if (!_coinBadge.gameObject.activeSelf) _coinBadge.gameObject.SetActive(true);
            }
            catch (Exception ex)
            {
                RemoveCoinBadge();
                _coinCheck = now + 10f;
                Plugin.Logger.LogWarning("Could not draw the Tarcoin badge. " + ex);
            }
        }

        #endregion

        private void KeepBannersHidden()
        {
            var refreshed = SeasonRefreshPatch.PendingMenu;
            SeasonRefreshPatch.PendingMenu = null;
            if (_mode != "Taskbar" && _mode != "Hidden")
            {
                _menuWasVisible = false;
                return;
            }

            // a rebuilt menu can appear before the next scheduled search
            bool menuChanged = refreshed != null && refreshed.activeInHierarchy && refreshed != _menu;
            if (menuChanged)
            {
                ResetDisplay();
                _menu = refreshed;
            }
            if (_menu == null || !_menu.activeInHierarchy)
            {
                _menuWasVisible = false;
                return;
            }

            // rescan immediately on return or replacement, even if the number of children stayed the same
            bool bannerJustActivated = _seasonButton == null &&
                ((_kordBanner != null && _kordBanner.activeSelf) ||
                 (_untarBanner != null && _untarBanner.activeSelf));
            bool rescan = bannerJustActivated || !_menuWasVisible || menuChanged || refreshed == _menu ||
                _bannerParent == null || _bannerParent.childCount != _bannerChildCount ||
                (!ReferenceEquals(_kordBanner, null) && _kordBanner == null) ||
                (!ReferenceEquals(_untarBanner, null) && _untarBanner == null);
            _menuWasVisible = true;
            if (rescan)
            {
                _nextBannerAudit = 0f;
                RefreshSeasonAndTaskbar(Time.unscaledTime, true);
            }

            // keep the original shortcut available if the taskbar button couldn't be created
            if (_mode == "Taskbar" && _generatedButton == null) return;

            // a fade or a season switch can make either banner visible between the slower layout checks
            if (_kordBanner != null && _kordBanner.activeSelf) _kordMask.Set(_kordBanner);
            if (_untarBanner != null && _untarBanner.activeSelf) _untarMask.Set(_untarBanner);
        }

        private void LateUpdate()
        {
            // hidden mode has no taskbar icon, so check the banners before returning early
            if (Time.unscaledTime >= _retryBannerAt)
            {
                try
                {
                    KeepBannersHidden();
                }
                catch (Exception ex)
                {
                    _retryBannerAt = Time.unscaledTime + 2f;
                    Debug.LogWarning("[UI Cleanup] Could not refresh season visibility. " + ex);
                }
            }

            if (_generatedButton == null || _seasonIcon == null ||
                !_generatedButton.activeInHierarchy || !_seasonIcon.enabled)
                return;

            bool pointerOver = _buttonRect != null &&
                RectTransformUtility.RectangleContainsScreenPoint(_buttonRect, Input.mousePosition);

            Color hoverColor = new Color(0f, 0f, 0f);                   // black
            Color kordColor = new Color(0.357f, 0.749f, 0.600f);        // teal
            Color untarColor = new Color(0.255f, 0.533f, 0.737f);       // blue

            Color normalColor = _isUntar ? untarColor : kordColor;

            _seasonIcon.color = pointerOver ? hoverColor : normalColor;
        }

        private void ResetDisplay()
        {
            RemoveEntry();
            _kordMask.Clear();
            _untarMask.Clear();
            _seasonButton = null;
        }

        private void RemoveEntry()
        {
            if (_generatedContent != null)
            {
                _generatedContent.SetActive(false);
                UnityEngine.Object.Destroy(_generatedContent);
            }
            _generatedContent = null;
            _generatedButton = null;
            _buttonRect = null;
            _seasonIcon = null;
            _seasonAction = null;
            _appliedTabs = null;
            _template = null;
        }

        private void FindBanners(Transform menu, float now)
        {
            int count = menu.childCount;
            bool same = _bannerParent == menu && _bannerChildCount == count;
            // reuse the saved banners only while they still exist under the same menu
            if (same && now < _nextBannerAudit &&
                (ReferenceEquals(_kordBanner, null) || (_kordBanner != null && _kordBanner.transform.parent == menu)) &&
                (ReferenceEquals(_untarBanner, null) || (_untarBanner != null && _untarBanner.transform.parent == menu)))
                return;

            _bannerParent = menu;
            _bannerChildCount = count;
            _nextBannerAudit = now + 2f;
            _kordBanner = _untarBanner = null;
            bool duplicate = false;
            for (int i = 0; i < count; ++i)
            {
                var child = menu.GetChild(i).gameObject;
                string name = child.name;
                if (name == KordName)
                {
                    duplicate |= _kordBanner != null;
                    if (_kordBanner == null || child.activeSelf) _kordBanner = child;
                }
                else if (name == UntarName)
                {
                    duplicate |= _untarBanner != null;
                    if (_untarBanner == null || child.activeSelf) _untarBanner = child;
                }
            }
            if (duplicate || (_kordBanner == null && _untarBanner == null)) _nextBannerAudit = now;
        }

        private void ApplySeasonDisplay(float now, bool search)
        {
            if (_mode == "Default")
            {
                ResetDisplay();
                return;
            }

            if (search && (_menu == null || !_menu.activeInHierarchy))
            {
                var live = GameObject.Find(MenuPath);
                if (live != null && live != _menu)
                {
                    ResetDisplay();
                    _menu = live;
                }
            }
            if (_menu == null)
            {
                ResetDisplay();
                return;
            }

            FindBanners(_menu.transform, now);
            GameObject kord = _kordBanner != null && _kordBanner.activeSelf ? _kordBanner : null;
            GameObject untar = _untarBanner != null && _untarBanner.activeSelf ? _untarBanner : null;
            GameObject selected = untar != null ? untar : kord;
            if (selected == null && !_menu.activeInHierarchy && _seasonButton != null)
                selected = _seasonButton;
            if (selected == null)
            {
                ResetDisplay();
                return;
            }

            bool isUntar = untar != null || (kord == null && _isUntar);
            if (_seasonButton != selected || _isUntar != isUntar)
            {
                RemoveEntry();
                _seasonButton = selected;
                _isUntar = isUntar;
            }

            if (_mode == "Hidden")
                RemoveEntry();
            else
            {
                if (search && (_appliedTabs == null || !_appliedTabs.gameObject.activeInHierarchy))
                {
                    var liveTabs = GameObject.Find(TabsPath);
                    if (liveTabs != null && _appliedTabs != liveTabs.transform)
                    {
                        RemoveEntry();
                        _appliedTabs = liveTabs.transform;
                    }
                }
                Transform tabs = _appliedTabs;
                if (tabs != null && tabs.gameObject.activeInHierarchy)
                {
                    Transform entry = tabs.Find("Expansions");
                    if (_generatedContent == null || _generatedButton == null ||
                        _generatedContent.transform.parent != tabs ||
                        !_generatedButton.activeInHierarchy || _template == null ||
                        entry != _template.transform)
                    {
                        RemoveEntry();
                        if (entry != null && entry.gameObject.activeInHierarchy)
                        {
                            var source = entry.GetComponent<RectTransform>();
                            var button = entry.Find("ExpansionsButton") ?? entry.Find("Content/ExpansionsButton");
                            if (source != null && source.rect.width > 1f && source.rect.height > 1f &&
                                button != null && button.gameObject.activeInHierarchy)
                                CreateEntry(tabs, entry.gameObject, source.rect.height);
                        }
                    }
                }
                // keep the vanilla banner available if the taskbar button isn't ready yet
                if (_generatedButton == null)
                {
                    _kordMask.Clear();
                    _untarMask.Clear();
                    return;
                }
            }

            _kordMask.Set(kord);
            _untarMask.Set(untar);
        }

        private void CreateEntry(Transform tabs, GameObject expansionsEntry, float buttonHeight)
        {
            // restore the full button widths before copying Expansions so the new season button gets its label even in compact mode
            _taskbar.RestoreWidths();
            _generatedContent = UnityEngine.Object.Instantiate(expansionsEntry, tabs, false);
            _generatedContent.name = "UICleanupSeasonEntry";
            // only the real Expansions button should display the balance
            var copiedBalance = _generatedContent.transform.Find("UICleanupTarcoins");
            if (copiedBalance != null)
            {
                copiedBalance.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(copiedBalance.gameObject);
            }
            _generatedContent.transform.SetSiblingIndex(expansionsEntry.transform.GetSiblingIndex());
            _generatedContent.SetActive(true);
            var inner = _generatedContent.transform.Find("ExpansionsButton") ??
                _generatedContent.transform.Find("Content/ExpansionsButton");
            if (inner == null)
                throw new InvalidOperationException("Missing ExpansionsButton.");
            _generatedButton = inner.gameObject;
            _buttonRect = inner.GetComponent<RectTransform>();
            Toggle clonedToggle = _generatedButton.GetComponent<Toggle>();
            if (clonedToggle == null)
                throw new InvalidOperationException("Missing season toggle.");
            // allow the button to switch off after opening the season page so the next click also works
            var entryGroup = _generatedContent.GetComponent<ToggleGroup>();
            if (entryGroup == null)
                entryGroup = _generatedContent.AddComponent<ToggleGroup>();
            entryGroup.allowSwitchOff = true;
            clonedToggle.onValueChanged.RemoveAllListeners();
            if (clonedToggle.group != entryGroup)
                clonedToggle.group = entryGroup;
            clonedToggle.SetIsOnWithoutNotify(false);
            _seasonAction = DelegateSupport.ConvertDelegate<UnityAction<bool>>(new Action<bool>(OnSeasonToggleChanged));
            clonedToggle.onValueChanged.AddListener(_seasonAction);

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
                label.text = _isUntar ? "UNTAR CONTROL" : "KORD BREACH";
                label.enableWordWrapping = false;
                label.enableAutoSizing = false;
                label.raycastTarget = false;
                label.ForceMeshUpdate();
            }

            if (label == null || label.preferredWidth <= 0f)
                throw new InvalidOperationException("Season label is unavailable.");
            float textWidth = label.preferredWidth;
            label.GetComponent<RectTransform>().SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);
            LayoutElement textLayout = label.GetComponent<LayoutElement>();
            if (textLayout != null)
            {
                textLayout.minWidth = textWidth;
                textLayout.preferredWidth = textWidth;
            }

            if (_isUntar && _untarSprite == null)
                _untarSprite = LoadSprite("untar_control_icon.png");
            if (!_isUntar && _kordSprite == null)
                _kordSprite = LoadSprite("kord_breach_icon.png");
            Sprite icon = _isUntar ? _untarSprite : _kordSprite;
            Image buttonBackground = _generatedButton.GetComponent<Image>();
            _seasonIcon = null;
            Image[] childImages = _generatedButton.GetComponentsInChildren<Image>(true);
            foreach (Image candidate in childImages)
            {
                if (candidate != null && candidate.gameObject != _generatedButton)
                {
                    _seasonIcon = candidate;
                    break;
                }
            }

            if (_seasonIcon == null || icon == null)
                throw new InvalidOperationException("Missing season icon.");
            _seasonIcon.sprite = icon;
            _seasonIcon.preserveAspect = true;
            _seasonIcon.raycastTarget = false;
            _seasonIcon.color = Color.white;

            if (buttonBackground != null)
                buttonBackground.raycastTarget = true;

            float spacing = _isUntar ? UntarIconSpacing : KordIconSpacing;
            // center the icon and label as a pair
            HorizontalLayoutGroup horizontalLayout =
                _generatedButton.GetComponent<HorizontalLayoutGroup>();

            if (horizontalLayout != null)
            {
                horizontalLayout.childAlignment = TextAnchor.MiddleCenter;
                horizontalLayout.childControlWidth = false;
                horizontalLayout.childControlHeight = false;
                horizontalLayout.childForceExpandWidth = false;
                horizontalLayout.childForceExpandHeight = false;
                horizontalLayout.spacing = spacing;
            }

            var entryLayout = _generatedContent.GetComponent<LayoutElement>();
            if (entryLayout == null)
                entryLayout = _generatedContent.AddComponent<LayoutElement>();
            entryLayout.ignoreLayout = false;
            float iconWidth = 24f;
            // add a lil extra room around the icon and label, separate from the gap between them
            float padding = 11f;

            float requiredWidth = textWidth + iconWidth + spacing + padding;

            entryLayout.minWidth = requiredWidth;
            entryLayout.preferredWidth = requiredWidth;
            entryLayout.minHeight = buttonHeight;
            entryLayout.preferredHeight = buttonHeight;
            entryLayout.flexibleWidth = 0f;

            LayoutElement clonedButtonLayout = _generatedButton.GetComponent<LayoutElement>();
            if (clonedButtonLayout != null)
            {
                clonedButtonLayout.minWidth = requiredWidth;
                clonedButtonLayout.preferredWidth = requiredWidth;
                clonedButtonLayout.flexibleWidth = 0f;
            }

            var rect = _generatedContent.GetComponent<RectTransform>();
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, requiredWidth);
            // hide the notification copied from Expansions
            var copiedNotifications = _generatedContent.transform.Find("NewInformation");
            if (copiedNotifications != null)
                copiedNotifications.gameObject.SetActive(false);

            _template = expansionsEntry;
            _appliedTabs = tabs;
        }

        private void OnSeasonToggleChanged(bool value)
        {
            if (!value || _generatedButton == null) return;
            var button = _generatedButton;
            var toggle = button.GetComponent<Toggle>();
            var eventSystem = EventSystem.current;
            var pointerData = eventSystem != null ? new PointerEventData(eventSystem) : null;
            try
            {
                // the main menu stops listening to its banner when another screen is open
                // send the request through the same taskbar that handles traders and inventory
                var row = _appliedTabs != null ? _appliedTabs.parent : null;
                var taskbar = row != null ? row.GetComponent<EFT.UI.MenuTaskBar>() : null;
                if (taskbar != null)
                {
                    var openScreen = taskbar.OnTaskBarButtonPressedField;
                    if (openScreen != null)
                    {
                        // true asks the game to open the screen. The season mod chooses the pass.
                        openScreen.Invoke(EFT.UI.EMenuType.Seasons, true);
                        return;
                    }
                }

                // during a taskbar rebuild the original banner can still work on the main menu
                if (pointerData != null && _seasonButton != null && _seasonButton.activeInHierarchy)
                {
                    var seasonWidget = _seasonButton.GetComponent<EFT.UI.SeasonWidget>();
                    if (seasonWidget != null)
                    {
                        seasonWidget.OnPointerClick(pointerData);
                        return;
                    }
                }
                Plugin.Logger.LogWarning("Season shortcut unavailable. The taskbar has no navigation handler and the menu banner is inactive.");
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError("Could not open the battle pass from the taskbar. " + ex);
            }
            finally
            {
                // clear the pressed and hover effects if the button still exists
                if (toggle != null)
                    toggle.SetIsOnWithoutNotify(false);
                if (button != null && pointerData != null)
                    ExecuteEvents.Execute(button, pointerData, ExecuteEvents.pointerExitHandler);
            }
        }

        private static Sprite LoadSprite(string resource)
        {
            try
            {
                using (var stream = typeof(Plugin).Assembly.GetManifestResourceStream("desze.UICleanup." + resource))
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
                    texture.Apply(false, true);
                    texture.name = "desze.UICleanup." + resource;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void OnDestroy()
        {
            SeasonRefreshPatch.PendingMenu = null;
            ResetDisplay();
            RemoveCoinBadge();
            _shopMask.Clear();
            ReleaseSprite(_coinSprite);
            ReleaseSprite(_kordSprite);
            ReleaseSprite(_untarSprite);
        }

        private static void ReleaseSprite(Sprite sprite)
        {
            if (sprite == null) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

    }
}

#endregion

#region profile selection

namespace desze.UICleanup
{
    using System;
    using EFT.UI;
    using HarmonyLib;
    using UnityEngine;
    [HarmonyPatch(typeof(CharacterSelectionScreen), "Show",
        new[] { typeof(CharacterSelectionScreen.CharacterSelectionScreenController) })]
    internal static class ProfileSelectionPatch
    {
        [HarmonyPostfix]
        private static void Postfix(
            CharacterSelectionScreen __instance,
            CharacterSelectionScreen.CharacterSelectionScreenController controller)
        {
            Clear();
            try
            {
                if (!Plugin.SkipProfileSelection.Value || controller == null || !controller.StartupFlow)
                    return;

                if (Input.GetKey(KeyCode.LeftShift))
                    return;

                _screen = __instance;
                _controller = controller;
                _readyAt = Time.unscaledTime + 0.5f;
                _giveUpAt = Time.unscaledTime + 15f;
                _pending = true;
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError(ex);
            }
        }

        private static bool _pending;
        private static CharacterSelectionScreen _screen;
        private static CharacterSelectionScreen.CharacterSelectionScreenController _controller;
        private static float _readyAt;
        private static float _giveUpAt;

        private static void Clear()
        {
            _pending = false;
            _screen = null;
            _controller = null;
        }

        internal static void Tick()
        {
            if (!_pending || Time.unscaledTime < _readyAt)
                return;

            try
            {
                if (!Plugin.SkipProfileSelection.Value || _screen == null || _controller == null ||
                    !_controller.StartupFlow || Input.GetKey(KeyCode.LeftShift))
                {
                    Clear();
                    return;
                }

                if (Time.unscaledTime > _giveUpAt)
                {
                    Clear();
                    Plugin.Logger.LogWarning("Timed out waiting for profile selection. Choose a profile manually.");
                    return;
                }

                if (!_controller.AwaitingSelection)
                    return;

                var slot = _screen._pveSlotView;
                if (slot == null)
                    return;

                var profile = slot.ProfileData;
                if (profile == null)
                    return;

                var controller = _controller;
                Clear();
                if (!profile.IsSelectable)
                {
                    Plugin.Logger.LogInfo("PvE profile unavailable. Leaving profile selection open.");
                    return;
                }

                controller.Submit(slot.GameMode, profile);
            }
            catch (Exception ex)
            {
                Clear();
                Plugin.Logger.LogError(ex);
            }
        }
    }
}

#endregion

#region taskbar layout

namespace desze.UICleanup
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UI;
    using UnityEngine.EventSystems;

    internal sealed class TaskbarLayout
    {
        private const string Season = "UICleanupSeasonEntry";
        private readonly List<Transform> original = new List<Transform>();
        private readonly List<Action> undo = new List<Action>();
        private readonly List<CompactBadges> badges = new List<CompactBadges>();
        private Transform tabs;
        private GameObject lastSeason;
        private string lastOrder;
        private int count = -1;
        private bool compact, reordered;
        private float nextSearch, retryAt;

        #region Ctrl-drag taskbar ordering

        private Transform dragRow, source;
        private RectTransform marker;
        private Vector3 press;
        private bool dragging;
        private EventSystem pointerEvents;
        private PointerEventData pointer;
        private Il2CppSystem.Collections.Generic.List<RaycastResult> hits;

        // check the mouse every frame
        internal void HandleDrag(string path, GameObject season)
        {
            if (!dragging && !Input.GetMouseButtonDown(0)) return;
            try
            {
                if (!Application.isFocused || EventSystem.current == null ||
                    !(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) ||
                    Input.GetKeyDown(KeyCode.Escape))
                {
                    CancelDrag();
                    return;
                }

                Vector3 mouse = Input.mousePosition;
                if (!dragging)
                {
                    var live = GameObject.Find(path);
                    if (live == null) return;
                    dragRow = live.transform;
                    source = HitButton(mouse);
                    if (source == null) { CancelDrag(); return; }
                    press = mouse;
                    dragging = true;
                    return;
                }

                bool release = Input.GetMouseButtonUp(0);
                if ((!release && !Input.GetMouseButton(0)) || source == null || dragRow == null ||
                    source.parent != dragRow || !source.gameObject.activeInHierarchy)
                {
                    CancelDrag();
                    return;
                }

                var target = (mouse - press).sqrMagnitude >= 36f ? HitButton(mouse) : null;
                if (target == null || target == source)
                {
                    if (marker != null) marker.gameObject.SetActive(false);
                    if (release) CancelDrag();
                    return;
                }

                var rect = ButtonFor(target).GetComponent<RectTransform>();
                var center = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(
                    new Vector3(rect.rect.center.x, rect.rect.center.y, 0f)));
                bool after = mouse.x >= center.x;
                if (!release)
                {
                    ShowMarker(rect, after);
                    return;
                }

                string order = DropOrder(target, after, season);
                CancelDrag();
                if (order == null) return;
                Plugin.TaskbarOrder.Value = order;
                Refresh(path, season);
            }
            catch (Exception ex)
            {
                CancelDrag();
                Plugin.Logger.LogWarning("Taskbar drag cancelled. " + ex);
            }
        }

        private Transform HitButton(Vector3 mouse)
        {
            // check only the topmost item under the pointer
            var events = EventSystem.current;
            if (hits == null) hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            hits.Clear();
            if (pointer == null || pointerEvents != events)
            {
                pointerEvents = events;
                pointer = new PointerEventData(events);
            }
            else pointer.Reset();
            pointer.position = new Vector2(mouse.x, mouse.y);
            events.RaycastAll(pointer, hits);
            if (hits.Count == 0) return null;
            var hit = hits[0].gameObject;
            if (hit == null) return null;
            Transform entry = hit.transform;
            while (entry != null && entry.parent != dragRow) entry = entry.parent;
            if (entry == null) return null;
            var button = ButtonFor(entry);
            if (button == null || !button.gameObject.activeInHierarchy) return null;
            return hit.transform == button || hit.transform.IsChildOf(button) ? entry : null;
        }

        private void ShowMarker(RectTransform rect, bool after)
        {
            if (marker == null)
            {
                // put the drop marker outside the button row
                var line = new GameObject("UICleanupDropMarker");
                marker = line.AddComponent<RectTransform>();
                line.AddComponent<LayoutElement>().ignoreLayout = true;
                var image = line.AddComponent<Image>();
                image.raycastTarget = false;
                image.color = new Color(1f, 0.79f, 0.32f, 1f);
                marker.SetParent(dragRow.parent, false);
            }
            marker.gameObject.SetActive(true);
            var box = rect.rect;
            marker.sizeDelta = new Vector2(3f, box.height);
            marker.position = rect.TransformPoint(new Vector3(after ? box.xMax : box.xMin, box.center.y, 0f));
        }

        private void CancelDrag()
        {
            if (marker != null)
            {
                marker.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(marker.gameObject);
            }
            marker = null;
            source = dragRow = null;
            dragging = false;
            pointer = null;
            pointerEvents = null;
            if (hits != null) hits.Clear();
        }

        private static string DisplayName(string id)
        {
            switch (id)
            {
                case "Merchants": return "Traders";
                case "FleaMarket": return "Flea Market";
                case "EditBuild": return "Edit Build";
                case "Chat": return "Messenger";
                case "News": return "Survey";
                case Season: return "Season";
                default: return id;
            }
        }

        private string DropOrder(Transform target, bool after, GameObject season)
        {
            var names = new List<string>();
            int from = -1, to = -1;
            for (int i = 0; i < dragRow.childCount; i++)
            {
                Transform entry = dragRow.GetChild(i);
                if (entry.name == Season && entry.gameObject != season) continue;
                if (ButtonFor(entry) == null) continue;
                if (entry == source) from = names.Count;
                if (entry == target) to = names.Count;
                names.Add(DisplayName(entry.name));
            }
            if (from < 0 || to < 0) return null;
            if (after) to++;
            if (from < to) to--;
            if (from == to) return null;
            string moved = names[from];
            names.RemoveAt(from);
            names.Insert(to, moved);

            if (!names.Contains("Season"))
            {
                int slot = names.IndexOf("Expansions");
                string[] saved = (Plugin.TaskbarOrder.Value ?? "").Split(',');
                for (int i = 0; i < saved.Length; i++)
                {
                    if (Key(saved[i]) != Key(Season)) continue;
                    slot = Math.Min(i, names.Count);
                    break;
                }
                if (slot >= 0) names.Insert(slot, "Season");
            }
            return string.Join(", ", names);
        }

        #endregion

        internal void Refresh(string path, GameObject season, bool search = true)
        {
            if (Time.unscaledTime < retryAt) return;
            try
            {
                bool small = Plugin.CompactTaskbar.Value;
                string order = (Plugin.TaskbarOrder.Value ?? "").Trim();
                if (order.Equals("Default", StringComparison.OrdinalIgnoreCase)) order = "";
                if (!small && order.Length == 0 && !compact && !reordered) return;

                if (tabs == null || !tabs.gameObject.activeInHierarchy)
                {
                    if (!search || Time.unscaledTime < nextSearch) return;
                    nextSearch = Time.unscaledTime + 1f;
                    var live = GameObject.Find(path);
                    if (live == null) return;
                    if (tabs != live.transform)
                    {
                        RestoreWidths();
                        RestoreOrder();
                        tabs = live.transform;
                        count = -1;
                    }
                }
                if (count == tabs.childCount && lastSeason == season &&
                    lastOrder == order && compact == small)
                {
                    foreach (var row in badges) row.Fit();
                    return;
                }

                RestoreWidths();
                RestoreOrder(season);
                count = -1;
                var slots = new List<int>();
                for (int i = 0; i < tabs.childCount; i++)
                {
                    var entry = tabs.GetChild(i);
                    if (entry.name == Season && entry.gameObject != season) continue;
                    original.Add(entry);
                    if (ButtonFor(entry) != null) slots.Add(i);
                }
                if (order.Length > 0) ApplyOrder(order, slots);
                if (small)
                {
                    compact = true;
                    foreach (var entry in original) Compact(entry);
                }
                count = tabs.childCount;
                lastOrder = order;
                lastSeason = season;
                if (!reordered) original.Clear();
            }
            catch (Exception e)
            {
                retryAt = Time.unscaledTime + 5f;
                count = -1;
                Plugin.Logger.LogWarning("Taskbar layout failed. " + e);
                RestoreWidths();
                RestoreOrder();
            }
        }

        private static Transform ButtonFor(Transform entry)
        {
            var name = entry.name == Season ? "ExpansionsButton" : entry.name + "Button";
            var child = entry.Find(name) ?? entry.Find("Content/" + name);
            return child != null ? child : null;
        }

        private static string Key(string name)
        {
            string key = name.Replace(" ", "").Replace("_", "").Replace("-", "").ToLowerInvariant();
            switch (key)
            {
                case "traders": return "merchants";
                case "messenger": return "chat";
                case "survey": return "news";
                case "builds": case "presets": case "editpreset": case "weaponbuilds": return "editbuild";
                case "season": case "kordbreach": case "untarcontrol": case "battlepass":
                    return "uicleanupseasonentry";
                default: return key;
            }
        }

        private void ApplyOrder(string order, List<int> slots)
        {
            var remaining = new List<Transform>();
            foreach (int i in slots) remaining.Add(tabs.GetChild(i));
            var desired = new List<Transform>();
            foreach (string token in order.Split(','))
            {
                string key = Key(token);
                int i = remaining.FindIndex(t => Key(t.name) == key);
                if (i == -1) continue;
                desired.Add(remaining[i]);
                remaining.RemoveAt(i);
            }
            if (desired.Count == 0) return;
            desired.AddRange(remaining);
            var row = new List<Transform>();
            for (int i = 0; i < tabs.childCount; i++) row.Add(tabs.GetChild(i));
            for (int i = 0; i < slots.Count; i++) row[slots[i]] = desired[i];
            reordered = true;
            Place(row);
        }

        private void Place(List<Transform> row)
        {
            int index = 0;
            foreach (var item in row)
            {
                if (item == null || item.parent != tabs) continue;
                if (item.GetSiblingIndex() != index) item.SetSiblingIndex(index);
                index++;
            }
        }

        private void RestoreOrder(GameObject season = null)
        {
            if (reordered && tabs != null)
            {
                original.RemoveAll(t => t == null || t.parent != tabs || t.name == Season);
                int index = original.FindIndex(t => t.name == "Expansions");
                var current = season != null && season.transform.parent == tabs ? season.transform : tabs.Find(Season);
                if (current != null && current.gameObject.activeSelf && index >= 0)
                    original.Insert(index, current);
                Place(original);
            }
            reordered = false;
            original.Clear();
        }

        internal void RestoreWidths()
        {
            foreach (var row in badges) row.Restore();
            badges.Clear();
            for (int i = undo.Count - 1; i >= 0; i--) undo[i]();
            undo.Clear();
            compact = false;
        }

        private void Compact(Transform entry)
        {
            Transform button = ButtonFor(entry);
            if (button == null) return;
            var label = button.Find("Text");
            var group = button.GetComponent<HorizontalLayoutGroup>();
            if (label == null || group == null || !label.gameObject.activeSelf) return;

            // check for a visible icon before hiding the label
            Image icon = null;
            foreach (var image in button.GetComponentsInChildren<Image>(true))
            {
                if (image == null || image.gameObject == button.gameObject || !image.enabled ||
                    image.sprite == null || !image.gameObject.activeSelf || image.transform.IsChildOf(label))
                    continue;
                icon = image;
                break;
            }
            if (icon == null) return;

            var alignment = group.childAlignment;
            var padding = group.padding;
            undo.Add(() =>
            {
                if (label != null) label.gameObject.SetActive(true);
                if (group != null)
                {
                    group.childAlignment = alignment;
                    group.padding = padding;
                }
            });
            label.gameObject.SetActive(false);
            group.childAlignment = TextAnchor.MiddleCenter;
            group.padding = new RectOffset(0, 0, padding.top, padding.bottom);
            float width = Mathf.Max(42f, icon.rectTransform.rect.width + 12f);
            SetWidth(button, width);
            SetWidth(entry, width);
            if (entry.name != Season)
                badges.Add(new CompactBadges(entry, button, icon.transform));
        }

        private void SetWidth(Transform item, float width)
        {
            var rect = item.GetComponent<RectTransform>();
            if (rect == null) return;
            var layout = item.GetComponent<LayoutElement>();
            float oldX = rect.sizeDelta.x;
            undo.Add(() =>
            {
                if (rect != null) rect.sizeDelta = new Vector2(oldX, rect.sizeDelta.y);
            });
            if (layout != null)
            {
                float min = layout.minWidth, preferred = layout.preferredWidth, flexible = layout.flexibleWidth;
                undo.Add(() =>
                {
                    if (layout == null) return;
                    layout.minWidth = min;
                    layout.preferredWidth = preferred;
                    layout.flexibleWidth = flexible;
                });
                layout.minWidth = width;
                layout.preferredWidth = width;
                layout.flexibleWidth = 0f;
            }
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }
    }
}

#endregion

#region compact notifications

namespace desze.UICleanup
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.UI;
    internal sealed class CompactBadges
    {
        // give every badge the same height
        private const float BadgeHeight = 12f;
        private const float Gap = 2f;
        private readonly RectTransform button;
        private readonly List<Branch> branches = new List<Branch>();
        private Rect lastBounds;
        private Vector3 lastPosition, lastScale;
        private float nextAudit;

        internal CompactBadges(Transform entry, Transform target, Transform icon)
        {
            button = target.GetComponent<RectTransform>();
            for (var parent = target; parent != null; parent = parent.parent)
            {
                for (int i = 0; i < parent.childCount; i++)
                {
                    var child = parent.GetChild(i);
                    if (child == target || target.IsChildOf(child) || child == icon ||
                        icon.IsChildOf(child) || child.name == "Text" || child.name == "UICleanupTarcoins") continue;
                    var rect = child.GetComponent<RectTransform>();
                    if (rect == null) continue;
                    var images = child.GetComponentsInChildren<Image>(true);
                    if (images.Length > 0) branches.Add(new Branch(rect, images));
                }
                if (parent == entry) break;
            }
        }

        internal void Fit()
        {
            if (branches.Count == 0 || button == null || !button.gameObject.activeInHierarchy) return;
            var bounds = button.rect;
            if (bounds.width < 10f || bounds.height < 1f) return;
            var position = button.position;
            var scale = button.lossyScale;
            float now = Time.unscaledTime;
            bool changed = now >= nextAudit || bounds != lastBounds ||
                position != lastPosition || scale != lastScale;
            foreach (var branch in branches) changed |= branch.Changed();
            if (!changed) return;
            lastBounds = bounds;
            lastPosition = position;
            lastScale = scale;
            // remeasure once a second to catch layout changes that the checks above might miss
            nextAudit = now + 1f;
            float total = 0f;
            int visible = 0;
            foreach (var branch in branches)
            {
                if (!branch.Measure(button)) continue;
                total += branch.Width * branch.Scale;
                visible++;
            }
            if (visible == 0) return;
            float x = bounds.xMax - (total + (visible - 1) * Gap);
            foreach (var branch in branches)
            {
                if (branch.Width <= 0f) continue;
                branch.Place(button, branch.Scale, x, bounds.yMax + Gap);
                x += branch.Width * branch.Scale + Gap;
            }
        }

        internal void Restore()
        {
            foreach (var branch in branches) branch.Restore();
        }

        private sealed class Branch
        {
            private readonly RectTransform root;
            private readonly Image[] images;
            private readonly RectTransform[] rects;
            private readonly Rect[] boxes;
            private readonly Vector3[] positions;
            private readonly bool[] visible;
            private bool active;
            private Vector3 originalScale;
            private Vector2 originalPosition;
            private bool adjusted;
            private float factor = 1f;
            private float left, bottom;
            internal float Width { get; private set; }
            internal float Scale { get; private set; }

            internal Branch(RectTransform root, Image[] images)
            {
                this.root = root;
                this.images = images;
                rects = new RectTransform[images.Length];
                boxes = new Rect[images.Length];
                positions = new Vector3[images.Length];
                visible = new bool[images.Length];
                for (int i = 0; i < images.Length; i++)
                    if (images[i] != null) rects[i] = images[i].rectTransform;
            }

            internal bool Changed()
            {
                bool wasActive = active;
                active = root != null && root.gameObject.activeInHierarchy;
                if (!active) return wasActive;
                bool changed = !wasActive;
                for (int i = 0; i < images.Length; i++)
                {
                    var image = images[i];
                    bool shown = image != null && image.isActiveAndEnabled;
                    changed |= shown != visible[i];
                    visible[i] = shown;
                    if (!shown) continue;
                    var box = rects[i].rect;
                    var position = rects[i].position;
                    changed |= box != boxes[i] || position != positions[i];
                    boxes[i] = box;
                    positions[i] = position;
                }
                return changed;
            }

            internal bool Measure(RectTransform button)
            {
                Width = 0f;
                if (!active) return false;
                left = bottom = float.PositiveInfinity;
                float right = float.NegativeInfinity;
                float top = float.NegativeInfinity;
                float buttonTop = button.rect.yMax;
                for (int i = 0; i < images.Length; i++)
                {
                    if (!visible[i]) continue;
                    var r = rects[i];
                    var box = boxes[i];
                    if (box.width <= 0f || box.height <= 0f) continue;
                    var a = button.InverseTransformPoint(r.TransformPoint(new Vector3(box.xMin, box.yMin, 0f)));
                    var b = button.InverseTransformPoint(r.TransformPoint(new Vector3(box.xMax, box.yMax, 0f)));
                    if ((a.y + b.y) * 0.5f < buttonTop) return false;
                    left = Mathf.Min(left, Mathf.Min(a.x, b.x));
                    right = Mathf.Max(right, Mathf.Max(a.x, b.x));
                    bottom = Mathf.Min(bottom, Mathf.Min(a.y, b.y));
                    top = Mathf.Max(top, Mathf.Max(a.y, b.y));
                }
                if (right <= left || top <= bottom) return false;
                Scale = BadgeHeight / ((top - bottom) / factor);
                Width = (right - left) / factor;
                return true;
            }

            internal void Place(RectTransform button, float scale, float x, float y)
            {
                if (!adjusted)
                {
                    originalPosition = root.anchoredPosition;
                    originalScale = root.localScale;
                    adjusted = true;
                }

                var pivot = button.InverseTransformPoint(root.position);
                float ratio = scale / factor;
                float dx = x - (pivot.x + (left - pivot.x) * ratio);
                float dy = y - (pivot.y + (bottom - pivot.y) * ratio);
                if (Mathf.Abs(scale - factor) > 0.0001f)
                {
                    root.localScale = new Vector3(originalScale.x * scale, originalScale.y * scale, originalScale.z);
                    factor = scale;
                }
                if (Mathf.Abs(dx) > 0.01f || Mathf.Abs(dy) > 0.01f)
                    root.position = button.TransformPoint(pivot + new Vector3(dx, dy, 0f));
            }

            internal void Restore()
            {
                if (!adjusted || root == null) return;
                root.localScale = originalScale;
                root.anchoredPosition = originalPosition;
            }
        }
    }
}

#endregion
