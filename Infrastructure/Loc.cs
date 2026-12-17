using CommunityToolkit.Mvvm.ComponentModel;

namespace UbuntuDavinciInstaller.Infrastructure;

public sealed class Loc : ObservableObject
{
    public static Loc Instance { get; } = new();
    private Dictionary<string, string> _current = En;

    public string Language { get; private set; } = "en";

    public string this[string key] =>
        _current.TryGetValue(key, out var v) ? v : (En.TryGetValue(key, out var e) ? e : key);

    public string Format(string key, params object[] args) =>
        args.Length == 0 ? this[key] : string.Format(this[key], args);

    public void SetLanguage(string lang)
    {
        Language = lang == "ru" ? "ru" : "en";
        _current = Language == "ru" ? Ru : En;
        OnPropertyChanged("Item[]");
        OnPropertyChanged(string.Empty);
    }

    private static readonly Dictionary<string, string> En = new()
    {
                ["welcome_to"] = "Welcome to", ["welcome_sub2"] = "A simple and modern tool to install Ubuntu on your Xiaomi Mi 9T (davinci).",
        ["fw_drop_sub"] = "or click to browse", ["fw_drop2"] = "Drag and drop your firmware here",
        ["fw_ready"] = "Ready", ["fw_check"] = "Check archive", ["fw_nofile"] = "No file selected",
        ["dev_connected"] = "Device connected", ["dev_notconnected"] = "Device not connected",
        ["dev_summary"] = "Xiaomi Mi 9T (davinci) • Fastboot mode", ["dev_hint"] = "Connect the phone in Fastboot mode",
        ["dev_refresh"] = "Refresh",
        ["restart_title"] = "Restart required", ["restart_text"] = "The language will change after the app restarts. Restart now?",
        ["restart_now"] = "Restart now", ["restart_later"] = "Later",
        ["nav_install"] = "Install Ubuntu", ["nav_about"] = "About project", ["nav_settings"] = "Settings",
        ["welcome_title"] = "Install Ubuntu on Xiaomi Mi 9T",
        ["welcome_sub"] = "Select the firmware archive, check your device and flash it — step by step.",
        ["step_firmware"] = "Firmware", ["step_verify"] = "Verification", ["step_device"] = "Device",
        ["step_review"] = "Review", ["step_install"] = "Installation",
        ["fw_drop"] = "Drop the firmware ZIP here", ["fw_or"] = "or", ["fw_browse"] = "Choose file…",
        ["fw_remove"] = "Remove", ["fw_verify"] = "Verify archive",
        ["fw_hint"] = "The archive is only read locally. Nothing is flashed at this stage.",
        ["fw_notzip"] = "Please select a .zip file.",
        ["ver_title"] = "Archive verification", ["ver_zip"] = "ZIP archive is readable",
        ["ver_paths"] = "Archive paths are safe (no Zip Slip)", ["ver_found"] = "{0} found",
        ["ver_sums"] = "SHA256SUMS found", ["ver_script"] = "Flash script scripts/flash/flash.py",
        ["ver_integrity"] = "All archive entries decompress correctly", ["ver_sha"] = "SHA256 of {0} matches",
        ["ver_passed"] = "The firmware passed all checks.",
        ["ver_failed"] = "Required items are missing or invalid. Installation is blocked.",
        ["ver_busy"] = "Verifying archive…",
        ["dev_title"] = "Device", ["dev_detect"] = "Detect device", ["dev_busy"] = "Looking for a device…",
        ["dev_instr_title"] = "Connect your phone in Fastboot mode",
        ["dev_instr"] = "1. Power off the phone.\n2. Hold Volume Down + Power until the Fastboot screen appears.\n3. Connect it with a USB cable and press “Detect device”.",
        ["dev_fb_missing"] = "Fastboot was not found. Put Android Platform Tools next to the app (platform-tools folder), add them to PATH, or set the path in Settings.",
        ["dev_none"] = "No device in Fastboot mode was found.",
        ["dev_multiple"] = "More than one device is connected. Disconnect all but the Mi 9T.",
        ["dev_error"] = "Fastboot reported an error while reading the device.",
        ["dev_product"] = "Product", ["dev_serial"] = "Serial", ["dev_bootloader"] = "Bootloader",
        ["dev_unlocked"] = "Unlocked", ["dev_locked"] = "Locked", ["dev_unknown"] = "Unknown",
        ["dev_ok"] = "Xiaomi Mi 9T (davinci) detected.",
        ["dev_unsupported"] = "Unsupported device — installation is blocked.",
        ["dev_islocked"] = "The bootloader is locked — installation is blocked. Unlock it first.",
        ["rev_title"] = "Review", ["rev_device"] = "Device", ["rev_archive"] = "Archive",
        ["rev_checks"] = "Checksums", ["rev_checks_ok"] = "SHA256 verified for {0} images",
        ["rev_ops"] = "Operations",
        ["rev_warning"] = "All data on the phone will be erased. This cannot be undone.",
        ["rev_confirm"] = "I understand and want to continue", ["rev_start"] = "Start installation",
        ["ins_title"] = "Installation", ["ins_log"] = "Log",
        ["ins_cancel"] = "Cancel after current step", ["ins_copy"] = "Copy log",
        ["ins_done"] = "Installation finished.", ["ins_failed"] = "Installation failed. See the log.",
        ["ins_cancelled"] = "Installation cancelled before the next step.",
        ["ins_reboot"] = "Reboot device", ["ins_again"] = "Start over",
        ["ins_checking"] = "Re-checking device", ["ins_extract"] = "Extracting and verifying images",
        ["ins_flash"] = "Flashing {0} → {1}",
        ["btn_back"] = "Back", ["btn_continue"] = "Continue",
        ["set_title"] = "Settings", ["set_theme"] = "Theme", ["set_theme_system"] = "System",
        ["set_theme_light"] = "Light", ["set_theme_dark"] = "Dark", ["set_lang"] = "Language",
        ["set_scale"] = "Interface scale (applies immediately)", ["set_fastboot"] = "Fastboot path (optional)",
        ["set_updates"] = "Check for updates",
        ["upd_unconfigured"] = "Update checking is not configured (set AppInfo.Repository).",
        ["upd_latest"] = "You are on the latest version.", ["upd_new"] = "New version available: {0}",
        ["upd_failed"] = "Could not check for updates.",\n        ["upd_install"] = "Install update", ["upd_downloading"] = "Downloading and preparing the update…",\n        ["upd_asset_missing"] = "The release does not contain an installer for this operating system.",\n        ["upd_process_path"] = "Could not determine the running application path.",\n        ["upd_folder_error"] = "Could not determine the application folder.",\n        ["upd_hash_failed"] = "The downloaded archive failed its SHA-256 check.",\n        ["upd_archive_invalid"] = "The downloaded archive does not contain the installer executable.",\n        ["upd_helper_failed"] = "Could not start the update helper.",\n        ["upd_platform_unsupported"] = "Self-updating is supported on Windows and Linux x64 only.",\n        ["upd_version_invalid"] = "The release has an invalid version tag.",\n        ["upd_preparing"] = "Update {0} is ready. The app will close, replace its files and restart.",\n        ["upd_install_failed"] = "Could not install the update: {0}",
        ["about_title"] = "About project",
        ["about_text"] = "Ubuntu Davinci Installer flashes a verified Ubuntu firmware archive to a Xiaomi Mi 9T (davinci) through Fastboot. It verifies the archive, checks the device and never runs scripts from the archive.",
        ["about_tools"] = "Requires Android Platform Tools (fastboot).",
    };

