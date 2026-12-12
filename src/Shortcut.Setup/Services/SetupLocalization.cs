namespace Shortcut.Setup.Services;

public sealed record SetupLanguageOption(string Code, string NativeName)
{
    public override string ToString() => NativeName;
}

public static class SetupLocalization
{
    public static readonly IReadOnlyList<SetupLanguageOption> Languages = new[]
    {
        new SetupLanguageOption("en", "English"),
        new SetupLanguageOption("tr", "Türkçe"),
        new SetupLanguageOption("ru", "Русский"),
        new SetupLanguageOption("zh-CN", "简体中文")
    };

    private static readonly Dictionary<string, Dictionary<string, string>> Strings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = new()
        {
            ["WindowTitle"] = "Shortcut Setup",
            ["Subtitle"] = "v1.0.0 Setup",
            ["Step_Welcome"] = "Welcome",
            ["Step_License"] = "License",
            ["Step_Options"] = "Options",
            ["Step_Install"] = "Install",
            ["Step_Complete"] = "Finish",

            ["Welcome_Title"] = "Install Shortcut for Windows",
            ["Welcome_Desc"] = "A fast, native Windows 10 & 11 launcher for applications, files, system commands, favorites, and privacy-first clipboard history.",
            ["Welcome_Feature1"] = "Instant Alt + Space universal search with fuzzy typo tolerance",
            ["Welcome_Feature2"] = "Authentic Windows 11 Fluent Design with Light & Dark themes",
            ["Welcome_Feature3"] = "100% local SQLite storage with zero telemetry or background bloat",
            ["Welcome_LanguageLabel"] = "Setup & App Language",

            ["License_Title"] = "License Agreement",
            ["License_Desc"] = "Shortcut is free, open-source software licensed under the MIT License. Please review and accept the terms to continue.",
            ["License_Accept"] = "I have read and accept the MIT License Agreement",

            ["Options_Title"] = "Installation Options",
            ["Options_Desc"] = "Choose where Shortcut will be installed and configure Windows integration.",
            ["Options_FolderLabel"] = "Install location",
            ["Options_Browse"] = "Browse...",
            ["Options_Startup_Title"] = "Start Shortcut automatically with Windows",
            ["Options_Startup_Desc"] = "Runs quietly in the system tray when you sign in",
            ["Options_Desktop_Title"] = "Create Desktop shortcut",
            ["Options_Desktop_Desc"] = "Adds a quick launch icon on your Windows desktop",
            ["Options_StartMenu_Title"] = "Create Start Menu shortcut",
            ["Options_StartMenu_Desc"] = "Makes Shortcut searchable from the Windows Start Menu",
            ["Options_InstalledApps_Title"] = "Register in Windows Installed Apps",
            ["Options_InstalledApps_Desc"] = "Enables clean removal from Windows Settings → Installed Apps",

            ["Installing_Title"] = "Installing Shortcut",
            ["Installing_Desc"] = "Please wait while Shortcut is installed on your PC...",
            ["Progress_Stopping"] = "Closing any running Shortcut instance...",
            ["Progress_Preparing"] = "Preparing installation folder...",
            ["Progress_Extracting"] = "Installing Shortcut application files...",
            ["Progress_Uninstaller"] = "Setting up Windows uninstaller...",
            ["Progress_Shortcuts"] = "Creating Start Menu and Desktop shortcuts...",
            ["Progress_Configuring"] = "Applying Windows startup and preferences...",
            ["Progress_Done"] = "Installation complete!",

            ["Complete_Title"] = "Shortcut is ready to use",
            ["Complete_Desc"] = "Shortcut has been installed cleanly on your computer. Press Alt + Space anytime to summon the launcher.",
            ["Complete_LaunchNow"] = "Launch Shortcut now",
            ["Complete_ErrorTitle"] = "Installation Failed",

            ["Uninstall_Title"] = "Uninstall Shortcut",
            ["Uninstall_Desc"] = "This will remove Shortcut and its Windows shortcuts from your computer.",
            ["Uninstall_RemoveData"] = "Also delete local settings, favorites, and clipboard history",
            ["Uninstall_Button"] = "Uninstall",
            ["Uninstall_Stopping"] = "Stopping Shortcut...",
            ["Uninstall_Shortcuts"] = "Removing shortcuts and Windows registry entries...",
            ["Uninstall_Files"] = "Removing application files...",
            ["Uninstall_UserData"] = "Removing local user data...",
            ["Uninstall_Done"] = "Shortcut has been uninstalled cleanly.",

            ["Btn_Back"] = "Back",
            ["Btn_Next"] = "Continue",
            ["Btn_Install"] = "Install",
            ["Btn_Finish"] = "Finish",
            ["Btn_Close"] = "Close",
            ["Btn_Cancel"] = "Cancel",
            ["On"] = "On",
            ["Off"] = "Off"
        },

