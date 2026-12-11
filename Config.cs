using RedLoader;
using SUI;

namespace HideHUD;

public static class Config
{
    public static ConfigCategory Category { get; private set; }

    // Клавиша скрытия/показа худа (имя Unity KeyCode: F2, F3, H, Insert, ...).
    public static ConfigEntry<string> ToggleKey { get; private set; }

    // Какие canvas'ы НЕ скрывать: часть имени (сам canvas или любой его родитель), через запятую.
    public static ConfigEntry<string> Exclude { get; private set; }

    // Возвращать худ, пока открыто меню паузы или инвентарь.
    public static ConfigEntry<bool> ShowHudInMenus { get; private set; }

    // Определять открытое меню по свободному курсору.
    public static ConfigEntry<bool> DetectByCursor { get; private set; }

    // Определять открытое меню по остановленному времени (пауза в одиночной игре).
    public static ConfigEntry<bool> DetectByTimeScale { get; private set; }

    // Скрывать ли новые canvas'ы, появившиеся, пока худ скрыт.
    public static ConfigEntry<bool> RescanWhileHidden { get; private set; }

    // Auto populated after calling SettingsRegistry.CreateSettings...
    private static SettingsRegistry.SettingsEntry _settingsEntry;

    public static void Init()
    {
        Category = ConfigSystem.CreateFileCategory("HideHUD", "HideHUD", "HideHUD.cfg");

        ToggleKey = Category.CreateEntry(
            "toggle_key",
            "F4",
            "Toggle key",
            "Key that hides/shows the HUD (Unity KeyCode name, e.g. F2, F3, H, Insert).");

        Exclude = Category.CreateEntry(
            "exclude",
            "ModUpdatesPanel,InventorySystem,CraftingSystem,CraftMatScreenSpaceUi,TitleMenu,BottomCanvas,VersionCanvas,SUICanvas,MultiplayerMenuCanvas,ModalDialogManager,TitleGui,Binoculars,NightVisionGoggles,BatteryIndicator,[Graphy]",
            "Excluded canvases",
            "Canvases that are NOT hidden: part of the name (of the canvas or any of its parents), comma separated.");

        ShowHudInMenus = Category.CreateEntry(
            "show_hud_in_menus",
            true,
            "Show HUD in menus",
            "Bring the HUD back while the pause menu or inventory is open.");

        DetectByCursor = Category.CreateEntry(
            "detect_by_cursor",
            true,
            "Detect menus by cursor",
            "Treat a free mouse cursor as an open menu.");

        DetectByTimeScale = Category.CreateEntry(
            "detect_by_time_scale",
            true,
            "Detect menus by paused time",
            "Treat stopped game time (single-player pause) as an open menu.");

        RescanWhileHidden = Category.CreateEntry(
            "rescan_while_hidden",
            true,
            "Hide new canvases",
            "Also hide canvases that appear while the HUD is hidden.");
    }

    // Same as the callback in "CreateSettings". Called when the settings ui is closed.
    public static void OnSettingsUiClosed()
    {
    }
}
