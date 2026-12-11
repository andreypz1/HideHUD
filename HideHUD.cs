using System;
using System.Collections.Generic;
using RedLoader;
using SonsSdk;
using SUI;
using UnityEngine;

namespace HideHUD;

public class HideHUD : SonsMod
{
    public HideHUD()
    {
        OnUpdateCallback = HudController.Tick;
    }

    protected override void OnInitializeMod()
    {
        Config.Init();
    }

    protected override void OnSdkInitialized()
    {

        SettingsRegistry.CreateSettings(this, null, typeof(Config));
    }

    protected override void OnGameStart()
    {
    }
}

/// <summary>
/// Прячет экранный интерфейс по одной клавише.
/// Когда открыто меню (пауза, инвентарь), худ временно возвращается,
/// а после закрытия меню снова скрывается.
/// Все настройки берутся из Config (меню игры, файл UserData\HideHUD.cfg).
/// </summary>
internal static class HudController
{
    private const KeyCode FallbackKey = KeyCode.F4;
    private const float RescanInterval = 0.25f;
    private const float MenuDebounce = 0.15f;

    // Выключенные нами Canvas'ы (ключ — InstanceID).
    private static readonly Dictionary<int, Canvas> Hidden = new();
    private static readonly HashSet<int> Logged = new();

    private static string _keyText;
    private static KeyCode _toggleKey = FallbackKey;
    private static string _excludeText;
    private static string[] _exclude = { "ModUpdatesPanel", "InventorySystem", "CraftingSystem", "CraftMatScreenSpaceUi", "TitleMenu", "BottomCanvas", "VersionCanvas", "SUICanvas", "MultiplayerMenuCanvas", "ModalDialogManager", "TitleGui", "Binoculars", "NightVisionGoggles", "BatteryIndicator", "[Graphy]" };

    private static bool _active;
    private static bool _suspended;
    private static float _nextScan;

    private static bool _menuRaw;
    private static bool _menuStable;
    private static float _menuRawSince;

    public static void Tick()
    {
        try
        {
            if (Config.ToggleKey == null) return;

            UpdateMenuState();

            if (Input.GetKeyDown(GetToggleKey()))
            {
                _active = !_active;
                if (_active)
                {
                    Logged.Clear();
                    _suspended = Config.ShowHudInMenus.Value && _menuStable;
                    if (!_suspended) HideAll();
                }
                else
                {
                    ShowAll();
                    _suspended = false;
                }
                RLog.Msg(_active ? "[HideHUD] HUD hidden" : "[HideHUD] HUD shown");
                return;
            }

            if (_active && !_suspended && Config.RescanWhileHidden.Value && Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + RescanInterval;
                HideAll();
            }
        }
        catch (Exception e)
        {
            RLog.Error("[HideHUD] " + e);
        }
    }

    // ---------- Чтение настроек ----------

    private static KeyCode GetToggleKey()
    {
        var text = Config.ToggleKey.Value ?? "";
        if (text != _keyText)
        {
            _keyText = text;
            if (Enum.TryParse(text.Trim(), true, out KeyCode parsed))
            {
                _toggleKey = parsed;
            }
            else
            {
                _toggleKey = FallbackKey;
                RLog.Warning($"[HideHUD] Unknown key '{text}', using {FallbackKey}");
            }
            RLog.Msg($"[HideHUD] Toggle key: {_toggleKey}");
        }
        return _toggleKey;
    }

    private static string[] GetExclude()
    {
        var text = Config.Exclude.Value ?? "";
        if (text != _excludeText)
        {
            _excludeText = text;
            var result = new List<string>();
            foreach (var part in text.Split(','))
            {
                var t = part.Trim();
                if (t.Length > 0) result.Add(t);
            }
            _exclude = result.ToArray();
        }
        return _exclude;
    }

    // ---------- Определение открытого меню ----------

    private static bool IsMenuOpenNow()
    {
        if (Config.DetectByCursor.Value)
        {
            if (Cursor.visible || Cursor.lockState != CursorLockMode.Locked) return true;
        }
        if (Config.DetectByTimeScale.Value)
        {
            if (Time.timeScale == 0f) return true;
        }
        return false;
    }

    private static void UpdateMenuState()
    {
        float now = Time.unscaledTime;
        bool raw = IsMenuOpenNow();

        if (raw != _menuRaw)
        {
            _menuRaw = raw;
            _menuRawSince = now;
        }

        if (raw != _menuStable && now - _menuRawSince >= MenuDebounce)
        {
            _menuStable = raw;
            RLog.Msg($"[HideHUD] Menu {(raw ? "opened" : "closed")} " +
                     $"(cursor visible={Cursor.visible}, lock={Cursor.lockState}, timeScale={Time.timeScale})");

            if (_active && Config.ShowHudInMenus.Value)
            {
                if (_menuStable)
                {
                    ShowAll();
                    _suspended = true;
                }
                else
                {
                    _suspended = false;
                    Logged.Clear();
                    HideAll();
                }
            }
        }
    }

    // ---------- Логика скрытия ----------

    // Имя canvas'а и всех его родителей, например "Root/PauseMenu/Canvas".
    private static string GetPath(Transform t)
    {
        var path = t.name;
        var p = t.parent;
        int depth = 0;
        while (p != null && depth++ < 32)
        {
            path = p.name + "/" + path;
            p = p.parent;
        }
        return path;
    }

    private static bool IsExcluded(string path)
    {
        foreach (var token in GetExclude())
            if (path.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    private static void HideAll()
    {
        var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
        foreach (var c in canvases)
        {
            try
            {
                if (c == null || !c.enabled) continue;

                if (c.renderMode == RenderMode.WorldSpace) continue;

                int id = c.GetInstanceID();
                var path = GetPath(c.transform);

                if (IsExcluded(path))
                {
                    if (Logged.Add(id)) RLog.Msg($"[HideHUD] Kept (excluded): {path}");
                    continue;
                }

                c.enabled = false;
                Hidden[id] = c;
                if (Logged.Add(id)) RLog.Msg($"[HideHUD] Hidden: {path}");
            }
            catch (Exception e)
            {
                RLog.Warning("[HideHUD] " + e.Message);
            }
        }
    }

    private static void ShowAll()
    {
        foreach (var kv in Hidden)
        {
            try
            {
                if (kv.Value != null) kv.Value.enabled = true;
            }
            catch (Exception e)
            {
                RLog.Warning("[HideHUD] " + e.Message);
            }
        }
        Hidden.Clear();
    }
}
