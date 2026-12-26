# Сборка установщика FocusGuard

## Portable ZIP

Из корня проекта:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package.ps1
```

Артефакт появится по пути `release/Tesselware-FocusGuard-0.1.0-win-x64.zip`.

По умолчанию ZIP использует framework-dependent публикацию. Для запуска требуется .NET 8 Desktop Runtime. Self-contained вариант можно собрать так:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package.ps1 -SelfContained
```

## Inno Setup

Исходник установщика находится в `installer/FocusGuard.iss`.

Если Inno Setup 6 установлен и `ISCC.exe` доступен в PATH, команда создаст setup-файл:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -Package
```

Установка выполняется в профиль текущего пользователя:

```text
%LOCALAPPDATA%\Programs\Tesselware\FocusGuard
```

Установщик не требует прав администратора, не включает автозапуск и не меняет системные настройки. Удаление выполняется стандартным деинсталлятором Windows из раздела «Приложения».

Если компилятор Inno Setup отсутствует, скрипт создаёт portable ZIP и оставляет `.iss` без ошибки. Системная установка Inno Setup в этом проекте не выполняется автоматически.
