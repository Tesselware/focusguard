# Сборка установщика FocusGuard

## Portable ZIP

Из корня проекта:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package.ps1
```

Артефакт появится по пути `release/Tesselware-FocusGuard-0.2.0-win-x64.zip`.

По умолчанию ZIP использует framework-dependent публикацию. Для запуска требуется .NET 8 Desktop Runtime. Self-contained вариант можно собрать так:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package.ps1 -SelfContained
```

## Installer EXE

Воспроизводимый self-contained installer собирается без Inno Setup:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -Package
```

EXE появляется в `release/installer/Tesselware-FocusGuard-0.2.0-setup.exe`. Он устанавливает приложение в `%LOCALAPPDATA%\\Programs\\Tesselware\\FocusGuard`, не запрашивает права администратора и запускает приложение после установки.

## Inno Setup source

Исходник установщика находится в `installer/FocusGuard.iss`.

Если Inno Setup 6 установлен и `ISCC.exe` доступен в PATH, та же команда дополнительно создаст setup-файл Inno Setup:

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1 -Package
```

Установка выполняется в профиль текущего пользователя:

```text
%LOCALAPPDATA%\Programs\Tesselware\FocusGuard
```

Установщик не требует прав администратора, не включает автозапуск и не меняет системные настройки. Для удаления нужно закрыть FocusGuard и удалить каталог `%LOCALAPPDATA%\\Programs\\Tesselware\\FocusGuard`.

Если компилятор Inno Setup отсутствует, встроенный installer EXE всё равно создаётся, а `.iss` остаётся исходником. Системная установка Inno Setup в этом проекте не выполняется автоматически.

