<p align="center">
  <img src="https://raw.githubusercontent.com/Tesselware/.github/main/assets/tesselware-mark.svg" width="72" alt="Tesselware" />
</p>
# Tesselware FocusGuard
[Product page](https://tesselware.github.io/site/apps/focusguard/) · [Latest release](https://github.com/Tesselware/focusguard/releases/latest) · [Actions](https://github.com/Tesselware/focusguard/actions)


FocusGuard. Локальный планировщик фокуса для Windows. Он помогает увидеть план на сегодня и ближайшие напоминания в спокойном Fluent-интерфейсе.

Бренд проекта: Tesselware Labs. Теглайн бренда: `Open-source tools for a calmer Windows.`
Версия MVP: `0.2.0`.

## Что есть в MVP

- WPF-приложение на .NET 8.
- Русский главный экран «Сегодня».
- Чтение локального плана из `Data/today.json`.
- Прогресс дневной цели, блоки фокуса и ближайшие напоминания.
- Создание новых блоков фокуса и напоминаний прямо в приложении.
- Навигация по разделам «Сегодня», «Фокус», «Напоминания» и «Настройки».
- Светлая и тёмная тема.
- Явные состояния загрузки, ошибки и пустого плана.
- Первый запуск с объяснением локального хранения.
- Рабочая сессия фокуса с целевым временем, паузой и завершением.
- Локальное persistence-хранилище с backup и восстановлением.
- Профили фокуса, история и создание напоминаний.
- Windows tray, `Ctrl+Alt+F` и balloon notifications.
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

## Локальное состояние

`Data/today.json` используется как начальный seed. После первого запуска рабочее состояние сохраняется в `%LOCALAPPDATA%\\Tesselware\\FocusGuard`. Приложение создаёт backup перед заменой состояния.

Минимальная схема и правила валидации описаны в [docs/architecture.md](docs/architecture.md).

## Структура проекта

```text
src/FocusGuard.Core       модели, persistence и seed-загрузчик JSON
src/FocusGuard             WPF UI, view models, темы и пример данных
tests/FocusGuard.Tests     автономные проверки Core
docs                       архитектура, UX и модель угроз
installer                  встроенный installer и Inno Setup source
scripts                    publish, packaging и smoke-checks
.github/workflows          CI-заготовка для Windows runner
```

## Ограничения текущей версии

- Официальные Windows Toast notifications ещё не подключены. Используются balloon notifications tray.
- Синхронизация, аккаунты и сеть отсутствуют.
- Строки интерфейса пока находятся в XAML и view model. Ресурсы `ru` и `en` появятся до добавления английского режима.
- Подписанный установщик ещё не собирается.

Подробный план этапов находится в [ROADMAP.md](ROADMAP.md).

Список изменений версии находится в [RELEASE_NOTES.md](RELEASE_NOTES.md).

Фактические результаты визуальной проверки находятся в [docs/visual-qa.md](docs/visual-qa.md).

## Безопасность MVP

Приложение читает локальный файл, не отправляет его в сеть и не меняет системные настройки. Границы безопасности и будущие требования описаны в [docs/threat-model.md](docs/threat-model.md).

## Публикация и установка

Portable ZIP можно создать так:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package.ps1
```

Артефакты появятся в `release/Tesselware-FocusGuard-0.2.0-win-x64.zip` и `release/installer/Tesselware-FocusGuard-0.2.0-setup.exe`. Исходник Inno Setup находится в `installer/FocusGuard.iss`. Подробности описаны в [installer/README.md](installer/README.md) и [release/README.md](release/README.md).

Политика приватности MVP находится в [docs/privacy.md](docs/privacy.md). Лицензия проекта: [MIT](LICENSE).






