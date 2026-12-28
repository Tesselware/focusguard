# Tesselware FocusGuard
[Product page](https://tesselware.github.io/site/apps/focusguard/) · [Latest release](https://github.com/Tesselware/focusguard/releases/latest) · [Actions](https://github.com/Tesselware/focusguard/actions)


FocusGuard. Локальный планировщик фокуса для Windows. Он помогает увидеть план на сегодня и ближайшие напоминания в спокойном Fluent-интерфейсе.

Бренд проекта: Tesselware Labs. Теглайн бренда: `Open-source tools for a calmer Windows.`
Версия MVP: `0.1.0`.

## Что есть в MVP

- WPF-приложение на .NET 8.
- Русский главный экран «Сегодня».
- Чтение локального плана из `Data/today.json`.
- Прогресс дневной цели, блоки фокуса и ближайшие напоминания.
- Навигация по разделам «Сегодня», «Фокус», «Напоминания» и «Настройки».
- Светлая и тёмная тема.
- Явные состояния загрузки, ошибки и пустого плана.
- Рабочая сессия фокуса с целевым временем, паузой и завершением.
- Безопасный локальный режим без сетевых запросов.

## Требования

- Windows 10 или Windows 11.
- .NET 8 SDK.
- PowerShell для команд из этого файла.

WinUI 3 в среде не установлен, поэтому MVP собран на WPF. Внешние NuGet-пакеты не нужны.

## Запуск

Из корня проекта выполните:

```powershell
dotnet restore FocusGuard.sln
dotnet build FocusGuard.sln --configuration Debug
dotnet run --project src/FocusGuard/FocusGuard.csproj --configuration Debug
```

После запуска откроется окно FocusGuard. План берётся из файла `src/FocusGuard/Data/today.json`. При запуске через `dotnet run` файл копируется в выходной каталог приложения.

## Тесты

Тесты сделаны как консольный проект без внешнего test runner. Команда возвращает код 0 только при успешном прохождении всех проверок.

```powershell
dotnet run --project tests/FocusGuard.Tests/FocusGuard.Tests.csproj --configuration Debug
```

Проверяются загрузка валидного плана, обработка отсутствующего файла и отклонение нулевой дневной цели.

Дополнительно проверяются запуск сессии, расчёт остатка по целевому времени, пауза, продолжение, автоматическое завершение и недопустимые переходы.

Совместимость solution с командой `dotnet test` также проверяется в CI. Assertions текущего MVP запускаются через консольный runner без внешних NuGet-пакетов.

## Сборка Release

```powershell
dotnet restore FocusGuard.sln
dotnet build FocusGuard.sln --configuration Release
dotnet run --project tests/FocusGuard.Tests/FocusGuard.Tests.csproj --configuration Release
```

Собранный executable находится в `src/FocusGuard/bin/Release/net8.0-windows/`.

## Локальный план

`Data/today.json` содержит локальный read-only источник. Приложение не изменяет файл. Если файл отсутствует или содержит ошибку, UI показывает сообщение и оставляет возможность перечитать его после исправления.

Минимальная схема и правила валидации описаны в [docs/architecture.md](docs/architecture.md).

## Структура проекта

```text
src/FocusGuard.Core       модели и read-only загрузчик JSON
src/FocusGuard             WPF UI, view models, темы и пример данных
tests/FocusGuard.Tests     автономные проверки Core
docs                       архитектура, UX и модель угроз
.github/workflows          CI-заготовка для Windows runner
```

## Ограничения текущей версии

Текущая сессия сохраняется локально в `%LOCALAPPDATA%\\Tesselware\\FocusGuard\\focus-session.json` и восстанавливается после перезапуска.
- Системные уведомления и системный трей не подключены.
План и напоминания читаются из `Data/today.json`, а активная фокус-сессия сохраняется автоматически.
- Синхронизация, аккаунты и сеть отсутствуют.
- Строки интерфейса пока находятся в XAML и view model. Ресурсы `ru` и `en` появятся до добавления английского режима.
- Подписанный установщик ещё не собирается.

Подробный план этапов находится в [ROADMAP.md](ROADMAP.md).

Фактические результаты визуальной проверки находятся в [docs/visual-qa.md](docs/visual-qa.md).

## Безопасность MVP

Приложение читает локальный файл, не отправляет его в сеть и не меняет системные настройки. Границы безопасности и будущие требования описаны в [docs/threat-model.md](docs/threat-model.md).

## Публикация и установка

Portable ZIP можно создать так:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package.ps1
```

Артефакт появится в `release/Tesselware-FocusGuard-0.1.0-win-x64.zip`. Исходник Inno Setup находится в `installer/FocusGuard.iss`. Подробности описаны в [installer/README.md](installer/README.md) и [release/README.md](release/README.md).

Политика приватности MVP находится в [docs/privacy.md](docs/privacy.md). Лицензия проекта: [MIT](LICENSE).




