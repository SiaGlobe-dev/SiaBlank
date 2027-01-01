# SiaBlank

**SiaBlank** — эталонная демонстрационная программа SiaGlobe. Оболочка, шапка, подвал, темы, контролы и окно настроек собираются детерминированным Конструктором интерфейса **SiaGlobe.UI.Kit** из `C:\SiaGlobe\SiaKitsLab\Kits\SiaGlobe.UI.Kit` по декларативному `ui.manifest.json`. В самой SiaBlank остались только демонстрационная рабочая область, тексты, обработчики канала и сведения о сборке.

Стек: **C# / Avalonia 12.1.4**, Windows x64, .NET 10 (`net10.0`). Сайт: https://siaplc.ru · автор: Elena Me.

## Архитектура после перехода на SiaGlobe.UI.Kit

- `ui.manifest.json` (встроенный ресурс) — единственный паспорт интерфейса: `app.id/titleKey/subtitleKey/purposeKey`, четыре темы `luma-1 / vectra-9 / kiber-7 / qubit-11`, языки `ru/en/zh`, действия шапки `updates.check` (ICON-001) и `settings.open` (ICON-002), фиксированные блоки `settings.blocks = [general, display, tray, about]`, прикладная опция `showSensitive` («Показывать чувствительные данные», по умолчанию `false` — скрыто). В эталоне включён необязательный режим выбора темы списком: `themes.presentation = "list"`.
- `App.axaml` содержит только `<FluentTheme />` и `StyleInclude` `avares://SiaGlobe.UI.Kit/Assets/SiaControls.axaml`. Локальных стилей контролов, тем и цветовых ресурсов в SiaBlank нет.
- Канонический акцент LUMA-1 приходит только из `SiaGlobe.UI.Kit/Assets/themes/luma-1.json`: с 30.12.2026 это чистый оранжевый `#E85D00`, Hover/Pressed `#C44E00`, Soft `#FFF0E6`, Selection `#55E85D00`; белый текст Primary/Logo остаётся `#FFFFFF`. В SiaBlank нет локальной копии палитры: новая сборка эталона встраивает обновлённый ресурс ядра и применяет его к шапке, карточкам, иконкам, кнопкам и выбранным состояниям.
- `App.axaml.cs` → `SiaManifestLoader.Load` → `SiaUiBootstrap.Use` → `SiaUiRuntime.ApplyToApplication`; `MainWindow : SiaShellWindow` получает от ядра готовые шапку, переключатели языка/темы, действия, системные кнопки и подвал. Справа в шапке устанавливается штатный `SiaPrivacyToggle(runtime)` из ядра. `Body = DemoView` — единственная прикладная разметка.
- `BlankProgramHost : ISiaProgramHost` — тонкий прикладной слой: версия/режим/время сборки/номер книги, локализация `Localizer`, имя и счётчик канала, команда `updates.check` → существующий `UpdaterLauncher`.
- Ядро хранит единое состояние `ui.json` (`sia.ui.state/1`) через `SiaUiStateStore`; при первом запуске импортируется прежний `config.json`. Настройки меняются через `SiaUiRuntime`, а `SiaFontRoles`, `SiaThemeRuntime` и все окна обновляются по `Changed` без пересоздания формы.
- `DemoView.axaml(.cs)` — демонстрационное содержимое: поля, списки, слайдеры, ToggleSwitch.sia, CheckBox, RadioButton, образцы размеров шрифта, блок «Иконка в трее», строка состояния и диагностический именованный канал. Эти элементы используют только динамические токены/классы ядра.
- `Services/TrayLab.cs` и `Services/TrayLabIcons.cs` — стенд из 23 кнопок: каждая создаёт отдельный значок SiaBlank и повторным нажатием убирает его. Собраны варианты из всех программ `User-Utilities`: векторный и растровый ICO, встроенные ICO, PNG, готовые файлы, `RenderTargetBitmap`, `FileStream`, отсутствие `Icon` и назначение значка до или после регистрации. Подсказка созданного значка начинается с номера кнопки; правый клик по значку убирает только его. Копии исходных ассетов лежат в `Assets/TrayLab`. Канал принимает `tray_toggle` с `id` варианта и `tray_clear`; состояние стенда возвращается в `tray_lab` ответа `state`.
- `Services/Localizer.cs`, `Localizer.ru/en/zh.json`, `Localizer`-строки — локальные тексты; `Services/PipeServer.cs` — именованный канал `\\.\pipe\sia.blank`.

Удалены локальные дубли: `MainWindow.axaml(.cs)` (оболочка), `SettingsWindow.axaml(.cs)`, `Controls/ThemeCard.cs`, `Controls/WindowChrome.cs`, `Services/ThemeManager.cs`, `Services/RuntimeSettings.cs`, `Services/UiFontScale.cs`, `Models/ThemeSpec.cs`, папка `themes/`. Снимок эталона 0.1.47 сохранён вне репозитория в `C:\ПАПКА_ДЛЯ_ИИ\migration_backup\SiaBlank_0147_src_before_UI_Kit`.

