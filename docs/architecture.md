# Архитектура Tesselware FocusGuard

Статус: актуальная архитектура MVP
Версия: 0.1
Платформа: Windows 10/11

## Решение для MVP

FocusGuard собран как desktop-приложение на WPF и .NET 8. WinUI 3 не выбран для этой итерации, поскольку в рабочей среде нет Windows App SDK workload. WPF доступен в установленном SDK и позволяет сохранить нативный Windows UI без внешних UI-пакетов.

Слой представления использует Fluent-подход через локальные WPF-стили. Цвета, отступы, скругления, состояния кнопок и светлая или тёмная тема определены в `src/FocusGuard/App.xaml` и переключаются через `ThemeManager`.

Версия 0.2.0 работает в локальном режиме. Состояние плана, сессии, профили, напоминания, история и настройки сохраняются в `%LOCALAPPDATA%\\Tesselware\\FocusGuard`. Сеть и аккаунты не подключены.

## Структура решения

```text
FocusGuard.sln
src/
  FocusGuard.Core/
    Models/TodayPlan.cs
    Models/FocusGuardState.cs
    Persistence/FocusGuardStore.cs
    Services/LocalPlanReader.cs
  FocusGuard/
    App.xaml
    App.xaml.cs
    MainWindow.xaml
    ThemeManager.cs
    Data/today.json
    ViewModels/
    Views/
tests/
  FocusGuard.Tests/
    Program.cs
docs/
.github/workflows/ci.yml
README.md
ROADMAP.md
```

## Слои и границы

### Core

`FocusGuard.Core` не знает о WPF. В нём находятся модели локального плана и безопасное чтение JSON.

`TodayPlan` содержит дату, дневную цель, выполненные минуты, заметку, блоки фокуса и напоминания. `FocusBlock` и `ReminderItem` имеют вычисляемые подписи для интерфейса.

`LocalPlanReader` открывает только файл `Data/today.json` в каталоге приложения. Файл открывается с `FileAccess.Read` и `FileShare.Read`. Репозиторий не создаёт, не изменяет и не удаляет файлы.

### Presentation

WPF-слой состоит из `MainWindow`, `MainViewModel`, page view models и XAML views.

- `MainViewModel` хранит навигацию и текущий раздел.
- `TodayPageViewModel` запускает загрузку локального плана и преобразует ошибки в сообщения для пользователя.
- `TodayView` отображает дневную цель, блоки, напоминания и состояния загрузки.
- `RelayCommand` и `AsyncRelayCommand` связывают действия интерфейса с view model без стороннего MVVM-пакета.

### Theme layer

`ThemeManager` меняет кисти в `Application.Current.Resources`. Все основные элементы используют `DynamicResource`, поэтому переключение темы обновляет окно без перезапуска.

## Persistence

`FocusGuardStore` сериализует `FocusGuardState` в `focusguard-state.json`. Перед заменой файла текущая версия копируется в `focusguard-state.backup.json`. Новая запись сначала попадает во временный файл, затем заменяет основное состояние.

Состояние содержит дневной план, напоминания, профили, активную сессию, историю и настройки. Восстановление backup сохраняет текущий файл в `focusguard-state.json.before-restore`, после чего загружает резервную копию.

Если основной JSON повреждён, store переносит его в `focusguard-state.json.corrupt-*` и восстанавливает backup. При отсутствии backup создаётся состояние из seed-плана.

Пути можно переопределить переменной окружения `FOCUSGUARD_DATA_DIRECTORY`. Это используется UI smoke-check и не меняет обычный production-путь.

## Поток загрузки данных

1. WPF создаёт `MainViewModel`.
2. `MainWindow` после загрузки вызывает `InitializeAsync`.
3. `TodayPageViewModel` передаёт запрос в `LocalPlanReader`.
4. `LocalPlanReader` десериализует `Data/today.json` через `System.Text.Json`.
5. Валидация проверяет дневную цель, диапазон выполненных минут и наличие коллекций.
6. View model публикует данные или понятное состояние ошибки.
7. Повторное нажатие «Обновить» перечитывает локальное состояние.

Файл читается асинхронно и не блокирует UI-поток. Сессия фокуса обновляет только представление через `DispatcherTimer`.

