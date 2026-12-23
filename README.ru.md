![DropIsland](docs/banner-macos-windows.svg)

[English](README.md) · **Русский** · [Сайт](https://beeblebam.github.io/DropIsland/ru/)

# DropIsland для macOS и Windows

Слева найдите то, что копировали раньше, а справа выберите снимок экрана и перетащите его в чат. Уберите курсор, и островок свернётся.

[![Скачать для Mac](docs/download-mac.ru.svg)](https://github.com/beeblebam/DropIsland/releases/download/v1.0.0/DropIsland-1.0.0-universal.dmg)  [![Скачать для Windows](docs/download-windows.ru.svg)](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland-Setup.exe)

**macOS 14+ · [1.0.0](https://github.com/beeblebam/DropIsland/releases/tag/v1.0.0) · Apple Silicon и Intel**<br>
Откройте DMG и перетащите DropIsland в «Программы». Сборка подписана локально и не прошла проверку Apple.

**Windows 10 и 11 · [1.2.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.2.0) · [Скачать без установки](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland.exe)**<br>
Запустите `DropIsland-Setup.exe`. При обновлении сначала завершите DropIsland через меню «…». Предварительная сборка без цифровой подписи, протестирована на Windows 10.

## История версий

| Платформа | Версия | Дата релиза (МСК) | Что нового | Скачать |
| --- | --- | --- | --- | --- |
| Windows | [1.2.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.2.0) | 2026-12-23 | Файловая полка, возврат групп, ширина, раскрытие по клику, обновлённый Radio3S. | [Установщик](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.2.0/DropIsland.exe) |
| Windows | [1.1.0 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.1.0) | 2026-12-23 | Radio3S, музыкальная волна, плавный масштаб, настройки положения и акцента, иконки Lucide. | [Установщик](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.1.0/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.1.0/DropIsland.exe) |
| Windows | [1.0.2 Preview](https://github.com/beeblebam/DropIsland/releases/tag/windows-v1.0.2) | 2026-12-21 | История буфера, галерея скриншотов, настройки и установщик Windows. | [Установщик](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.0.2/DropIsland-Setup.exe) · [Portable](https://github.com/beeblebam/DropIsland/releases/download/windows-v1.0.2/DropIsland.exe) |
| macOS | [1.0.0](https://github.com/beeblebam/DropIsland/releases/tag/v1.0.0) | 2026-12-18 | Первый релиз macOS: история буфера, закрепления и галерея скриншотов. | [DMG](https://github.com/beeblebam/DropIsland/releases/download/v1.0.0/DropIsland-1.0.0-universal.dmg) |

[Все релизы](https://github.com/beeblebam/DropIsland/releases) · [Журнал изменений](CHANGELOG.md)

## Как выглядит DropIsland

| macOS | Windows |
| :---: | :---: |
| ![История буфера обмена в DropIsland на macOS](docs/previews/mac-ru.png) | ![История буфера обмена в DropIsland на Windows](docs/previews/windows-ru.png) |

### Windows 1.2.0 Preview

Интерфейс релизной сборки с демонстрационными файлами. Для волны использован тестовый сигнал.

| Полка с миниатюрами, групповым выделением и возвратом файлов | Ширина, способ раскрытия и переключатели функций |
| :---: | :---: |
| <img src="windows/screenshots/1.2.0/shelf-ru.png" alt="Полка с миниатюрами, групповым выделением и возвратом файлов" width="440"> | <img src="windows/screenshots/1.2.0/settings-ru.png" alt="Ширина, способ раскрытия и переключатели функций" width="220"> |

| | Тишина | 100% | 200% |
| --- | :---: | :---: | :---: |
| С иконкой полки | <img src="windows/screenshots/1.2.0/files-quiet.png" alt="Тишина" width="156"> | <img src="windows/screenshots/1.2.0/files-100.png" alt="С иконкой полки 100%" width="156"> | <img src="windows/screenshots/1.2.0/files-200.png" alt="С иконкой полки 200%" width="288"> |
| Без иконки полки | <img src="windows/screenshots/1.2.0/hidden-quiet.png" alt="Тишина" width="156"> | <img src="windows/screenshots/1.2.0/hidden-100.png" alt="Без иконки полки 100%" width="156"> | <img src="windows/screenshots/1.2.0/hidden-200.png" alt="Без иконки полки 200%" width="288"> |

| Радио выключено | Прямой эфир Radio3S |
| :---: | :---: |
| <img src="windows/screenshots/1.2.0/radio-idle.png" alt="Радио выключено" width="304"> | <img src="windows/screenshots/1.2.0/radio-live.png" alt="Прямой эфир Radio3S" width="304"> |

## Возможности

- В истории хранятся до 40 последних записей, включая до шести изображений. Нажмите на булавку, чтобы сохранить запись после перезапуска.
- В галерее видны до 60 последних снимков. Папку можно выбрать вручную. Нажмите на файл правой кнопкой, чтобы показать его в Finder или Проводнике.
- На macOS выберите один из трёх размеров или перетащите островок за центральную полоску. На Windows размер и положение регулируются в настройках. Интерфейс доступен на русском и английском языках.

## Версия для Windows

Нативное приложение на C# и WPF открывается у верхнего края рабочего стола. В настройках можно изменить язык и включить запуск при входе в Windows.

- **Файловая полка.** Перетащите на островок локальные файлы или ярлыки. **Оригиналы переместятся** в `%LOCALAPPDATA%\DropIsland\Shelf`. Полка сохраняется после перезапуска и удаления приложения. Папки, сетевые пути и облачные файлы, не загруженные на диск, не поддерживаются.
- **Работа с группой.** На плитках видны миниатюры изображений и системные значки, при наведении — полное имя. Выделяйте файлы с Ctrl, Shift, Ctrl+A или рамкой. Перетащите группу в другое окно. Для копирования удерживайте Ctrl, если принимающее приложение поддерживает копирование. При переполнении сетка прокручивается.
- **Возврат файлов.** Нажмите стрелку на плитке или подтвердите «Вернуть всё на место». Если имя занято, файл останется на полке. При переносе между локальными дисками NTFS приложение сверяет содержимое копии перед удалением исходника. Прерванные переносы можно проверить.
- **Раскрытие и размеры.** Выберите наведение или клик. Вкладки идут в порядке «Буфер», «Полка», «Снимки». Ширина настраивается отдельно от масштаба. Крайние значки зафиксированы, подсветка одинаковая, волна центрирована. Размер текста зависит от настроек Windows.
- **Управление полкой.** Значок со счётчиком можно скрыть, а саму полку — отключить после возврата файлов. Если значок скрыт и на полке есть файлы, в режиме наведения задержите курсор в центре. В режиме «По клику» с включённым радио нажмите на центр правой кнопкой.
- **Звук.** Для Radio3S и визуализатора WASAPI предусмотрены отдельные переключатели. В тишине центр пуст. Нажмите на него и запустите эфир. Обновлены кнопки Lucide и ползунок громкости. Плеер запасает около десяти секунд звука и делает паузы между попытками переподключения. Сворачивание и изменение размера не перезапускают эфир.

Нажмите **PrtSc**. Если откроются «Ножницы», выделите область экрана. DropIsland показывает распознанные снимки только в галерее. Их по-прежнему можно вставить через **Ctrl+V**. Изображения, скопированные через **Ctrl+C**, попадают в историю.

Кнопка **«Очистить»** в галерее скрывает старые снимки. Файлы остаются на диске. [Подробнее о версии для Windows](windows/README.md)

## Хранение данных

Обычная история исчезает при выходе. **«Очистить буфер»** очищает системный буфер и незакреплённую историю DropIsland. Чтобы удалить закреплённую запись, нажмите на неё правой кнопкой и выберите «Удалить из истории».

- **macOS** хранит закреплённые записи **без шифрования** в `~/Library/Application Support/DropIsland/Pins.plist`.
- **Windows** защищает закреплённые записи в `%LOCALAPPDATA%\DropIsland\pins.bin` с помощью DPAPI для текущего пользователя.

Для файлов сохраняются пути. Если переместить файл, ссылка может перестать работать. Не закрепляйте пароли и ставьте запись на паузу перед копированием конфиденциальных данных.

## Сборка из исходников

Скачайте архив через **Code → Download ZIP** и распакуйте его. Выполняйте команды из корня проекта.

**macOS 14+** с установленными Xcode Command Line Tools

```sh
bash build.sh
open build/DropIsland.app
```

**Windows PowerShell** · .NET Framework 4.8

```powershell
cd windows
.\build.ps1
.\test.ps1
.\build\DropIsland.exe
```
