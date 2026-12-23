# Changelog / Журнал изменений

[All releases / Все релизы](https://github.com/beeblebam/DropIsland/releases) · Dates in MSK / Даты по Москве.

| Platform / Платформа | Version / Версия | MSK / МСК | Notes / Изменения | Download / Скачать |
| --- | --- | --- | --- | --- |
| Windows | [1.2.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.2.0) | 2026-12-23 | [EN / RU](#windows-120) | [Installer](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland.exe) |
| Windows | [1.1.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.1.0) | 2026-12-23 | [EN / RU](#windows) | [Installer](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.1.0/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.1.0/DropIsland.exe) |
| Windows | [1.0.2 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.0.2) | 2026-12-21 | [EN / RU](#windows) | [Installer](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.0.2/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.0.2/DropIsland.exe) |
| macOS | [1.0.0](https://github.com/beeblebam/DropIsland/releases/tag/v1.0.0) | 2026-12-18 | [EN / RU](#macos) | [DMG](https://github.com/beeblebam/DropIsland/releases/download/v1.0.0/DropIsland-1.0.0-universal.dmg) |

## Windows

<a id="windows-120"></a>

### [1.2.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.2.0) — 2026-12-23

#### English

- **File shelf.** Drop local files or shortcuts onto the island to **move the originals** into `%LOCALAPPDATA%\DropIsland\Shelf`. The shelf survives restarts and uninstall. Folders, network paths and cloud placeholders are unsupported.
- **Browse and move groups.** See image thumbnails, system icons and full names on hover. Select with Ctrl, Shift, Ctrl+A or a selection rectangle. Drag the selection out or hold Ctrl to copy to a target that supports copying. The grid scrolls when full.
- **Return files.** Use the arrow on a tile or confirm **Return all to original locations**. Existing files are never overwritten. Conflicts stay on the shelf. Transfers between local NTFS drives verify the copied data before removing the source. Interrupted transfers are flagged for review.
- **Opening and layout.** Switch between hover and click. Tabs now read Clipboard, Shelf, Screenshots. Adjust width independently of scale. The outer icons stay fixed, with matching highlights and a centered waveform. Text follows Windows sizing.
- **Shelf controls.** Hide the Files icon and counter, or disable the shelf after returning its contents. With the icon hidden and files on the shelf, hover in the center in hover mode. In click mode, right-click the center for the shelf when radio is enabled.
- **Audio.** Radio3S and the WASAPI visualizer have separate switches. In silence, the center stays clear. Click it for radio, then press Play. New Lucide controls, a slimmer volume slider, about ten seconds of buffering and delayed retries help keep playback steady when the panel closes or the island changes size.

#### Русский

- **Файловая полка.** Перетащите на островок локальные файлы или ярлыки. **Оригиналы переместятся** в `%LOCALAPPDATA%\DropIsland\Shelf`. Полка сохраняется после перезапуска и удаления приложения. Папки, сетевые пути и облачные файлы, не загруженные на диск, не поддерживаются.
- **Работа с группой.** На плитках видны миниатюры изображений и системные значки, при наведении — полное имя. Выделяйте файлы с Ctrl, Shift, Ctrl+A или рамкой. Перетащите группу в другое окно. Для копирования удерживайте Ctrl, если принимающее приложение поддерживает копирование. При переполнении сетка прокручивается.
- **Возврат файлов.** Нажмите стрелку на плитке или подтвердите «Вернуть всё на место». Если имя занято, файл останется на полке. При переносе между локальными дисками NTFS приложение сверяет содержимое копии перед удалением исходника. Прерванные переносы можно проверить.
- **Раскрытие и размеры.** Выберите наведение или клик. Вкладки идут в порядке «Буфер», «Полка», «Снимки». Ширина настраивается отдельно от масштаба. Крайние значки зафиксированы, подсветка одинаковая, волна центрирована. Размер текста зависит от настроек Windows.
- **Управление полкой.** Значок со счётчиком можно скрыть, а саму полку — отключить после возврата файлов. Если значок скрыт и на полке есть файлы, в режиме наведения задержите курсор в центре. В режиме «По клику» с включённым радио нажмите на центр правой кнопкой.
- **Звук.** Для Radio3S и визуализатора WASAPI предусмотрены отдельные переключатели. В тишине центр пуст. Нажмите на него и запустите эфир. Обновлены кнопки Lucide и ползунок громкости. Плеер запасает около десяти секунд звука и делает паузы между попытками переподключения. Сворачивание и изменение размера не перезапускают эфир.

### [1.1.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.1.0) — 2026-12-23

- Added Radio3S playback with independent volume and manual start. / Добавлено радио Radio3S с отдельной громкостью и ручным запуском.
- Added a white music waveform with a Settings toggle. / Добавлена белая музыкальная волна с переключателем в настройках.
- Improved animated transitions, scaling, position controls, configurable accent and Lucide icons. / Улучшены анимации, масштабирование, настройка положения, выбор акцента и иконки Lucide.

### [1.0.2 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.0.2) — 2026-12-21

- Native Windows app with clipboard history, screenshot gallery, settings and a per-user installer. / Нативная Windows-версия с историей буфера, галереей скриншотов, настройками и установщиком.

## macOS

### [1.0.0](https://github.com/beeblebam/DropIsland/releases/tag/v1.0.0) — 2026-12-18

- Initial macOS release with clipboard history, pins, screenshot gallery and animated island. / Первый релиз macOS с историей буфера, закреплениями, галереей скриншотов и анимированным островком.
