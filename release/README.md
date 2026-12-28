# Release artifacts

Релиз FocusGuard 0.2.0 собирается в Windows CI и локально.

## Файлы

- `Tesselware-FocusGuard-0.2.0-win-x64.zip` — portable публикация.
- `Tesselware-FocusGuard-0.2.0-setup.exe` — встроенный per-user installer.
- Inno Setup EXE создаётся дополнительно, если `ISCC.exe` доступен.

## Локальная сборка

```powershell
powershell -ExecutionPolicy Bypass -File scripts/package.ps1
powershell -ExecutionPolicy Bypass -File scripts/build-installer.ps1
```

ZIP не требует установки и распаковывается в любую папку, но framework-dependent вариант требует .NET 8 Desktop Runtime. Self-contained публикация доступна параметром `-SelfContained`.

Installer использует пользовательский каталог `%LOCALAPPDATA%\Programs\Tesselware\FocusGuard`, не запрашивает права администратора и не включает автозапуск. Для удаления нужно закрыть приложение и удалить этот каталог.