    private static readonly Dictionary<string, string> Ru = new()
    {
                ["welcome_to"] = "Добро пожаловать в", ["welcome_sub2"] = "Простой и современный инструмент для установки Ubuntu на ваш Xiaomi Mi 9T (davinci).",
        ["fw_drop_sub"] = "или нажмите, чтобы выбрать", ["fw_drop2"] = "Перетащите прошивку сюда",
        ["fw_ready"] = "Готов", ["fw_check"] = "Проверить архив", ["fw_nofile"] = "Файл не выбран",
        ["dev_connected"] = "Устройство подключено", ["dev_notconnected"] = "Устройство не подключено",
        ["dev_summary"] = "Xiaomi Mi 9T (davinci) • режим Fastboot", ["dev_hint"] = "Подключите телефон в режиме Fastboot",
        ["dev_refresh"] = "Обновить",
        ["restart_title"] = "Нужен перезапуск", ["restart_text"] = "Язык изменится после перезапуска приложения. Перезапустить сейчас?",
        ["restart_now"] = "Перезапустить", ["restart_later"] = "Позже",
        ["nav_install"] = "Установить Ubuntu", ["nav_about"] = "О проекте", ["nav_settings"] = "Настройки",
        ["welcome_title"] = "Установка Ubuntu на Xiaomi Mi 9T",
        ["welcome_sub"] = "Выберите архив прошивки, проверьте устройство и прошейте его — шаг за шагом.",
        ["step_firmware"] = "Прошивка", ["step_verify"] = "Проверка", ["step_device"] = "Устройство",
        ["step_review"] = "Обзор", ["step_install"] = "Установка",
        ["fw_drop"] = "Перетащите ZIP-архив прошивки сюда", ["fw_or"] = "или", ["fw_browse"] = "Выбрать файл…",
        ["fw_remove"] = "Удалить", ["fw_verify"] = "Проверить архив",
        ["fw_hint"] = "Архив только читается локально. На этом этапе ничего не прошивается.",
        ["fw_notzip"] = "Выберите файл .zip.",
        ["ver_title"] = "Проверка архива", ["ver_zip"] = "ZIP-архив читается",
        ["ver_paths"] = "Пути в архиве безопасны (нет Zip Slip)", ["ver_found"] = "{0} найден",
        ["ver_sums"] = "SHA256SUMS найден", ["ver_script"] = "Скрипт scripts/flash/flash.py",
        ["ver_integrity"] = "Все записи архива распаковываются без ошибок", ["ver_sha"] = "SHA256 образа {0} совпадает",
        ["ver_passed"] = "Прошивка прошла все проверки.",
        ["ver_failed"] = "Обязательные файлы отсутствуют или повреждены. Установка заблокирована.",
        ["ver_busy"] = "Проверка архива…",
        ["dev_title"] = "Устройство", ["dev_detect"] = "Найти устройство", ["dev_busy"] = "Поиск устройства…",
        ["dev_instr_title"] = "Подключите телефон в режиме Fastboot",
        ["dev_instr"] = "1. Выключите телефон.\n2. Удерживайте Громкость вниз + Питание до экрана Fastboot.\n3. Подключите USB-кабелем и нажмите «Найти устройство».",
        ["dev_fb_missing"] = "Fastboot не найден. Положите Android Platform Tools рядом с приложением (папка platform-tools), добавьте в PATH или укажите путь в настройках.",
        ["dev_none"] = "Устройство в режиме Fastboot не найдено.",
        ["dev_multiple"] = "Подключено несколько устройств. Отключите все, кроме Mi 9T.",
        ["dev_error"] = "Fastboot вернул ошибку при чтении данных устройства.",
        ["dev_product"] = "Product", ["dev_serial"] = "Серийный номер", ["dev_bootloader"] = "Загрузчик",
        ["dev_unlocked"] = "Разблокирован", ["dev_locked"] = "Заблокирован", ["dev_unknown"] = "Неизвестно",
        ["dev_ok"] = "Xiaomi Mi 9T (davinci) обнаружен.",
        ["dev_unsupported"] = "Неподдерживаемое устройство — установка заблокирована.",
        ["dev_islocked"] = "Загрузчик заблокирован — установка заблокирована. Сначала разблокируйте его.",
        ["rev_title"] = "Обзор", ["rev_device"] = "Устройство", ["rev_archive"] = "Архив",
        ["rev_checks"] = "Контрольные суммы", ["rev_checks_ok"] = "SHA256 проверен для образов: {0}",
        ["rev_ops"] = "Операции",
        ["rev_warning"] = "Все данные на телефоне будут стёрты. Это нельзя отменить.",
        ["rev_confirm"] = "Я понимаю и хочу продолжить", ["rev_start"] = "Начать установку",
        ["ins_title"] = "Установка", ["ins_log"] = "Журнал",
        ["ins_cancel"] = "Отменить после текущего шага", ["ins_copy"] = "Копировать журнал",
        ["ins_done"] = "Установка завершена.", ["ins_failed"] = "Установка не удалась. Смотрите журнал.",
        ["ins_cancelled"] = "Установка отменена до следующего шага.",
        ["ins_reboot"] = "Перезагрузить устройство", ["ins_again"] = "Начать заново",
        ["ins_checking"] = "Повторная проверка устройства", ["ins_extract"] = "Распаковка и проверка образов",
        ["ins_flash"] = "Прошивка {0} → {1}",
        ["btn_back"] = "Назад", ["btn_continue"] = "Продолжить",
        ["set_title"] = "Настройки", ["set_theme"] = "Тема", ["set_theme_system"] = "Системная",
        ["set_theme_light"] = "Светлая", ["set_theme_dark"] = "Тёмная", ["set_lang"] = "Язык",
        ["set_scale"] = "Масштаб интерфейса", ["set_fastboot"] = "Путь к fastboot (необязательно)",
        ["set_updates"] = "Проверить обновления",
        ["upd_unconfigured"] = "Проверка обновлений не настроена (задайте AppInfo.Repository).",
        ["upd_latest"] = "У вас последняя версия.", ["upd_new"] = "Доступна новая версия: {0}",
        ["upd_failed"] = "Не удалось проверить обновления.",\n        ["upd_install"] = "Установить обновление", ["upd_downloading"] = "Загрузка и подготовка обновления…",\n        ["upd_asset_missing"] = "В релизе нет установщика для этой операционной системы.",\n        ["upd_process_path"] = "Не удалось определить путь к запущенной программе.",\n        ["upd_folder_error"] = "Не удалось определить папку программы.",\n        ["upd_hash_failed"] = "SHA-256 скачанного архива не совпадает.",\n        ["upd_archive_invalid"] = "В скачанном архиве не найден исполняемый файл установщика.",\n        ["upd_helper_failed"] = "Не удалось запустить помощник обновления.",\n        ["upd_platform_unsupported"] = "Автообновление поддерживается только в Windows и Linux x64.",\n        ["upd_version_invalid"] = "Релиз содержит некорректный номер версии.",\n        ["upd_preparing"] = "Обновление {0} готово. Программа закроется, заменит файлы и перезапустится.",\n        ["upd_install_failed"] = "Не удалось установить обновление: {0}",
        ["about_title"] = "О проекте",
        ["about_text"] = "Ubuntu Davinci Installer прошивает проверенный архив Ubuntu на Xiaomi Mi 9T (davinci) через Fastboot. Он проверяет архив и устройство и никогда не запускает скрипты из архива.",
        ["about_tools"] = "Требуются Android Platform Tools (fastboot).",
    };
}
