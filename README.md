<p align="center">
  <img src="docs/logo.png" width="80" height="80" alt="Walpicon">
</p>

<h1 align="center">Walpicon 1.5</h1>

<p align="center">
  <strong>Keep desktop icons in place when you switch screens.</strong><br>
  Возвращайте значки на свои места при смене экранов.
</p>

<p align="center">
  Windows 10 / 11 · x64 · WPF · ~3 MB · <a href="LICENSE">MIT</a><br>
  <a href="https://github.com/malerong/walpicon/releases/latest/download/Walpicon.exe"><strong>Download / Скачать Walpicon.exe</strong></a><br>
  <a href="#english">English</a> · <a href="#русский">Русский</a> · <a href="#build">Build / Сборка</a>
</p>

<p align="center">
  <img src="docs/preview.png" width="796" alt="Walpicon 1.5 showing two desktop layouts, the applied profile and automatic switching settings">
</p>

## English

Save a layout for your laptop, connect an external monitor and save another. Walpicon remembers each arrangement and restores the matching one when you dock, unplug or wake the PC. Each profile has a miniature map of its saved icon positions.

**Requirements** · Windows 10 or 11 x64 and [.NET Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet) 8 or later. The app ships as a single EXE and uses the [latest compatible major runtime](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props#rollforward) installed on your PC. The interface is in Russian.

### Get started

1. Put `Walpicon.exe` in a permanent folder and open it. No installer is needed. To build from source, see [Build](#build).
2. Right-click the desktop and open **View**. Turn off **Auto arrange icons** if it is enabled. Walpicon warns you when this setting blocks placement.
3. Arrange the icons and click **Сохранить вручную**. Repeat for each setup. Saving again asks before replacing the matching layout.
4. Keep **Автоподстановка под экран** enabled in Settings or the tray menu. Walpicon waits 1.5 seconds after the last display change or wake event. It checks monitor count, resolution, position and primary display. If nothing matches, it leaves your icons alone.

### Everyday controls

| Action | How |
| --- | --- |
| Apply a layout | Double-click a profile, select it and press <kbd>Enter</kbd>, or use **Переключить раскладку** in the tray. |
| Fit a different setup | **Применить профиль** maps the layout to available screen space without changing the resolution or saved file. **Восстановить** uses the original coordinates for a matching setup. |
| Undo a manual switch | Click **Отменить переключение**. The previous positions stay in memory until the next switch, save, display change or exit. |
| Hide or show icons | Press <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>H</kbd> or use **Чистые обои** in the window or tray. Files stay in place. |
| Start at sign-in | Enable **Запускать вместе с Windows**. The app starts in the tray and checks for a matching layout. A normal launch opens the window. |
| Exit | Closing the window keeps the app in the tray. Choose **Выход** to quit and show any icons hidden by Walpicon. |

The left stripe marks your selection. The blue glow and **Применён** mark the last applied profile. **Для этих экранов** means the monitor setup matches. The tray icon returns when Explorer recreates the taskbar.

### Data and troubleshooting

- Open the profiles folder with the folder button. Back up `%LOCALAPPDATA%\Walpicon` to keep both `Profiles\*.json` and `settings.json`. Older files from `Walpicon.Data` next to the executable migrate automatically. Conflicting files get an `_importN` suffix.
- Settings and layouts are written to a temporary file before replacement. Unhandled errors are recorded in `crash.log` in the same data folder. Review files before sharing them. Profiles can contain full file paths, and error messages may include personal information.
- If positions differ, check the desktop grid, scaling and icon size. Missing or ambiguous icons are skipped. If the shortcut is taken, use the tray. After a forced shutdown, reopen the app and choose **Показать значки** if needed.
- Before moving or removing the EXE, disable startup and exit from the tray. Startup uses the current user's Windows Run entry. The EXE can move independently of the profile folder.

---

## Русский

Сохраните одну раскладку для ноутбука, подключите внешний монитор и сохраните вторую. При подключении, отключении экрана или выходе из сна Walpicon вернёт подходящую раскладку. На мини-карте каждого профиля видно, где находились значки при сохранении.

**Требования** · Windows 10 или 11 x64 и [.NET Desktop Runtime x64](https://dotnet.microsoft.com/ru-ru/download/dotnet) версии 8 или новее. Программа поставляется одним EXE и выбирает [самую новую подходящую версию среды](https://learn.microsoft.com/ru-ru/dotnet/core/project-sdk/msbuild-props#rollforward) из установленных на ПК. Интерфейс на русском языке.

### Первый запуск

1. Поместите `Walpicon.exe` в удобную папку и откройте его. Установка программы не требуется. Для запуска из исходников перейдите к разделу [Сборка](#build).
2. Щёлкните правой кнопкой мыши по рабочему столу и откройте **Вид**. Если включено **Упорядочить значки автоматически**, снимите галочку. Walpicon покажет предупреждение, если этот параметр мешает расстановке.
3. Расставьте значки и нажмите **Сохранить вручную**. Повторите для каждой конфигурации. Перед заменой существующей раскладки программа запросит подтверждение.
4. Оставьте **Автоподстановку под экран** включённой в настройках или в трее. Программа ждёт 1,5 секунды после последнего изменения экранов или выхода из сна. Она учитывает число мониторов, их разрешения, положение и основной экран. Если точного совпадения нет, значки остаются на месте.

### Управление

| Действие | Как выполнить |
| --- | --- |
| Применить раскладку | Дважды щёлкните профиль, выделите его и нажмите <kbd>Enter</kbd> или выберите **Переключить раскладку** в трее. |
| Использовать профиль других экранов | **Применить профиль** подгоняет раскладку под доступное место, сохраняя разрешение и исходный файл. Для совпадающей конфигурации **Восстановить** возвращает исходные координаты. |
| Отменить ручное переключение | Нажмите **Отменить переключение**. Предыдущие позиции хранятся в памяти до следующего переключения, сохранения, смены экранов или выхода. |
| Скрыть или показать значки | Нажмите <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>H</kbd> или выберите **Чистые обои** в окне или трее. Файлы остаются на месте. |
| Запускать при входе | Отметьте **Запускать вместе с Windows**. Программа запустится в трее и проверит наличие профиля. Обычный запуск открывает окно. |
| Завершить работу | Крестик сворачивает окно в трей. Пункт **Выход** завершает работу и возвращает значки, скрытые программой. |

Полоска слева отмечает выбранную карточку. Голубое свечение и метка **Применён** показывают последнюю применённую раскладку. Подпись **Для этих экранов** означает совпадение конфигурации. При перезапуске Проводника Walpicon возвращает свой значок в трей.

### Данные и решение проблем

- Кнопка с папкой открывает каталог профилей. Для резервной копии сохраните папку `%LOCALAPPDATA%\Walpicon` с файлами `Profiles\*.json` и `settings.json`. При обновлении данные из соседней с EXE папки `Walpicon.Data` переносятся автоматически. Разные файлы с одинаковым именем сохраняются с суффиксом `_importN`.
- Настройки и профили сначала записываются во временный файл. Сведения о необработанных ошибках попадают в `crash.log` в папке данных. Перед публикацией проверьте содержимое файлов. Профили могут содержать полные пути, а сообщения об ошибках — личные данные.
- Если значки сместились, проверьте масштаб, размер значков и выравнивание по сетке. Отсутствующие и неоднозначные значки пропускаются. Если сочетание клавиш занято, используйте трей. После принудительной остановки при необходимости откройте программу и нажмите **Показать значки**.
- Перед переносом или удалением EXE отключите автозапуск и выйдите через трей. Для автозапуска используется запись Run текущего пользователя Windows. При перемещении EXE на этом же ПК переносить профили не нужно.

---

<a id="build"></a>
## Build / Сборка

Windows x64 · [.NET SDK 8+](https://dotnet.microsoft.com/download) · NuGet · PowerShell

Run from the repository root. Выполните в корне проекта.

```powershell
dotnet build Walpicon.sln -c Release
dotnet run --project tests/Walpicon.Tests.csproj -c Release
dotnet publish src/Walpicon.csproj -c Release -r win-x64
```

**Output / Результат** · `dist\Walpicon.exe`

<details>
<summary>Desktop checks / Проверка рабочего стола</summary>

Run in an interactive Windows session with Explorer running. This check reads the desktop and previews saved layouts without moving icons.

Запустите в сеансе Windows с работающим Проводником. Проверка считывает позиции и рассчитывает размещение по сохранённым профилям без перемещения значков.

```powershell
dotnet run --project tests/Walpicon.Tests.csproj -c Release -- --desktop --preview-profiles
```

</details>

[Release checks / Аудит 1.5](docs/RELEASE-1.5.md) · [WPF UI](https://github.com/lepoco/wpfui) · [Source / Исходники](src) · [Tests / Тесты](tests) · [Third-party notices / Лицензии зависимостей](src/Notices)
