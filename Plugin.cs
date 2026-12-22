using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.SceneManagement;

// hi! :3

namespace desze.UICleanup
{
    [BepInPlugin("com.desze.uicleanup", "desze ⁺ ₊ ˚.⋆ UI Cleanup", "1.0.0")]
    public class Plugin : BasePlugin
    {
        internal static ConfigEntry<bool> HideExpansions;
        internal static ConfigEntry<bool> HidePveZone;
        internal static ConfigEntry<bool> HideSurvey;
        internal static ConfigEntry<bool> HideWatermarkMenu;
        internal static ConfigEntry<bool> HideWatermarkRaid;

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
                {
                    return;
                }
                _nextSearch = Time.unscaledTime + _searchInterval;

                _object = GameObject.Find(_path);
                if (_object == null)
                {
                    return;
                }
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

        private static readonly HideTarget Expansions = new HideTarget("Common UI/Common UI/MenuScreen/ToggleShopButton", 1f);
        private static readonly HideTarget PveZone = new HideTarget("Common UI/Common UI/MenuScreen/ChangeGameModeButton", 1f);
        private static readonly HideTarget Survey = new HideTarget("Preloader UI/Preloader UI/BottomPanel/Content/TaskBar/Tabs/News/NewsButton", 1f);
        private static readonly HideTarget Watermark = new HideTarget("AlphaLabel", 2f);

        private bool _inMenu;
        private float _nextSceneCheck;

        public HideRunner(IntPtr ptr) : base(ptr) { }

        private void Update()
        {
            Expansions.Apply(Plugin.HideExpansions.Value);
            PveZone.Apply(Plugin.HidePveZone.Value);
            Survey.Apply(Plugin.HideSurvey.Value);
            Watermark.Apply(ShouldHideWatermark());
        }

        private bool ShouldHideWatermark()
        {
            bool hideInMenu = Plugin.HideWatermarkMenu.Value;
            bool hideInRaid = Plugin.HideWatermarkRaid.Value;

            if (hideInMenu == hideInRaid)
            {
                return hideInMenu;
            }

            if (Time.unscaledTime >= _nextSceneCheck)
            {
                _nextSceneCheck = Time.unscaledTime + SceneCheckInterval;
                _inMenu = SceneManager.GetSceneByName(MenuSceneName).isLoaded;
            }

            return _inMenu ? hideInMenu : hideInRaid;
        }
    }
}