using System;
using System.Collections.Generic;
using System.IO;
using RedLoader;
using SonsSdk;
using UnityEngine;

namespace HideHUD;

public class HideHUD : SonsMod
{
    public HideHUD()
    {
        // Подписка на Update Unity: вызывается каждый кадр.
        OnUpdateCallback = HudController.Tick;
    }

    protected override void OnInitializeMod()
    {
        Config.Init();
    }

    protected override void OnSdkInitialized()
    {
        // Шаблонное окно HideHUDUi.Create() убрано: для мода оно не нужно.
    }

    protected override void OnGameStart()
    {
    }
}

/// <summary>
/// Прячет экранный интерфейс по одной клавише.
/// Когда открыто меню (пауза, инвентарь), худ временно возвращается,
/// а после закрытия меню снова скрывается.
/// Настройки: UserData\HideHUD_Settings.txt (создаётся при первом запуске).
/// </summary>
internal static class HudController
{
    private const KeyCode DefaultKey = KeyCode.F4;
    private const float RescanInterval = 0.25f;
    private const float MenuDebounce = 0.15f;

    // Выключенные нами Canvas'ы (ключ — InstanceID).
    private static readonly Dictionary<int, Canvas> Hidden = new();
    // Чтобы не засорять лог повторами.
    private static readonly HashSet<int> Logged = new();

    // Настройки (значения по умолчанию, перекрываются файлом).
    private static KeyCode _toggleKey = DefaultKey;
    private static string[] _exclude = { "ModUpdatesPanel", "InventorySystem", "CraftingSystem", "CraftMatScreenSpaceUi", "TitleMenu", "BottomCanvas", "VersionCanvas", "SUICanvas", "MultiplayerMenuCanvas", "ModalDialogManager", "TitleGui", "Binoculars", "NightVisionGoggles", "BatteryIndicator", "[Graphy]" };
    private static bool _rescanWhileHidden = true;
    private static bool _showHudInMenus = true;
    private static bool _detectByCursor = true;
    private static bool _detectByTimeScale = true;

    private static bool _settingsLoaded;
    private static bool _active;      // худ скрыт по нажатию клавиши
    private static bool _suspended;   // скрытие приостановлено, пока открыто меню
    private static float _nextScan;

    // Определение «меню открыто» с задержкой, чтобы не мигало.
    private static bool _menuRaw;
    private static bool _menuStable;
    private static float _menuRawSince;

    public static void Tick()
    {
        try
        {
            if (!_settingsLoaded)
            {
                LoadSettings();
                _settingsLoaded = true;
            }

            UpdateMenuState();

            if (Input.GetKeyDown(_toggleKey))
            {
                _active = !_active;
                if (_active)
                {
                    Logged.Clear();
                    // Если меню уже открыто, худ не скрываем, пока оно не закроется.
                    _suspended = _showHudInMenus && _menuStable;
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

            // Пока худ скрыт, прячем новые/заново включённые canvas'ы.
            if (_active && !_suspended && _rescanWhileHidden && Time.unscaledTime >= _nextScan)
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

    // ---------- Определение открытого меню ----------

    private static bool IsMenuOpenNow()
    {
        if (_detectByCursor)
        {
            // В игре курсор скрыт и захвачен, в паузе и инвентаре — свободен.
            if (Cursor.visible || Cursor.lockState != CursorLockMode.Locked) return true;
        }
        if (_detectByTimeScale)
        {
            // В одиночной игре пауза останавливает время.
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

            if (_active && _showHudInMenus)
            {
                if (_menuStable)
                {
                    // Меню открылось: возвращаем худ.
                    ShowAll();
                    _suspended = true;
                }
                else
                {
                    // Меню закрылось: снова скрываем.
                    _suspended = false;
                    Logged.Clear();
                    HideAll();
                }
            }
        }
    }

    // ---------- Настройки ----------

    private static void LoadSettings()
    {
        try
        {
            var path = Path.Combine(Directory.GetCurrentDirectory(), "UserData", "HideHUD_Settings.txt");
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path,
                    "# Клавиша скрытия/показа худа (имя Unity KeyCode: F2, F3, H, Insert, ...)\n" +
                    "Key=" + DefaultKey + "\n" +
                    "# Какие canvas'ы НЕ скрывать: часть имени (сам canvas или любой его родитель), через запятую\n" +
                    "Exclude=" + _exclude + "\n" +
                    "# Скрывать ли новые canvas'ы, появившиеся, пока худ скрыт (true/false)\n" +
                    "RescanWhileHidden=true\n" +
                    "# Возвращать худ, пока открыто меню паузы или инвентарь (true/false)\n" +
                    "ShowHudInMenus=true\n" +
                    "# Как определять открытое меню: по свободному курсору и/или по остановленному времени\n" +
                    "DetectByCursor=true\n" +
                    "DetectByTimeScale=true\n");
            }
            else
            {
                foreach (var raw in File.ReadAllLines(path))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;

                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var key = line.Substring(0, eq).Trim();
                    var value = line.Substring(eq + 1).Trim();

                    if (Is(key, "Key"))
                    {
                        if (Enum.TryParse(value, true, out KeyCode parsed)) _toggleKey = parsed;
                        else RLog.Warning($"[HideHUD] Unknown key '{value}', using {DefaultKey}");
                    }
                    else if (Is(key, "Exclude")) _exclude = SplitList(value);
                    else if (Is(key, "RescanWhileHidden")) ParseBool(value, ref _rescanWhileHidden);
                    else if (Is(key, "ShowHudInMenus")) ParseBool(value, ref _showHudInMenus);
                    else if (Is(key, "DetectByCursor")) ParseBool(value, ref _detectByCursor);
                    else if (Is(key, "DetectByTimeScale")) ParseBool(value, ref _detectByTimeScale);
                }
            }
        }
        catch (Exception e)
        {
            RLog.Warning("[HideHUD] Could not read settings: " + e.Message);
        }
        finally
        {
            RLog.Msg($"[HideHUD] Toggle key: {_toggleKey}; showHudInMenus: {_showHudInMenus}; " +
                     $"excluded: {string.Join(",", _exclude)}");
        }
    }

    private static bool Is(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    private static void ParseBool(string value, ref bool target)
    {
        if (bool.TryParse(value, out var b)) target = b;
    }

    private static string[] SplitList(string value)
    {
        var result = new List<string>();
        foreach (var part in value.Split(','))
        {
            var t = part.Trim();
            if (t.Length > 0) result.Add(t);
        }
        return result.ToArray();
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
        foreach (var token in _exclude)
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

                // Canvas'ы в 3D-мире (подсказки на объектах, метки) не трогаем.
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
                // После смены сцены объект мог быть уничтожен.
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