## Доменная модель фокуса

`FocusSession` находится в `FocusGuard.Core/Models/FocusSession.cs`. Сессия является immutable record, а каждый переход возвращает новое состояние.

Состояния:

- `Planned` означает, что сессия создана, но не запущена.
- `Running` означает, что отсчёт идёт по `TargetEndAt`.
- `Paused` означает, что остаток зафиксирован в момент `PausedAt`.
- `Completed` означает ручное или автоматическое завершение.
- `Cancelled` зарезервировано для следующего сценария отмены.

`Start` создаёт целевое окончание как `StartedAt + PlannedDuration`. `Pause` запоминает момент паузы. `Resume` переносит `TargetEndAt` на длительность паузы. `Advance` проверяет целевое время и завершает сессию ровно в `TargetEndAt`, даже если UI получил тик позже.

WPF `FocusPageViewModel` использует `DispatcherTimer` с интервалом 250 мс только для обновления представления. Таймер не уменьшает счётчик вручную. Остаток каждый раз рассчитывается от целевого времени доменной моделью.

В версии 0.2.0 активная сессия сохраняется в `FocusGuardStore` и восстанавливается при запуске. SQLite пока не нужен, потому что JSON-хранилище покрывает локальный сценарий и сохраняет читаемую резервную копию.

## Windows integration

`WindowsIntegrationService` использует `NotifyIcon` для tray, `RegisterHotKey` для `Ctrl+Alt+F` и balloon notifications для завершения фокуса и напоминаний. Автозапуск Windows не включается. Скрытие окна в tray происходит только после минимизации и при включённой настройке.

## Формат локального плана

```json
{
  "date": "2026-12-26",
  "goalMinutes": 240,
  "completedMinutes": 95,
  "note": "Спокойный темп.",
  "blocks": [
    {
      "id": "focus-01",
      "title": "Разобрать входящие задачи",
      "start": "09:30",
      "durationMinutes": 45,
      "status": "completed"
    }
  ],
  "reminders": [
    {
      "id": "reminder-01",
      "title": "Проверить почту после фокуса",
      "time": "12:05",
      "kind": "once"
    }
  ]
}
```

Текущая версия использует `DateOnly` для даты плана и строки для отображаемого времени. Часовые пояса пока не участвуют в расчётах, поскольку приложение не запускает таймер и не вычисляет будущие уведомления.

## Ошибки и восстановление

- Отсутствующий файл показывает сообщение с ожидаемым расположением `Data/today.json`.
- Некорректный JSON показывает сообщение о формате.
- Невалидная цель или выполненное время показывают сообщение из валидатора.
- Ошибка загрузки не стирает файлы и не меняет локальные данные.
- Кнопка «Перечитать» позволяет повторить запрос после исправления файла.
- Необработанная ошибка WPF попадает в пользовательский temp-файл `%TEMP%\\FocusGuard-startup-error.log` и показывает короткое сообщение без стека в интерфейсе.

## Windows API и ограничения

### Подключено сейчас

Версия 0.2.0 использует WPF, `System.Text.Json`, `NotifyIcon`, `RegisterHotKey` и стандартные API .NET для локального persistence. Доступ к сети, реестру и автозапуску отсутствует.

### Планируется позже

- Windows toast notifications через официальный Windows App SDK или совместимый Windows API.
- Системный трей с командами для паузы и открытия окна.
- Автозапуск с явным согласованием пользователя.
- Планировщик, который восстанавливает состояние после сна и блокировки Windows.

Каждое новое разрешение должно появляться в отдельной задаче и иметь отдельный тест. Включение автозапуска и уведомлений не должно происходить во время обычной установки без действия пользователя.

## Сборка и тестирование

```powershell
dotnet restore FocusGuard.sln
dotnet build FocusGuard.sln --configuration Release
dotnet run --project tests/FocusGuard.Tests/FocusGuard.Tests.csproj --configuration Release
dotnet run --project src/FocusGuard/FocusGuard.csproj --configuration Debug
```

MVP не использует внешние NuGet-пакеты. Это уменьшает число зависимостей и делает локальную сборку предсказуемой.