## Что обеспечивает ядро

| Область | Реализация SiaGlobe.UI.Kit |
|---|---|
| Главная форма | `Windows/SiaShellWindow.cs` — рамка 90°, шапка с языками, темами (кнопки по умолчанию или список `themes.presentation=list`), действия из манифеста, системные кнопки, `Body`, подвал; `Controls/SiaPrivacyToggle.cs` — штатный глазик приватности справа `ICON-004-1`/`ICON-004-2` |
| Вспомогательные окна | `Windows/SiaFrameWindow.cs` — общая тематическая шапка/рамка/drag/maximize для всех будущих aux-окон |
| Настройки | `Windows/SiaSettingsWindow.cs` — немодальное singleton-окно, `Show(owner)`, без «Готово», только `×`, автосохранение |
| Карточки настроек | фиксированный порядок `general → display → tray → about`. **Если `settings.general.items` пуст (`[]`), карточка «Общие параметры» скрывается; при ≥1 прикладной опции появляется автоматически** |
| Отображение | `Slider.aged` «Размер шрифта» + значение + строка ролей; кнопочный степпер `[ − ] 100 % [ + ]`, шаг 5 %, 80–140 %, крайние кнопки блокируются |
| Трей | два CheckBox: запуск свёрнуто в трей и открытие развёрнутым; меняют `SiaUiState` |
| О программе | назначение; InfoRow `Версия`, `Режим сборки`, `Сборка`, `Номер книги` базовым кеглем; IPC-строка `● \\.\pipe\sia.blank · слушает команд: N`; авторская строка по центру |
| Ресурсы | `Assets/SiaControls.axaml` — 51 стиль; `Assets/themes/*.json` — 4 темы без прикладных labels; `Assets/icons.json` — 41 действующий ICON-код |
| Типографика | `SiaFontRoles`: BaseFontSize 14–32; ×1.00 основной, ×0.85 пояснения (пол 14), ×1.15 карточки, ×1.30 главный заголовок; все элементы окна следуют ролям живьём |
| Zoom | `SiaThemeRuntime`/`SiaFrameWindow`: 80–140 %, 5 %; главное окно при 140 % по возможности растёт от 1320×880 к 1848×1232, но ограничивается рабочей областью; поверхность всегда равна `viewport / Zoom` и пересчитывается при ручном resize. Содержимое перекомпоновывается и заполняет окно на 80–140 % без постоянной горизонтальной полосы; вертикальная прокрутка — тонкая overlay-полоса Fluent с автоскрытием и колесом мыши. При Zoom > 115 % компактная шапка скрывает подзаголовок; в режиме кнопок темы показаны буквами L/V/K/Q с полным ToolTip, в режиме списка остаётся выпадающий список. Окно настроек сохраняет внешний размер и внутреннюю прокрутку |

## Два режима выбора темы и языка

- **Штатный по умолчанию для новых и переработанных программ — `"presentation": "list"`** (поле можно не указывать) и для тем, и для языков: один выпадающий список `ComboBox` в центре шапки, пользователь не видит все темы или все языки одновременно. В SiaBlank оба режима включены явно и видны вживую. `SiaShellWindow.ThemePickerMode`/`LanguagePickerMode` возвращают `list`, `ThemeListControl`/`LanguageListControl` — сами списки; выбор сохраняется в `ui.json` через `Runtime.SetTheme`/`Runtime.SetLanguage`. В списке языков — те же метки `RU`, `EN`, `ZH`, что и у прежних кнопок; в шапке виден только выбранный язык.
- **Дополнительный только по прямому указанию Капитана — `"presentation": "buttons"`**: ряд кнопок `.themeBtn` или `.langBtn` в шапке.
- **Глазик приватности по умолчанию** стоит справа в верхней панели, как в SiaTaskRun: закрытый `ICON-004-1` скрывает чувствительные значения, открытый `ICON-004-2` временно показывает их, ToolTip меняется. В SiaBlank карточка «Приватность данных» показывает это на нейтральных примерах пути, адреса и имени сети. Каноническая опция `showSensitive` доступна в общих настройках: по умолчанию чекбокс «Показывать чувствительные данные» выключен (`false`) — глаз перечёркнут; включаем (`true`) только когда нужно показать. Другой вариант расположения — только по прямому указанию Капитана.

## Иконки и единый вход обновления