        ["tr"] = new()
        {
            ["WindowTitle"] = "Shortcut Kurulumu",
            ["Subtitle"] = "v1.0.0 Kurulum",
            ["Step_Welcome"] = "Başlangıç",
            ["Step_License"] = "Lisans",
            ["Step_Options"] = "Seçenekler",
            ["Step_Install"] = "Kurulum",
            ["Step_Complete"] = "Tamamlandı",

            ["Welcome_Title"] = "Windows için Shortcut'ı Kurun",
            ["Welcome_Desc"] = "Uygulamalar, dosyalar, sistem komutları, favoriler ve gizlilik odaklı pano geçmişi için hızlı ve doğal Windows 10 & 11 başlatıcısı.",
            ["Welcome_Feature1"] = "Yazım hatası toleranslı anlık Alt + Space evrensel arama",
            ["Welcome_Feature2"] = "Açık ve Koyu temalı doğal Windows 11 Fluent tasarımı",
            ["Welcome_Feature3"] = "Telemetrisiz, %100 yerel SQLite depolama ve düşük kaynak kullanımı",
            ["Welcome_LanguageLabel"] = "Kurulum ve Uygulama Dili",

            ["License_Title"] = "Kullanıcı Lisans Sözleşmesi",
            ["License_Desc"] = "Shortcut, MIT Lisansı altında ücretsiz ve açık kaynaklı bir yazılımdır. Devam etmek için lütfen sözleşmeyi okuyup onaylayın.",
            ["License_Accept"] = "MIT Lisans Sözleşmesi şartlarını okudum ve kabul ediyorum",

            ["Options_Title"] = "Kurulum Seçenekleri",
            ["Options_Desc"] = "Shortcut'ın kurulacağı klasörü ve Windows entegrasyon ayarlarını seçin.",
            ["Options_FolderLabel"] = "Kurulum klasörü",
            ["Options_Browse"] = "Gözat...",
            ["Options_Startup_Title"] = "Windows başlarken Shortcut otomatik açılsın",
            ["Options_Startup_Desc"] = "Oturum açıldığında sistem tepsisinde sessizce başlar",
            ["Options_Desktop_Title"] = "Masaüstü kısayolu oluştur",
            ["Options_Desktop_Desc"] = "Windows masaüstüne hızlı erişim simgesi ekler",
            ["Options_StartMenu_Title"] = "Başlat Menüsü kısayolu oluştur",
            ["Options_StartMenu_Desc"] = "Shortcut'ın Windows Başlat Menüsü'nde görünmesini sağlar",
            ["Options_InstalledApps_Title"] = "Windows Yüklü Uygulamalar'a kaydet",
            ["Options_InstalledApps_Desc"] = "Windows Ayarlar → Yüklü Uygulamalar üzerinden temiz kaldırma sağlar",

            ["Installing_Title"] = "Shortcut Kuruluyor",
            ["Installing_Desc"] = "Lütfen Shortcut bilgisayarınıza kurulurken bekleyin...",
            ["Progress_Stopping"] = "Çalışan Shortcut örneği kapatılıyor...",
            ["Progress_Preparing"] = "Kurulum klasörü hazırlanıyor...",
            ["Progress_Extracting"] = "Shortcut uygulama dosyaları kuruluyor...",
            ["Progress_Uninstaller"] = "Windows kaldırıcısı yapılandırılıyor...",
            ["Progress_Shortcuts"] = "Başlat Menüsü ve Masaüstü kısayolları oluşturuluyor...",
            ["Progress_Configuring"] = "Windows başlangıç ve dil tercihleri uygulanıyor...",
            ["Progress_Done"] = "Kurulum tamamlandı!",

            ["Complete_Title"] = "Shortcut kullanıma hazır",
            ["Complete_Desc"] = "Shortcut bilgisayarınıza başarıyla kuruldu. Başlatıcıyı açmak için istediğiniz zaman Alt + Space tuşlarına basabilirsiniz.",
            ["Complete_LaunchNow"] = "Shortcut'ı şimdi başlat",
            ["Complete_ErrorTitle"] = "Kurulum Başarısız",

            ["Uninstall_Title"] = "Shortcut'ı Kaldır",
            ["Uninstall_Desc"] = "Bu işlem Shortcut uygulamasını ve Windows kısayollarını bilgisayarınızdan kaldıracaktır.",
            ["Uninstall_RemoveData"] = "Yerel ayarlarımı, favorilerimi ve pano geçmişimi de sil",
            ["Uninstall_Button"] = "Kaldır",
            ["Uninstall_Stopping"] = "Shortcut durduruluyor...",
            ["Uninstall_Shortcuts"] = "Kısayollar ve Windows kayıtları temizleniyor...",
            ["Uninstall_Files"] = "Uygulama dosyaları siliniyor...",
            ["Uninstall_UserData"] = "Yerel kullanıcı verileri siliniyor...",
            ["Uninstall_Done"] = "Shortcut bilgisayarınızdan temiz bir şekilde kaldırıldı.",

            ["Btn_Back"] = "Geri",
            ["Btn_Next"] = "Devam Et",
            ["Btn_Install"] = "Kur",
            ["Btn_Finish"] = "Bitir",
            ["Btn_Close"] = "Kapat",
            ["Btn_Cancel"] = "İptal",
            ["On"] = "Açık",
            ["Off"] = "Kapalı"
        },

