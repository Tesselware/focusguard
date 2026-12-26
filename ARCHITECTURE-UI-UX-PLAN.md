# Tesselware FocusGuard

Актуальная реализация проекта находится в `src/FocusGuard` и собрана на WPF и .NET 8. Решения по архитектуре, UX и безопасности вынесены в отдельные документы.

- [Архитектура](docs/architecture.md)
- [UI/UX](docs/ux-ui.md)
- [Модель угроз](docs/threat-model.md)
- [Roadmap](ROADMAP.md)
- [README и запуск](README.md)

Корневой файл сохранён как индекс проекта. WinUI 3 не используется в MVP, потому что Windows App SDK workload отсутствует в рабочей среде.