- По канону `meta.standards_numbered`: **ICON-001 «Обновление»** — `circle-arrow`, **ICON-002 «Шестерёнка настроек»**, **ICON-008 «Закрыть»**. В манифесте обновление привязано к `ICON-001`/`updates.check`; ICON-008 используется только системной кнопкой закрытия.
- Единственный UI-вход обновления — иконка действия `updates.check` в шапке `SiaShellWindow`. В «О программе и разработчик» кнопки «Проверить обновление» нет. `SiaShellWindow.InvokeCommand` делегирует команду `ISiaProgramHost.ExecuteCommand`, результат локализуется в строке состояния главного окна. Канал: `check_update` вызывает `InvokeCommand("updates.check")`; доступно при закрытых настройках.
- Кнопка обновления запускает `SiaSetup-Utils-SiaGlobe.exe` из папки на уровень выше программы. Если установщика нет или запуск не удался, открывается предупреждение `UpdateWarningDialog` на `SiaFrameWindow`: заголовок, причина, полный ожидаемый путь и кнопка «Понятно». Для проверки отсутствующего установщика служит `check_update`; предупреждение закрывается кнопкой или Escape.

## Геометрия окна настроек

`SiaSettingsWindow` после открытия вызывает `Platform/SiaWindowPlacement.FitProportionalToOwner`: ширина/высота ~85 % `Owner.Bounds` (минимум 880×560, не более 90 %/88 %), затем центрирует по фактическому внешнему прямоугольнику Win32 `GetWindowRect` (учитывает невидимую DWM-рамку) и ограничивает пересечением видимой области Owner и `Screen.WorkingArea`. Ожидаемо: при главном 1536×912 — 1306×775; при 1320×880 — 1122×748. Кнопки «Готово», дублирующих языка/темы и кнопки обновления в настройках нет.

## Канал и диагностика

`\\.\pipe\sia.blank` принимает: `ping`, `version`, `state/info`, `show/window`, `set_theme/theme`, `set_language/lang`, `set_display {"fontSize":20,"zoom":1}`, `privacy_toggle`, `set_options`, `set_demo`, `set_control`, `action`, `open_settings`, `close_settings`, `screenshot {"window":"main|settings","path":"..."}`, `scroll_main {"y":N}`, `scroll_root {"x":N,"y":N}`, `scroll_settings {"y":N}`, `zoom_step {"direction":"in|out"}` (реальный Click кнопок ядра), `check_update`/`check_for_updates` (InvokeCommand обновления).

Состояние отдаёт `ui_core = "SiaGlobe.UI.Kit"`, `ui_manifest_sha256`, `theme/theme_picker/theme_list_present`, `language/languages/language_picker/language_list_present`, `font_size`, `zoom`, роли `body/secondary/card_title/main_title_font_size`, `settings_open`, геометрию main/settings, `settings_general_visible`, `show_sensitive/show_sensitive_default/privacy_option_id/privacy_icon/privacy_tooltip/privacy_sample`, `font_slider_present`, `zoom_minus_enabled/zoom_plus_enabled`, `update_status/update_entry/header_update_button_present`, `settings_update_button_present=false`, `demo` и `pipe`. Диагностика используется только для приёмки; UI-код ядра не зависит от канала.

## SiaVault

Перед публикацией `SiaVault scan <папка>` в режиме error для SiaBlank проверяет: наличие/схему `ui.manifest.json` и ProjectReference на `SiaGlobe.UI.Kit`; запрет локальных `SettingsWindow.axaml(.cs)`, `ApplicationSettingsWindow.cs`, `StandardWindow.*`, `SiaBlankStyles.axaml`, `ThemeCard.cs`, `WindowChrome.cs`, `ThemeManager.cs`, `RuntimeSettings.cs`, `UiFontScale.cs`, `UiTypography.cs`, `InstanceInfoBar.cs`; запрет локальных `themes/*.json`; запрет `<Style Selector>`, `<ControlTheme>`, `<Application.Resources>`; запрет упоминаний legacy-китов SiaChromeKit/SiaHeaderKit/SiaSettingsKit/SiaButtonKit. Код возврата 1 блокирует SiaPublish. `SiaVault_scan_SiaBlank_uikit.txt` — чистый прогон пилота.

## Сборка и releases

Релиз выпускается только через SiaPublish по `build.json`; `publish` собирает single-file exe (Avalonia, SkiaSharp, HarfBuzz нативные рядом), темы и иконки встроены в `SiaGlobe.UI.Kit.dll`/single-file. Готовый архив и контрольная сумма публикуются в GitHub Releases и Sia Store.

**27.12.2026:** SiaBlank **0.1.49 release** пересобран через SiaPublish на исправленном `SiaGlobe.UI.Kit` с адаптивным Zoom 80–140 %, компактной шапкой при повышенном масштабе и тонким автоскрываемым вертикальным скроллбаром. SiaVault scan — exit 0, UI-гвард чист (12 файлов), INSTR-гвард и секреты чисты. Вместе с эталоном тем же ядром пересобраны SiaDeskClient 0.1.452, SiaDeskServer 0.1.129 и SiaTaskRun 1.4.148.

## Лицензия

MIT. Автор: Elena Me, SiaGlobe. Сайт: https://siaplc.ru