        ["ru"] = new()
        {
            ["WindowTitle"] = "Установка Shortcut",
            ["Subtitle"] = "v1.0.0 Установка",
            ["Step_Welcome"] = "Приветствие",
            ["Step_License"] = "Лицензия",
            ["Step_Options"] = "Параметры",
            ["Step_Install"] = "Установка",
            ["Step_Complete"] = "Готово",

            ["Welcome_Title"] = "Установите Shortcut для Windows",
            ["Welcome_Desc"] = "Быстрый нативный лаунчер для Windows 10 и 11: приложения, файлы, системные команды, избранное и приватная история буфера обмена.",
            ["Welcome_Feature1"] = "Мгновенный поиск по Alt + Space с защитой от опечаток",
            ["Welcome_Feature2"] = "Аутентичный Windows 11 Fluent Design со светлой и тёмной темой",
            ["Welcome_Feature3"] = "Локальное хранилище SQLite без телеметрии и лишней нагрузки",
            ["Welcome_LanguageLabel"] = "Язык установки и приложения",

            ["License_Title"] = "Лицензионное соглашение",
            ["License_Desc"] = "Shortcut — бесплатное ПО с открытым исходным кодом под лицензией MIT. Пожалуйста, ознакомьтесь и примите условия.",
            ["License_Accept"] = "Я прочитал(а) и принимаю условия лицензии MIT",

            ["Options_Title"] = "Параметры установки",
            ["Options_Desc"] = "Выберите папку установки и настройте интеграцию с Windows.",
            ["Options_FolderLabel"] = "Папка установки",
            ["Options_Browse"] = "Обзор...",
            ["Options_Startup_Title"] = "Запускать Shortcut вместе с Windows",
            ["Options_Startup_Desc"] = "Тихий запуск в системном трее при входе в систему",
            ["Options_Desktop_Title"] = "Создать ярлык на рабочем столе",
            ["Options_Desktop_Desc"] = "Добавляет значок быстрого запуска на рабочий стол",
            ["Options_StartMenu_Title"] = "Создать ярлык в меню «Пуск»",
            ["Options_StartMenu_Desc"] = "Позволяет запускать Shortcut через поиск меню «Пуск»",
            ["Options_InstalledApps_Title"] = "Зарегистрировать в «Установленных приложениях»",
            ["Options_InstalledApps_Desc"] = "Позволяет чисто удалить программу через Параметры Windows",

            ["Installing_Title"] = "Установка Shortcut",
            ["Installing_Desc"] = "Подождите, пока Shortcut устанавливается на ваш компьютер...",
            ["Progress_Stopping"] = "Завершение запущенных копий Shortcut...",
            ["Progress_Preparing"] = "Подготовка папки установки...",
            ["Progress_Extracting"] = "Распаковка файлов приложения Shortcut...",
            ["Progress_Uninstaller"] = "Настройка программы удаления...",
            ["Progress_Shortcuts"] = "Создание ярлыков в меню «Пуск» и на рабочем столе...",
            ["Progress_Configuring"] = "Применение автозапуска и языковых настроек...",
            ["Progress_Done"] = "Установка успешно завершена!",

            ["Complete_Title"] = "Shortcut готов к работе",
            ["Complete_Desc"] = "Приложение успешно установлено. Нажимайте Alt + Space в любой момент для вызова поиска.",
            ["Complete_LaunchNow"] = "Запустить Shortcut сейчас",
            ["Complete_ErrorTitle"] = "Ошибка установки",

            ["Uninstall_Title"] = "Удаление Shortcut",
            ["Uninstall_Desc"] = "Приложение Shortcut и его ярлыки будут удалены с вашего компьютера.",
            ["Uninstall_RemoveData"] = "Также удалить настройки, избранное и историю буфера обмена",
            ["Uninstall_Button"] = "Удалить",
            ["Uninstall_Stopping"] = "Остановка Shortcut...",
            ["Uninstall_Shortcuts"] = "Удаление ярлыков и записей реестра...",
            ["Uninstall_Files"] = "Удаление файлов приложения...",
            ["Uninstall_UserData"] = "Удаление локальных данных пользователя...",
            ["Uninstall_Done"] = "Shortcut полностью удалён с компьютера.",

            ["Btn_Back"] = "Назад",
            ["Btn_Next"] = "Далее",
            ["Btn_Install"] = "Установить",
            ["Btn_Finish"] = "Готово",
            ["Btn_Close"] = "Закрыть",
            ["Btn_Cancel"] = "Отмена",
            ["On"] = "Вкл.",
            ["Off"] = "Выкл."
        },

