# LizardW2Hack

Проект для модификации Unity игр (**Il2CPP + Mono**). Из коробки ориентирован на Humans Are Not That Against LizardWoman 2, но **список хуков задаётся текстовым конфигом** и может быть переписан под другую игру.

## Оглавление

- [Описание](#описание)
- [Структура репозитория](#структура-репозитория)
- [Поддерживаемые версии Unity / IL2CPP](#поддерживаемые-версии-unity--il2cpp)
- [Конфигурация хуков `LizardHooks.txt`](#конфигурация-хуков-lizardhookstxt)
- [Консоль, меню, логотип](#консоль-меню-логотип)
  - [Три вкладки главного меню (1–3)](#три-вкладки-главного-меню-1–3)
- [Как это работает](#как-это-работает)
- [Сборка](#сборка)
- [Лаунчер (GUI)](#лаунчер-gui)
- [Использование](#использование)
- [Пример `doorstop_config.ini`](#пример-doorstop_configini)
- [Благодарности](#благодарности)

## Описание

Нативная DLL (`Lizard.dll`) загружается в процесс игры через **Unity Doorstop** и managed-bootstrap. Перехват методов делается через **MinHook**.

- Для **Il2CPP**: адреса методов находятся резолвером по `global-metadata.dat` + `GameAssembly.dll`.
- Для **Mono**: адреса и сигнатуры методов определяются в рантайме через Mono API.

> На текущем этапе Mono-инжект выполняется **вручную** (внешним инжектором), после чего проект работает в том же формате, что и в Il2CPP: те же вкладки, конфиг хуков, переключение ON/OFF и runtime-поиск методов.

Поведение каждого хука (какой метод, что логировать, что возвращать, включён ли при старте) задаётся в **`LizardHooks.txt`** в формате, похожем на объявление функции на C++.

## Структура репозитория

Код разнесён по трём корневым каталогам; **`Release\`** в репозитории не описывается здесь как «исходники» — это выход **`build.ps1`** (лаунчер + **`x64`** / **`x86`** payload).

| Каталог | Содержимое |
|---------|------------|
| **`Core/`** | **`Lizard/`** — нативная **`Lizard.dll`** (VC++, MinHook, резолвер Il2CPP/Mono, поиск метаданных для вкладки Explorer в игре). **`LizardMetadataBridge/`** — отдельная нативная **`LizardMetadataBridge.dll`**: тот же движок офлайн-поиска по `global-metadata.dat`, без загрузки полной **`Lizard.dll`** (удобно лаунчеру и любым .NET-утилитам). **`DoorstopBootstrap/`** — managed **`Doorstop.dll`** для Unity Doorstop. **`Lizard.ManagedTools/`** — общая библиотека **.NET 6** (P/Invoke к bridge, Mono.Cecil для офлайн-поиска по `*_Data\Managed`); ею пользуется GUI. |
| **`CLI/`** | **`lizard_inprocess_console.cpp`** / **`.h`** — консольное меню в процессе игры (вкладки Cheats / Logs / Explorer). Исходники лежат здесь по смыслу «CLI слоя», но **компилируются в состав `Lizard.dll`**, отдельного exe нет. |
| **`GUI/`** | **`LizardLauncher.csproj`** — WPF-лаунчер (**`LizardW2Hack.exe`**). Ссылка на **`Core\Lizard.ManagedTools`**. |

В корне: **`Lizard.sln`**, **`build.ps1`**, **`LizardHooks.txt.example`**, каталог **`res\`** (прокси Doorstop для сборки).

## Поддерживаемые версии Unity / IL2CPP

Резолвер ориентируется не на номер **Unity Editor** в интерфейсе, а на **целое число `version` в заголовке** файла `global-metadata.dat` (тот же смысл, что в [Il2CppDumper](https://github.com/Perfare/Il2CppDumper): поле `sanity == 0xFAB11BAF`, далее `int32 version`).

| `global-metadata` **version** | Что ожидает код (упрощённо) | Примерный диапазон Unity (не догма) |
|-------------------------------|------------------------------|-------------------------------------|
| **≤ 24** | Старые раскладки `Il2CppTypeDefinition` / `Il2CppMethodDefinition` (ветка «24») | Часть сборок **2019.x–2020.x** и старее |
| **25–30** | «Современный» тип без `byrefTypeIndex` в type-def; метод без `returnParameterToken` | Типично **2021.x–2022.x** (зависит от патча) |
| **≥ 31** | Как 25–30 для типов; у метода добавлено поле `returnParameterToken` | Начиная с ряда сборок **2022.3 LTS** (например 2022.3.35+) и **2023+ / Unity 6** |

**Фактическая поддержка в проекте:** разбор метаданных и RVA **рассчитаны на `global-metadata.dat` с version 24–31** (структуры согласованы с актуальными описаниями Il2CppDumper для этих номеров). Сборки с **metadata version 32+** в текущем виде **могут не совпасть** с раскладкой полей — потребуется доработка `il2cpp_resolver.h`.

**Как узнать версию у своей игры:** откройте `…_Data\il2cpp_data\Metadata\global-metadata.dat` в hex-редакторе: байты `AF 1B B1 FA` (little-endian `0xFAB11BAF`), следующие **4 байта** — `version` (например `1F 00 00 00` = **31**).

## Поддержка Mono

- В проекте есть runtime-режим **Mono** с детектом движка, поиском методов в загруженных сборках и установкой native-хуков для поддерживаемых bool-сигнатур.
- Текущий workflow для Mono: **запустить игру и выполнить инжект вручную** (автоинжект в репозитории не включён).
- После ручного инжекта UX такой же, как в Il2CPP: используется тот же `LizardHooks.txt`, то же меню и runtime-редактирование/перезагрузка конфигурации.

## Конфигурация хуков `LizardHooks.txt`

### Где лежит файл

- По умолчанию: **`LizardHooks.txt` в каталоге исполняемого файла игры** (рядом с `.exe`, `GetModuleHandle(NULL)`), а не рядом с `Lizard.dll`.
- Переопределение пути: переменная окружения **`LIZARD_HOOKS_FILE`** — полный путь к `.txt` (wide path, как обычный путь в Windows).

Файл читается как **UTF-8** (поддерживается BOM). Строки `// ...` считаются комментариями и вырезаются перед разбором.

### Лимиты

- До **32** хуков (слотов). Порядок в файле = порядок слотов.

### Формат блока хука

Каждый хук — блок вида **`ИмяКакВIl2Cpp$$(параметры) { тело }`**:

- Слева от **`$$`** — полное имя класса в стиле Il2Cpp: `Класс` или `Пространство.Класс`.
- Справа от **`$$`** — имя метода.
- В скобках — список параметров для **выбора сигнатуры детура** (см. ниже). Достаточно перечислить «как в примере»: обычно это указатели `DWORD*` под видом `__this`, `method`, аргументы сцен и т.д.
- В теле задаются имя для меню, стартовое включение, число параметров для резолвера, лог и возвращаемое значение.

**Сигнатура детура** выводится по **числу `DWORD*`** в списке параметров в скобках:

| `DWORD*` в скобках | Сценарий |
|--------------------|----------|
| 1 | статический метод (`BoolMethod`) |
| 2 | instance + `method` (`BoolThisMethod`) |
| 3 | три указателя (часто сцены) (`BoolThisScenes`) |
| 4 | четыре указателя (`BoolThis4`) |
| 5 | пять указателей (`BoolThis5`) |

Поле **`param N`** — число параметров **метода Il2Cpp** для `FindMethodOffsetByClassAndMethod` (как в исходнике игры, без учёта «this» в reflection API так, как ожидает резолвер в проекте). Его нужно подобрать под конкретный метод (часто совпадает с количеством «логических» аргументов в игре).

### Поля внутри `{ ... }`

| Поле | Пример | Назначение |
|------|--------|------------|
| `name "..."` | `name "Infinite coins";` | Подпись в консольном меню (UTF-8). Если нет — в меню показывается полное имя `Class$$Method`. |
| `enabled` / `enabled_on_start` / `start_enabled` | `enabled true;` | Включён ли хук **при старте** (`true` / `false`). |
| `param` или `param_count` | `param 2;` | Явное число параметров метода для резолвера (перекрывает значение по умолчанию от сигнатуры). |
| `printf("...");` | `printf("hook\\n");` | Строка при срабатывании, когда хук **включён** в меню. |
| `return true;` / `return false;` | `return true;` | Возвращаемое значение при вызове детура, если хук **включён**. |

Если хук **выключен** в меню, вызывается **оригинальная** функция игры (без подмены `return` и без `printf` из конфига).

### Пример с пояснениями

Ниже один блок «как шаблон» — что означает каждая часть.

```text
// Полное имя метода Il2Cpp: Namespace.Class$$MethodName
// В скобках — список параметров (для выбора типа детура по числу DWORD*)
Player$$isSceneOpened(DWORD* __this, DWORD* novelId, DWORD* scenario, DWORD* method) {
    name "Open any scene";   // Текст в меню
    enabled true;            // При старте игры хук включён
    param 2;                 // Il2Cpp: два параметра у метода (например novelId + scenario)
    printf("scene hook\n");  // Лог при срабатывании, если хук включён
    return true;             // Если хук включён — вернуть true из метода
}
```

Готовый файл с несколькими хуками под LizardWoman 2 см. **`LizardHooks.txt.example`** в корне репозитория — скопируйте его как **`LizardHooks.txt`** рядом с `.exe` игры.

## Консоль, меню, логотип

После инициализации выводится **баннер** (логотип UTF-8), затем открывается **главное меню** в консоли (цикл меню запускается **всегда**, даже если `LizardHooks.txt` пустой или хуки не загрузились).

Если задана переменная окружения **`LIZARD_QUIET_LAUNCH`** (`1` / `true` / `yes`), консоль **не создаётся**, меню не показывается; хуки и **`LizardSession.log`** работают как обычно (удобно для запуска через Steam и т.п.).

Логотип брайля выводится через **`WriteConsoleW`**; консоль пытается переключить шрифт на вариант с глифами Braille (Cascadia Mono и др.). Если брайль отображается квадратиками, а при копировании текста в буфер всё корректно — смените шрифт окна консоли вручную или используйте **Windows Terminal**.

Сборка исходников с Unicode-литералами: в нативном проекте включается **`/utf-8`** (см. **`Core\Lizard\Lizard.vcxproj`**), иначе строки в `u8` могут собираться неверно на системах с не-UTF-8 кодовой страницей по умолчанию.

### Три вкладки главного меню (1–3)

Клавиши **`1`**, **`2`**, **`3`** переключают **разделы** (активная вкладка помечается `*` в строке табов):

| Клавиша | Раздел | Назначение |
|--------|--------|------------|
| **1** | **Cheats** | Список хуков из `LizardHooks.txt`: **↑ / ↓** — выбор строки, **Enter** — включить/выключить хук (зелёный ON / красный OFF), выбранная строка помечается **`*`**. Если хуков нет, показывается предупреждение. |
| **2** | **Logs** | Просмотр **сессионного лога** (отдельно от вывода меню и логотипа): сообщения резолвера, оффсеты, установка хуков, строки из детуров при срабатывании хуков. Каждая строка с префиксом локального времени **`[YYYY-MM-DD HH:MM:SS]`**. Тот же текст **дополнительно дописывается** в файл **`LizardSession.log`** рядом с `.exe` игры (UTF-8, по строкам). **PgUp / PgDn** — прокрутка по странице. |
| **3** | **Explorer** | Поиск по **`global-metadata.dat` в реальном времени** (Il2CPP) или по загруженным сборкам (Mono): ввод **ASCII**-подстроки (без учёта регистра); **Enter** — выполнить поиск (лимит порядка **4000** совпадений в формате `Namespace.ClassName::MethodName`). **↑ / ↓** — прокрутка списка результатов. Пустой запрос и Enter — подсказка, не поиск. |

При ошибке чтения метаданных в строке статуса показывается **конкретная причина**. Путь к `global-metadata.dat` **переопределяется при каждом поиске** (если `GameAssembly.dll` подгрузился позже — повторите Enter). Рядом с каталогом `GameAssembly.dll` дополнительно ищутся подпапки **`*_Data`** с `il2cpp_data\Metadata\global-metadata.dat`, если имя папки данных не совпадает с базовым именем `.exe`.

**Общее:** **`Esc`** — выход из цикла меню (игра и установленные хуки продолжают работать).

**Замечание:** цифры **1–3** зарезервированы под переключение вкладок; если в поиске в Explorer нужно ввести именно цифру в начале строки, это невозможно без смены раскладки клавиш в коде — для обычных имён методов и ключевых слов используйте буквы.

Реализация: интерфейс консоли — **`CLI/lizard_inprocess_console.cpp`** (входит в сборку **`Lizard.dll`**). **UI** (табы, баннер, перерисовка) идёт через **`LizardLogf`** только в консоль; **сессионный лог** — **`LizardSessionLogf`** / **`LizardResolverLogf`** / **`LizardLogRawUtf8`** (кольцевой буфер + консоль + файл `LizardSession.log`). Поиск для Explorer — **`metadata_explorer.cpp`** и **`il2cpp_resolver.h`** (`SearchMetadataMethodsForExplorer` и связанная логика).

## Как это работает

1. **Doorstop** подгружает managed bootstrap, тот загружает **`Lizard.dll`**.
2. В отдельном потоке выделяется консоль, читается **`LizardHooks.txt`**, для каждого слота резолвится RVA/оффсет метода через `global-metadata` и **`GameAssembly.dll`**.
3. Ставятся **MinHook**-детуры; при **включённом** пункте меню выполняется логика из конфига; при **выключенном** — вызывается оригинал.
4. **Сессионный лог** (резолвер, хуки, детуры) хранится **отдельно** от меню/логотипа и дублируется в буфер для вкладки **Logs** и в **`LizardSession.log`** рядом с исполняемым файлом; вкладка **Explorer** читает тот же `global-metadata.dat`, что и резолвер, и сканирует таблицу методов.

## Сборка

Вся сборка — скриптом **`build.ps1`**: native **`Lizard.dll`** / **`LizardMetadataBridge.dll`** под нужную разрядность (через **`Lizard.sln`**), Doorstop bootstrap (**`net6.0`** для Il2CPP и **`netstandard2.0`** как **`Doorstop.Mono.dll`** для Unity Mono), копирование в **`.\Release\x64`** и/или **`.\Release\x86`**, подстановка `coreclr_path` / `corlib_dir` только в **`doorstop_config.ini`** (Il2CPP), затем **`dotnet publish`** лаунчера в **`.\Release`**.

После **успешной** сборки скрипт **удаляет промежуточный мусор**: каталоги **`x64`** и **`Win32`** в корне репозитория (промежуточный вывод MSVC), а также **`bin`** / **`obj`** у **`Core\DoorstopBootstrap`**, **`Core\Lizard.ManagedTools`**, **`Core\Lizard`**, **`Core\LizardMetadataBridge`**, **`GUI`**. Каталог **`.\Release`** и его содержимое **не трогаются**.

По умолчанию собираются **обе** разрядности (`-Platform Both`). Для **64-bit** игр берите содержимое **`Release\x64`**, для **32-bit** — **`Release\x86`** (разрядность `Lizard.dll`, `winhttp.dll` и процесса игры должны совпадать).

### Зависимости

- Visual Studio (MSBuild)
- Git
- vcpkg с пакетом **minhook** для **x64** и **x86** (статическая линковка)

### Установка зависимостей

1. Установите vcpkg:

   ```text
   git clone https://github.com/Microsoft/vcpkg.git
   cd vcpkg
   .\bootstrap-vcpkg.bat
   .\vcpkg integrate install
   ```

2. Установите minhook для обеих платформ:

   ```text
   .\vcpkg install minhook:x64-windows-static minhook:x86-windows-static
   ```

### Прокси Doorstop (`winhttp.dll`)

- **x64:** файл `res\winhttp_x64.dll` или, если его нет, **`res\winhttp.dll`** (как раньше).
- **x86:** положите **`res\winhttp_x86.dll`** — x86-сборку `winhttp.dll` из [Unity Doorstop](https://github.com/NeighTools/UnityDoorstop) (ветка под Il2Cpp x86), переименовав при необходимости.

### Запуск сборки

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Только одна платформа:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Configuration Release -Platform x64
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Configuration Release -Platform x86
```

Явные пути CoreCLR для **x64** (если не нужен авто-поиск под `Program Files\dotnet`):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 `
  -Platform x64 `
  -CoreClrPath "C:\Program Files\dotnet\shared\Microsoft.NETCore.App\6.0.xx\coreclr.dll" `
  -CorlibDir "C:\Program Files\dotnet\shared\Microsoft.NETCore.App\6.0.xx"
```

Для **x86** (авто-поиск под `Program Files (x86)\dotnet`; нужен установленный **x86** runtime .NET 6+):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 `
  -Platform x86 `
  -CoreClrPathX86 "C:\Program Files (x86)\dotnet\shared\Microsoft.NETCore.App\6.0.xx\coreclr.dll" `
  -CorlibDirX86 "C:\Program Files (x86)\dotnet\shared\Microsoft.NETCore.App\6.0.xx"
```

После сборки:

- **`.\Release\x64`** — `Lizard.dll`, **`LizardMetadataBridge.dll`**, `Doorstop.dll`, **`Doorstop.Mono.dll`**, `doorstop_config.ini`, **`doorstop_config.mono.ini`**, `winhttp.dll`
- **`.\Release\x86`** — то же для 32-bit игр
- **`.\Release\LizardW2Hack.exe`** — GUI-лаунчер (см. [ниже](#лаунчер-gui)); рядом подтягиваются зависимости publish (в т.ч. managed-библиотеки лаунчера).

Секция **`[Il2Cpp]`** в **`doorstop_config.ini`** заполняется скриптом: для x64 — под x64 CoreCLR, для x86 — под x86 CoreCLR. Файл **`doorstop_config.mono.ini`** не трогается: в нём пустые `coreclr_path` / `corlib_dir` и **`target_assembly=Doorstop.Mono.dll`** для запуска bootstrap в рантайме Unity Mono.

Если MSBuild не в PATH, используйте **Developer PowerShell for Visual Studio** или укажите полный путь к `MSBuild.exe`.

### Лаунчер (GUI)

Проект **`GUI\LizardLauncher.csproj`**. Скрипт **`build.ps1`** публикует WPF-приложение в **`Release`** (`LizardW2Hack.exe` рядом с папками **`x64`** и **`x86`**). Лаунчер ищет установленные Il2CPP/Mono игры (Steam / Epic / GOG или выбранная папка), показывает разрядность процесса и версию `global-metadata.dat`, копирует или удаляет файлы из **`Release\x64`** / **`Release\x86`** рядом с игровым `.exe`. Для **Il2CPP** ставятся `Doorstop.dll` + `doorstop_config.ini`; для **Mono** — `Doorstop.Mono.dll` и в игру копируется содержимое **`doorstop_config.mono.ini`** под именем **`doorstop_config.ini`** (чтобы не подмешивать CoreCLR в Mono-процесс).

**Разрядность и путь Steam.** Колонка архитектуры в лаунчере считается по PE (**`UnityPlayer.dll`**, при отсутствии — по **`.exe`**). Каталог **`Program Files (x86)\Steam\steamapps\common\...`** — это просто корень библиотеки Steam; **64-битные** игры (в т.ч. Hollow Knight) там нормальны. Ориентируйтесь на подпись лаунчера и кладите рядом с игрой payload из **`Release\x64`** или **`Release\x86`**, а не на `(x86)` в пути.

Общая логика офлайн-поиска методов (Il2CPP через **`LizardMetadataBridge.dll`**, Mono через Cecil) вынесена в **`Core\Lizard.ManagedTools`** и переиспользуется вкладкой **Explorer** на странице игры в GUI.

- **Навигация:** список игр — клик по строке открывает **страницу этой игры**: установка/снятие мода, **запуск игры**, вкладка с **`LizardSession.log`** (обновление, для больших файлов — хвост ~384 КБ), вкладка с **`LizardHooks.txt`** (редактирование, сохранение, перечитать с диска, подставить текст из `LizardHooks.txt.example`).
- **Язык интерфейса:** по умолчанию **английский**; **русский** включается в списке **Language / Язык** в правом верхнем углу окна.
- **Сохранение выбора:** `%LocalAppData%\LizardW2Hack\launcher.lang` (`en` или `ru`; ранее использовался `installer.lang` — старый файл по-прежнему читается).
- **Зависимость:** установленный **.NET 6 Desktop Runtime** (лаунчер и Il2CPP-bootstrap **`Doorstop.dll`**); для Mono в процессе игры используется **Mono игры**, а не установленный у пользователя .NET 6.
- **Распространение:** отдавайте пользователю весь каталог **`Release`** ( **`LizardW2Hack.exe`**, подкаталоги **`x64`**, **`x86`**) — лаунчер поднимает вверх по путям и находит папки с `Lizard.dll`.

## Использование

1. Скопируйте в **корень игры** (рядом с исполняемым файлом) нужные файлы из **`.\Release\x64`** или **`.\Release\x86`** в зависимости от разрядности игры:

   - общие: `winhttp.dll`, `Lizard.dll`, при необходимости **`LizardMetadataBridge.dll`**;
   - **Il2CPP:** `Doorstop.dll`, `doorstop_config.ini` (с заполненным `[Il2Cpp]`);
   - **Mono:** `Doorstop.Mono.dll`, в **`doorstop_config.ini`** — содержимое из **`doorstop_config.mono.ini`** из того же каталога (лаунчер делает это автоматически по типу скриптинга).

2. Положите **`LizardHooks.txt`** рядом с **`.exe` игры`** (или задайте **`LIZARD_HOOKS_FILE`** на полный путь к файлу).

3. Запустите игру. При необходимости отредактируйте хуки и перезапустите игру (горячая перезагрузка конфига в рантайме в текущей версии не описана).

### Mono и Doorstop

Unity Mono исполняет managed-код в **встроенном Mono** игры, а не в отдельном CoreCLR. Подставлять тот же **`doorstop_config.ini`**, что и для Il2CPP (с путями к `coreclr.dll`), в Mono-процесс **нельзя** — типичный исход: падение при старте. В репозитории отдельно собирается **`Doorstop.Mono.dll`** (`netstandard2.0`) и шаблон **`doorstop_config.mono.ini`**; лаунчер для Mono-игр копирует их вместо Il2CPP-пары.

Очень старые сборки Unity могут не поднять `netstandard2.0`-сборку; тогда остаётся внешний инжект **`Lizard.dll`** или правка TFMs под конкретную игру.

**Хуки Mono и MinHook.** Адреса берутся из `mono_compile_method` (нативный JIT-код). В логе **`MH_STATUS=9`** — это **`MH_ERROR_MEMORY_ALLOC`**: у MinHook на **x64** часто не получается выделить трамплин в допустимой дистанции прыжка от цели (JIT лежит в «высоких» адресах). Это ограничение движка хуков, а не «не тот оффсет»; обход — другой способ детура (managed Harmony и т.п.), меньше целей или другая нативная библиотека хуков. На **x86** managed-методы Mono передают аргументы (включая `this`) через **стек** (`__cdecl`), на **x64** — соглашение Microsoft x64 (**`__fastcall`** в MSVC); детуры в `hook_detours.cpp` подстроены под это — иначе возможен краш при первом вызове хука. Кроме того, при входе в Mono-детур вызывается **`mono_thread_attach`** для текущего нативного потока (один раз на поток). На **x64** вызов обёрнут в **`mono_detour_x64_prolog.asm`**: перед C-кодом сохраняются **R10/R11** — Mono может передавать в них служебный контекст, а `GetProcAddress` / рантайм при attach иначе портят регистры и дают краш при первом вызове оригинала после хука.

**Doorstop vs поздний инжект.** Если игра уже запущена и **`Lizard.dll`** подгружается инжектором позже, Mono и сборки уже подняты — адреса `mono_compile_method` обычно стабильнее. При старте через Doorstop Lizard поднимается **раньше** Unity: адрес JIT-метода теоретически может смениться после догрузки сборок; при странном поведении хука попробуйте поздний инжект или перезагрузку конфига (**R** в консоли), когда игра уже в меню.

Если **`Lizard.dll`** не подхватывается при старте, проверьте, что файл лежит рядом с игровым `.exe` (или по путям поиска bootstrap) и совпадает разрядность с игрой. После успешной загрузки нативной DLL смотрите **`LizardSession.log`** в каталоге игры.

## Пример `doorstop_config.ini`

Минимальный ориентир (секция `[Il2Cpp]` после сборки заполняется скриптом):

```ini
[General]
enabled=true
target_assembly=Doorstop.dll
redirect_output_log=false
boot_config_override=
ignore_disable_switch=false

[UnityMono]
dll_search_path_override=
debug_enabled=false
debug_address=127.0.0.1:10000
debug_suspend=false

[Il2Cpp]
coreclr_path=
corlib_dir=
```

## Благодарности

Этот проект использует идеи и открытые инструменты:

- [Il2CppDumper](https://github.com/Perfare/Il2CppDumper)
- [web-global-metadata-parser](https://github.com/t-wy/web-global-metadata-parser)
- [frida-il2cpp-bridge](https://github.com/vfsfitvnm/frida-il2cpp-bridge)
- [UnityDoorstop](https://github.com/NeighTools/UnityDoorstop)
