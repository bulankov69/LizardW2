using LizardLauncher.Models;

namespace LizardLauncher.Localization;

public static class Ui
{
    private static readonly Dictionary<string, (string En, string Ru)> Map = new()
    {
        ["Window.Title"] = (
            "LizardW2Hack — launcher",
            "LizardW2Hack — лаунчер"),

        ["App.ShortName"] = (
            "LizardW2Hack",
            "LizardW2Hack"),

        ["App.Tagline"] = (
            "Find Unity games (Il2CPP or Mono), attach Doorstop+Lizard, tweak hooks — from one launcher.",
            "Поиск Unity-игр (Il2CPP или Mono), Doorstop+Lizard, хуки и логи — из одного лаунчера."),

        ["Disclaimer.WindowTitle"] = (
            "Notice",
            "Уведомление"),

        ["Disclaimer.Heading"] = (
            "Before you continue",
            "Прежде чем продолжить"),

        ["Disclaimer.Body"] = (
            "This launcher does not always work: games and Unity versions differ, and edge cases are common.\n\nIf you can help — testing, bug reports, pull requests — check out the project on GitHub (PotJoke/LizardW2Hack). Contributions are very welcome.",
            "Лаунчер работает не всегда: игры и версии Unity разные, нестандартные случаи встречаются часто.\n\nЕсли можете помочь — тестирование, issues, pull requests — загляните в репозиторий на GitHub (PotJoke/LizardW2Hack). Любая помощь приветствуется."),

        ["Disclaimer.Checkbox"] = (
            "Don't show this message again",
            "Больше не показывать это сообщение"),

        ["Disclaimer.Ok"] = (
            "Continue",
            "Продолжить"),

        ["Update.WindowTitle"] = (
            "Update",
            "Обновление"),

        ["Update.Available.Title"] = (
            "Update available",
            "Доступно обновление"),

        ["Update.Btn.Later"] = (
            "Not now",
            "Позже"),

        ["Update.Btn.Download"] = (
            "Open download",
            "Открыть загрузку"),

        ["Update.Available.Body"] = (
            "Release {0} is available on GitHub (you have {1}). Open the ZIP download in your browser?\n\nIf there are several archives, the preferred launcher ZIP is chosen when its file name contains \"launcher\" or \"lizard\".",
            "На GitHub опубликован релиз {0} (у вас {1}). Открыть загрузку ZIP в браузере?\n\nЕсли вложений несколько, предпочитается архив с «launcher» или «lizard» в имени файла."),

        ["Intro"] = (
            "Unity Il2CPP: GameAssembly.dll + global-metadata.dat. Unity Mono: *_Data/Managed/Assembly-CSharp.dll (no GameAssembly). Doorstop files from Release\\x64 or Release\\x86 are copied next to the game .exe.",
            "Il2CPP: GameAssembly.dll и global-metadata.dat. Mono: *_Data/Managed/Assembly-CSharp.dll (без GameAssembly). Doorstop из Release\\x64 или Release\\x86 копируется рядом с .exe."),

        ["List.Hint"] = (
            "Click a game (or focus the list and press Enter) to open it: big Launch, info, hooks config, and session log.",
            "Клик по игре или Enter на выбранной строке: крупный «Запуск», инфо, конфиг хуков и лог."),

        ["Search.Label"] = (
            "Search:",
            "Поиск:"),

        ["Search.Tooltip"] = (
            "Filter the list by game title.",
            "Фильтр списка по названию игры."),

        ["List.SectionTitle"] = (
            "Your games",
            "Ваши игры"),

        ["List.Stats"] = (
            "Showing {0} of {1}",
            "Показано {0} из {1}"),

        ["Btn.ClearSearch"] = (
            "Clear",
            "Сбросить"),

        ["Btn.CopyPath"] = (
            "Copy path",
            "Копировать путь"),

        ["Btn.CopyPath.Tooltip"] = (
            "Copy game folder path to clipboard",
            "Скопировать каталог игры в буфер"),

        ["Btn.Back"] = (
            "← Back to list",
            "← К списку"),

        ["Tab.Info"] = (
            "Info",
            "Инфо"),

        ["Tab.Logs"] = (
            "Logs",
            "Логи"),

        ["Tab.Config"] = (
            "Configuration",
            "Конфигурация"),

        ["Tab.Explorer"] = (
            "Explorer",
            "Исследование"),

        ["Explorer.Hint"] = (
            "The first methods from metadata load automatically (up to {0} rows). Set rows per page (1–100) and Apply, or press Search to pick up a valid value from the box. Use Previous / Next or Page + Go. Filter with the search box (Il2CPP offline, same idea as the in-game Explorer).",
            "Первые методы из метаданных подгружаются сами (до {0} строк). Число строк на страницу (1–100): «Применить» или сразу «Найти» подхватит корректное значение из поля. «Назад» / «Вперёд» или «Страница» + «Перейти». Поле поиска сужает выбор (Il2CPP, оффлайн, как игровой проводник)."),

        ["Explorer.Hint.Mono"] = (
            "The first methods load automatically (up to {0} rows). Set rows per page (1–100) and Apply, or press Search to pick up a valid value from the box. Use Previous / Next or Page + Go. Filter across Managed/*.dll (Unity Mono). Hook names use Type$$Method like Il2CPP after adding from Explorer.",
            "Первые методы подгружаются сами (до {0} строк). Число строк на страницу (1–100): «Применить» или «Найти» подхватит корректное значение. «Назад» / «Вперёд» или «Страница» + «Перейти». Поиск по Managed (*.dll, Unity Mono). Имена хуков — Type$$Method, как у Il2CPP, после добавления из проводника."),

        ["Explorer.Search"] = (
            "Search",
            "Найти"),

        ["Explorer.BridgeMissing"] = (
            "LizardMetadataBridge.dll was not found next to Lizard.dll in the launcher payload folder that matches this app (x64 or x86 — same bitness as the launcher process, not the game). Rebuild with build.ps1 or copy the DLL.",
            "Не найден LizardMetadataBridge.dll рядом с Lizard.dll в папке комплекта той же разрядности, что и лаунчер (x64 или x86 — как у процесса приложения, не как у игры). Пересоберите через build.ps1 или скопируйте DLL."),

        ["Explorer.QueryEmpty"] = (
            "Leave the box empty to list the first methods again, or enter a filter.",
            "Оставьте поле пустым, чтобы снова показать первые методы, или введите фильтр."),

        ["Explorer.Status.Browse"] = (
            "Loaded {0} method(s) in memory (cap {1}). Refine with the search box if needed.",
            "В памяти загружено {0} метод(ов) (лимит {1}). При необходимости уточните поиском."),

        ["Explorer.Pager.Line"] = (
            "Page {0} of {1} — {2} per page.",
            "Стр. {0} из {1} — по {2} на экране."),

        ["Explorer.Btn.PrevPage"] = (
            "Previous",
            "Назад"),

        ["Explorer.Btn.NextPage"] = (
            "Next",
            "Вперёд"),

        ["Explorer.Label.Page"] = (
            "Page",
            "Страница"),

        ["Explorer.Label.PerPage"] = (
            "Rows per page",
            "Строк на стр."),

        ["Explorer.Label.MemberFilter"] = (
            "Type",
            "Тип"),

        ["Explorer.Label.ReturnFilter"] = (
            "Return contains",
            "Возврат содержит"),

        ["Explorer.Filter.All"] = (
            "All",
            "Все"),

        ["Explorer.Filter.Functions"] = (
            "Functions",
            "Функции"),

        ["Explorer.Filter.Fields"] = (
            "Fields",
            "Поля"),

        ["Explorer.Btn.GoPage"] = (
            "Go",
            "Перейти"),

        ["Explorer.Btn.ApplyPageSize"] = (
            "Apply",
            "Применить"),

        ["Explorer.Status.BadPageSize"] = (
            "Use a whole number from {0} to {1} for rows per page.",
            "Укажите целое число строк на страницу от {0} до {1}."),

        ["Explorer.Status.Working"] = (
            "Searching…",
            "Поиск…"),

        ["Explorer.Status.Hits"] = (
            "{0} hit(s).",
            "Найдено совпадений: {0}."),

        ["Explorer.Status.None"] = (
            "No matches.",
            "Совпадений нет."),

        ["Explorer.Status.Error"] = (
            "Search failed: {0}",
            "Ошибка поиска: {0}"),

        ["Explorer.Ctx.AddToConfig"] = (
            "Add to hooks config",
            "Добавить в конфиг хуков"),

        ["Explorer.Ctx.RemoveFromConfig"] = (
            "Remove from hooks config",
            "Убрать из конфига хуков"),

        ["Explorer.ConfigNeedVisualMode"] = (
            "Switch off “Edit as plain text” on the Configuration tab to add hooks from Explorer, or paste the symbol manually.",
            "Отключите «Редактировать как текст» на вкладке конфигурации, чтобы добавлять хуки из проводника, либо вставьте символ вручную."),

        ["Explorer.ConfigToggleHint"] = (
            "Add or remove this method in the hook list (press Save on Configuration to write LizardHooks.txt).",
            "Добавить или убрать метод в списке хуков (на вкладке конфигурации нажмите «Сохранить», чтобы записать LizardHooks.txt)."),

        ["Explorer.Col.Return"] = (
            "Return",
            "Тип"),

        ["Explorer.Col.Method"] = (
            "Method",
            "Метод"),

        ["Explorer.Col.Params"] = (
            "Params",
            "Параметры"),

        ["Explorer.Col.Rva"] = (
            "RVA",
            "RVA"),

        ["Btn.RefreshLogs"] = (
            "Refresh log",
            "Обновить лог"),

        ["Btn.ClearLogs"] = (
            "Clear log",
            "Очистить лог"),

        ["Btn.OpenGameFolder"] = (
            "Open game folder",
            "Открыть папку игры"),

        ["Btn.SaveConfig"] = (
            "Save",
            "Сохранить"),

        ["Btn.ReloadConfig"] = (
            "Reload from disk",
            "Перечитать с диска"),

        ["Btn.FillFromExample"] = (
            "Load example template",
            "Подставить пример из шаблона"),

        ["Btn.RemoveConfigHook"] = (
            "Remove selected hook",
            "Удалить выбранный хук"),

        ["Chk.ConfigAutoSave"] = (
            "Auto-save config",
            "Автосохранение конфига"),

        ["Chk.ConfigAutoReload"] = (
            "Auto-refresh from disk",
            "Автообновление с диска"),

        ["Log.Missing"] = (
            "LizardSession.log not found yet (log appears after you run the game with Lizard).",
            "LizardSession.log пока нет (файл появится после запуска игры с Lizard)."),

        ["Log.TruncatedHead"] = (
            "… Log file is large; showing the last ~384 KB only.",
            "… Файл большой; показаны только последние ~384 КБ."),

        ["Log.ReadError"] = (
            "Could not read log: {0}",
            "Не удалось прочитать лог: {0}"),

        ["Msg.ConfigSaved"] = (
            "LizardHooks.txt saved.",
            "LizardHooks.txt сохранён."),

        ["Msg.ConfigSavedTitle"] = (
            "Config",
            "Конфиг"),

        ["Msg.ConfigSaveError"] = (
            "Could not save config",
            "Не удалось сохранить конфиг"),

        ["Msg.ConfigLoadError"] = (
            "Could not load config",
            "Не удалось загрузить конфиг"),

        ["Config.MissingFile"] = (
            "LizardHooks.txt does not exist yet. You can paste content and Save, or install the mod with “copy from example”.",
            "LizardHooks.txt ещё нет. Можно вставить текст и сохранить, или установить мод с копированием из примера."),

        ["Config.EditAsPlainText"] = (
            "Edit as plain text (LizardHooks.txt)",
            "Редактировать как текстовый файл (LizardHooks.txt)"),

        ["Config.Hint.SelectHook"] = (
            "Select a hook on the left to edit its flags and prototype.",
            "Слева выберите хук, чтобы менять параметры через форму."),

        ["Config.Hint.Empty"] = (
            "LizardHooks.txt is empty. Add hooks from Explorer or load the example template.",
            "LizardHooks.txt пуст. Добавьте хуки из вкладки «Исследование» или загрузите шаблон."),

        ["Config.Field.DisplayName"] = (
            "Display name",
            "Отображаемое имя"),

        ["Config.Field.Enabled"] = (
            "Enabled",
            "Включено"),

        ["Config.EnabledOnStartLabel"] = (
            "Enabled on startup",
            "Включать при запуске"),

        ["Config.Field.ParamCount"] = (
            "param_count",
            "param_count"),

        ["Config.Field.SignatureKind"] = (
            "Detour prototype (DWORD* layout)",
            "Прототип места установки (раскладка DWORD*)"),

        ["Config.Field.ReturnLiteral"] = (
            "return (stub)",
            "return (заглушка)"),

        ["Config.Field.ReturnHint"] = (
            "Examples: true/false, 123, 3.14, \"hello\". Quoted text is treated as text return.",
            "Примеры: true/false, 123, 3.14, \"hello\". Текст указывайте в кавычках."),

        ["Config.Field.LogLine"] = (
            "Log line (printf)",
            "Строка в лог (printf)"),

        ["Config.Field.NativeSymbol"] = (
            "IL2CPP method (read-only)",
            "Символ IL2CPP (только чтение)"),

        ["Config.Field.Type"] = (
            "field_type",
            "field_type"),

        ["Config.Field.Value"] = (
            "value",
            "value"),

        ["Config.Field.Update"] = (
            "update",
            "update"),

        ["Config.Field.IntervalMs"] = (
            "interval_ms",
            "interval_ms"),

        ["Config.Field.InstancePtr"] = (
            "instance_ptr (optional)",
            "instance_ptr (необязательно)"),

        ["Config.ParsePlainFailed"] = (
            "No Il2CPP hook blocks (…$$method…) were found in the text. Fix the file or stay in plain-text mode.",
            "В тексте не найдено блоков хуков IL2CPP (…$$метод…). Исправьте файл или оставьтесь в режиме текста."),

        ["Config.Sig.BoolMethod"] = (
            "1× DWORD* (static)",
            "1× DWORD* (статический)"),

        ["Config.Sig.BoolThisMethod"] = (
            "2× DWORD* (this + method)",
            "2× DWORD* (this + method)"),

        ["Config.Sig.BoolThisScenes"] = (
            "3× DWORD* (BuildSettings.Scenes)",
            "3× DWORD* (BuildSettings.Scenes)"),

        ["Config.Sig.BoolThis4"] = (
            "4× DWORD*",
            "4× DWORD*"),

        ["Config.Sig.BoolThis5"] = (
            "5× DWORD*",
            "5× DWORD*"),

        ["Msg.ExampleMissing"] = (
            "LizardHooks.txt.example was not found next to the launcher.",
            "Рядом с лаунчером не найден LizardHooks.txt.example."),

        ["Btn.LaunchGame"] = (
            "Launch game",
            "Запустить игру"),

        ["Game.Running"] = (
            "running",
            "запущено"),

        ["Ctx.Launch"] = (
            "Launch game",
            "Запуск"),

        ["Ctx.InstallMod"] = (
            "Install mod",
            "Установить мод"),

        ["Ctx.UninstallMod"] = (
            "Uninstall mod",
            "Удалить мод"),

        ["Ctx.AddFavorite"] = (
            "Add to favorites",
            "В избранное"),

        ["Ctx.RemoveFavorite"] = (
            "Remove from favorites",
            "Убрать из избранного"),

        ["Btn.CloseGame"] = (
            "Close game",
            "Закрыть игру"),

        ["Ctx.CloseGame"] = (
            "Close game",
            "Закрыть игру"),

        ["Msg.CloseGameTitle"] = (
            "Close game",
            "Закрытие игры"),

        ["Msg.CloseGameConfirm"] = (
            "Terminate this game process (and its child processes)? Unsaved progress may be lost.",
            "Завершить процесс игры (и дочерние процессы)? Несохранённый прогресс может быть потерян."),

        ["Msg.CloseGameNotRunning"] = (
            "The game does not appear to be running (process not found).",
            "Игра не найдена среди запущенных процессов."),

        ["Msg.LaunchError"] = (
            "Could not start the game: {0}",
            "Не удалось запустить игру: {0}"),

        ["Msg.ExeMissing"] = (
            "Game executable not found.",
            "Исполняемый файл игры не найден."),

        ["Btn.Scan"] = (
            "Scan disks (Steam / Epic / GOG)",
            "Сканировать диски (Steam / Epic / GOG)"),

        ["Btn.AddFolder"] = (
            "Add folder…",
            "Добавить папку…"),

        ["Btn.Install"] = (
            "Install",
            "Установить"),

        ["Btn.Uninstall"] = (
            "Uninstall",
            "Удалить"),

        ["Btn.Cancel"] = (
            "Cancel",
            "Отмена"),

        ["Chk.CopyHooks"] = (
            "Copy LizardHooks.txt from the example if missing",
            "Копировать LizardHooks.txt из примера, если файла нет"),

        ["Chk.RemoveHooks"] = (
            "Also delete LizardHooks.txt when uninstalling",
            "При удалении также стереть LizardHooks.txt"),

        ["Chk.QuietLaunch"] = (
            "Quiet launch",
            "Тихий запуск"),

        ["Chk.DeferredInjectInstall"] = (
            "Inject after the game starts (no winhttp; often more stable)",
            "Инжект после запуска игры (без winhttp; часто стабильнее)"),

        ["Msg.LaunchProcessNull"] = (
            "The operating system did not return a process handle for the game.",
            "Операционная система не вернула процесс для игры."),

        ["Msg.DeferredInjectGameExitedEarly"] = (
            "The game process exited before injection could run.",
            "Процесс игры завершился до инжекта."),

        ["Msg.DeferredInjectGameExitedEarlyDetail"] = (
            "The started game process exited before injection could run (starter pid {0}, exit code {1}, replacement process found: {2}).",
            "Запущенный процесс игры завершился до инжекта (стартовый pid {0}, код выхода {1}, найден процесс-замена: {2})."),

        ["Msg.DeferredInjectMissingLizardDll"] = (
            "Lizard.dll was not found in the game folder after launch.",
            "В каталоге игры не найден Lizard.dll после запуска."),

        ["Err.MissingInjectTool"] = (
            "Injection helper is missing: {0}",
            "Не найден помощник инжекта: {0}"),

        ["Err.MissingInjectToolPayload"] = (
            "Deferred inject requires LizardInject.exe next to the mod files. Missing: {0}",
            "Для инжекта после запуска нужен LizardInject.exe рядом с файлами мода. Нет файла: {0}"),

        ["Msg.InjectProcessNull"] = (
            "Could not start the injection helper process.",
            "Не удалось запустить процесс помощника инжекта."),

        ["Msg.InjectTimeout"] = (
            "Injection helper timed out.",
            "Помощник инжекта не завершился по таймауту."),

        ["Msg.InjectFailedCode"] = (
            "Injection failed (exit code {0}).",
            "Инжект завершился с ошибкой (код {0})."),

        ["Msg.InjectFailedDetail"] = (
            "Injection failed (exit code {0}): {1}",
            "Инжект завершился с ошибкой (код {0}): {1}"),

        ["Msg.InjectSpawnError"] = (
            "Could not run the injection helper: {0}",
            "Не удалось выполнить помощника инжекта: {0}"),

        ["Lang.Label"] = (
            "Language:",
            "Язык:"),

        ["Github.Prefix"] = (
            "GitHub:",
            "GitHub:"),

        ["Github.AuthorTooltip"] = (
            "https://github.com/PotJoke",
            "https://github.com/PotJoke"),

        ["Github.RepoTooltip"] = (
            "https://github.com/PotJoke/LizardW2Hack",
            "https://github.com/PotJoke/LizardW2Hack"),

        ["Github.LauncherVersion"] = (
            "Launcher {0}",
            "Лаунчер {0}"),

        ["Btn.Info"] = (
            "Info",
            "Сведения"),

        ["LauncherInfo.WindowTitle"] = (
            "About this launcher",
            "О лаунчере"),

        ["LauncherInfo.Title"] = (
            "Project and version",
            "Проект и версия"),

        ["LauncherInfo.Btn.Close"] = (
            "Close",
            "Закрыть"),

        ["Col.Runtime"] = (
            "Runtime",
            "Рантайм"),

        ["Runtime.Il2Cpp"] = (
            "Il2CPP",
            "Il2CPP"),

        ["Runtime.Mono"] = (
            "Mono",
            "Mono"),

        ["Meta.MonoScripting"] = (
            "Mono scripting (managed Assembly-CSharp)",
            "Mono (Assembly-CSharp, управляемый код)"),

        ["Col.Game"] = (
            "Game",
            "Игра"),

        ["Col.Source"] = (
            "Source",
            "Источник"),

        ["Src.Steam"] = (
            "Steam",
            "Steam"),

        ["Src.Epic"] = (
            "Epic Games",
            "Epic Games"),

        ["Src.Gog"] = (
            "GOG",
            "GOG"),

        ["Src.Custom"] = (
            "Custom",
            "Папка (вручную)"),

        ["Src.Other"] = (
            "Other",
            "Другое"),

        ["Col.Arch"] = (
            "Arch.",
            "Арх."),

        ["Col.Meta"] = (
            "meta",
            "meta"),

        ["Col.Mod"] = (
            "Mod",
            "Мод"),

        ["Details.Header"] = (
            "Details",
            "Детали"),

        ["Details.Folder"] = (
            "Folder",
            "Каталог"),

        ["Details.Exe"] = (
            "EXE",
            "EXE"),

        ["Details.Compat"] = (
            "Compatibility",
            "Совместимость"),

        ["Details.ProcessArch"] = (
            "Process architecture: {0}",
            "Разрядность процесса: {0}"),

        ["Details.Il2Cpp"] = (
            "Il2CPP: yes",
            "Il2CPP: да"),

        ["Details.RuntimeMono"] = (
            "Mono scripting backend",
            "Скриптовый бэкенд Mono"),

        ["InstalledYes"] = (
            "yes",
            "да"),

        ["InstalledNo"] = (
            "no",
            "нет"),

        ["Status.PayloadMissing"] = (
            "Build payload not found: keep LizardW2Hack.exe in the same folder as the x64 and x86 directories (as after build.ps1: Release with Release\\x64 and Release\\x86).",
            "Сборки не найдены: положите LizardW2Hack.exe в одну папку с каталогами x64 и x86 (как после build.ps1: корень Release с Release\\x64 и Release\\x86)."),

        ["Status.PayloadOk"] = (
            "Artifacts: {0}   ({1}, {2})",
            "Каталог артефактов: {0}   ({1}, {2})"),

        ["Status.ArtifactsShort"] = (
            "Artifacts: {0}",
            "Каталог артефактов: {0}"),

        ["Status.ScanResult"] = (
            "Games found: {0}.  {1}",
            "Найдено игр: {0}.  {1}"),

        ["Msg.ScanError"] = (
            "Scan error",
            "Ошибка сканирования"),

        ["Msg.FolderTitle"] = (
            "Folder",
            "Папка"),

        ["Msg.FolderEmpty"] = (
            "No supported Unity game in the folder (Il2CPP: GameAssembly.dll + global-metadata.dat; Mono: *_Data/Managed/Assembly-CSharp.dll, no GameAssembly).",
            "В папке не найдена поддерживаемая Unity-сборка (Il2CPP: GameAssembly.dll + global-metadata.dat; Mono: *_Data/Managed/Assembly-CSharp.dll без GameAssembly)."),

        ["Msg.FolderAdded"] = (
            "Added: {0}.",
            "Добавлено: {0}."),

        ["Msg.Error"] = (
            "Error",
            "Ошибка"),

        ["Msg.CannotInstall"] = (
            "Cannot install",
            "Нельзя установить"),

        ["Msg.InstallDone"] = (
            "Doorstop and Lizard files were copied to the game folder.",
            "Файлы Doorstop и Lizard скопированы в каталог игры."),

        ["Msg.InstallTitle"] = (
            "Install",
            "Установка"),

        ["Msg.InstallOptions"] = (
            "Choose how to copy the mod files into the game folder.",
            "Выберите, как установить файлы мода в каталог игры."),

        ["Msg.InstallError"] = (
            "Install error",
            "Ошибка установки"),

        ["Msg.UninstallConfirm"] = (
            "Remove Lizard files (Lizard.dll, LizardMetadataBridge.dll, Doorstop.dll, Doorstop.Mono.dll, winhttp.dll, doorstop_config.ini) from the game folder?",
            "Удалить файлы Lizard (Lizard.dll, LizardMetadataBridge.dll, Doorstop.dll, Doorstop.Mono.dll, winhttp.dll, doorstop_config.ini) из каталога игры?"),

        ["Msg.UninstallTitle"] = (
            "Confirm",
            "Подтверждение"),

        ["Msg.UninstallOptions"] = (
            "Choose which files should be removed from the game folder.",
            "Выберите, какие файлы нужно удалить из каталога игры."),

        ["Msg.UninstallDone"] = (
            "Removal completed (files that could be deleted).",
            "Удаление выполнено (доступные файлы)."),

        ["Msg.UninstallDoneTitle"] = (
            "Uninstall",
            "Удаление"),

        ["FolderDialog.Hint"] = (
            "Game folder (where GameAssembly.dll is)",
            "Каталог с игрой (где лежит GameAssembly.dll)"),

        ["Err.NoX64"] = (
            "No x64 build: Release\\x64 with Lizard.dll is missing. Run build.ps1 -Platform x64 or Both.",
            "Нет сборки x64: в каталоге Release отсутствует папка x64 с Lizard.dll. Соберите build.ps1 -Platform x64 или Both."),

        ["Err.NoX86"] = (
            "No x86 build: Release\\x86 with Lizard.dll is missing. Run build.ps1 -Platform x86 or Both.",
            "Нет сборки x86: в каталоге Release отсутствует папка x86 с Lizard.dll. Соберите build.ps1 -Platform x86 или Both."),

        ["Err.MissingPayloadFile"] = (
            "Missing file in build folder: {0}",
            "В папке сборки не хватает файла: {0}"),

        ["Meta.Unreadable"] = (
            "metadata: could not read version",
            "metadata: не удалось прочитать версию"),

        ["Meta.RangeOk"] = (
            "metadata v{0}: expected compatible",
            "metadata v{0}: ожидаемо совместимо"),

        ["Meta.Ge32"] = (
            "metadata v{0}: resolver may need updates (≥32)",
            "metadata v{0}: может потребоваться доработка резолвера (≥32)"),

        ["Meta.Old"] = (
            "metadata v{0}: very old or unusual layout — verify manually",
            "metadata v{0}: очень старая/нестандартная разметка — проверьте вручную"),
    };

    public static UiLanguage Language { get; private set; } = UiLanguage.English;

    public static void SetLanguage(UiLanguage lang)
    {
        if (Language == lang)
            return;
        Language = lang;
    }

    public static string T(string key)
    {
        if (!Map.TryGetValue(key, out var pair))
            return key;
        return Language == UiLanguage.Russian ? pair.Ru : pair.En;
    }

    public static string Format(string key, params object?[] args)
    {
        var fmt = T(key);
        return string.Format(fmt, args);
    }

    public static string SourceKindLabel(GameSourceKind kind) =>
        T(kind switch
        {
            GameSourceKind.Steam => "Src.Steam",
            GameSourceKind.EpicGames => "Src.Epic",
            GameSourceKind.GogGalaxy => "Src.Gog",
            GameSourceKind.CustomFolder => "Src.Custom",
            _ => "Src.Other",
        });
}