        ["zh-CN"] = new()
        {
            ["WindowTitle"] = "Shortcut 安装程序",
            ["Subtitle"] = "v1.0.0 安装",
            ["Step_Welcome"] = "欢迎",
            ["Step_License"] = "许可协议",
            ["Step_Options"] = "安装选项",
            ["Step_Install"] = "正在安装",
            ["Step_Complete"] = "完成",

            ["Welcome_Title"] = "安装 Shortcut for Windows",
            ["Welcome_Desc"] = "专为 Windows 10 和 11 打造的原生快速启动器，一键检索应用、文件、系统命令、收藏夹与隐私剪贴板历史。",
            ["Welcome_Feature1"] = "按 Alt + Space 瞬间呼出，支持拼写容错模糊搜索",
            ["Welcome_Feature2"] = "原生 Windows 11 Fluent 设计，自动适配浅色与深色主题",
            ["Welcome_Feature3"] = "100% 本地 SQLite 存储，零遥测、低资源占用",
            ["Welcome_LanguageLabel"] = "安装及应用界面语言",

            ["License_Title"] = "用户许可协议",
            ["License_Desc"] = "Shortcut 是基于 MIT 开源协议发布的免费软件。请阅读并接受以下协议条款以继续安装。",
            ["License_Accept"] = "我已阅读并同意 MIT 开源许可协议条款",

            ["Options_Title"] = "安装选项",
            ["Options_Desc"] = "选择 Shortcut 的安装目录并配置 Windows 系统集成选项。",
            ["Options_FolderLabel"] = "安装目录",
            ["Options_Browse"] = "浏览...",
            ["Options_Startup_Title"] = "随 Windows 开机自动启动 Shortcut",
            ["Options_Startup_Desc"] = "登录系统时在任务栏托盘中静默运行",
            ["Options_Desktop_Title"] = "创建桌面快捷方式",
            ["Options_Desktop_Desc"] = "在 Windows 桌面上添加快速启动图标",
            ["Options_StartMenu_Title"] = "创建开始菜单快捷方式",
            ["Options_StartMenu_Desc"] = "方便通过 Windows 开始菜单查找和启动",
            ["Options_InstalledApps_Title"] = "注册到 Windows 已安装应用列表",
            ["Options_InstalledApps_Desc"] = "支持通过 Windows 设置 → 已安装的应用随时干净卸载",

            ["Installing_Title"] = "正在安装 Shortcut",
            ["Installing_Desc"] = "请稍候，正在将 Shortcut 安装到您的电脑...",
            ["Progress_Stopping"] = "正在关闭运行中的 Shortcut 进程...",
            ["Progress_Preparing"] = "正在准备安装目录...",
            ["Progress_Extracting"] = "正在写入 Shortcut 应用程序文件...",
            ["Progress_Uninstaller"] = "正在配置 Windows 卸载程序...",
            ["Progress_Shortcuts"] = "正在创建开始菜单与桌面快捷方式...",
            ["Progress_Configuring"] = "正在应用开机启动和语言偏好设置...",
            ["Progress_Done"] = "安装完成！",

            ["Complete_Title"] = "Shortcut 已准备就绪",
            ["Complete_Desc"] = "Shortcut 已成功安装到您的电脑。随时按下 Alt + Space 即可呼出快速启动器。",
            ["Complete_LaunchNow"] = "立即启动 Shortcut",
            ["Complete_ErrorTitle"] = "安装失败",

            ["Uninstall_Title"] = "卸载 Shortcut",
            ["Uninstall_Desc"] = "此操作将从您的电脑中移除 Shortcut 应用程序及相关快捷方式。",
            ["Uninstall_RemoveData"] = "同时删除本地设置、收藏夹与剪贴板历史数据",
            ["Uninstall_Button"] = "卸载",
            ["Uninstall_Stopping"] = "正在停止 Shortcut...",
            ["Uninstall_Shortcuts"] = "正在移除快捷方式与注册表项...",
            ["Uninstall_Files"] = "正在删除程序文件...",
            ["Uninstall_UserData"] = "正在清理本地用户数据...",
            ["Uninstall_Done"] = "Shortcut 已从您的电脑中彻底卸载。",

            ["Btn_Back"] = "上一步",
            ["Btn_Next"] = "继续",
            ["Btn_Install"] = "开始安装",
            ["Btn_Finish"] = "完成",
            ["Btn_Close"] = "关闭",
            ["Btn_Cancel"] = "取消",
            ["On"] = "开",
            ["Off"] = "关"
        }
    };

    public static IReadOnlyDictionary<string, string> GetDictionary(string langCode)
    {
        return Strings.TryGetValue(langCode, out var dict) ? dict : Strings["en"];
    }

    public static string Get(string langCode, string key)
    {
        var dict = GetDictionary(langCode);
        if (dict.TryGetValue(key, out string? val)) return val;
        return Strings["en"].TryGetValue(key, out string? fallback) ? fallback : key;
    }
}
