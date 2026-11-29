# Проверка решения — Lecture 07

Основа: ветка homework-06, commit c02f7e0. Проверено 29.11.2026 на Windows в Visual Studio, .NET 10.

## Выполнено

- Сборка решения `Vehicles.slnx` (5 проектов): без ошибок.
- `Vehicles.Checks` (Ctrl+F5, то же что `dotnet run --project Vehicles.Checks`): **73 проверки пройдены**, код завершения 0.

| Группа | Что проверяется |
|---|---|
| Файлы JSON и XML | точное сохранение и загрузка: ID, конкретные типы, пробег, гаражи; реакции CrazyAction после загрузки; отмена записи не портит файл; битые и отсутствующие файлы отклоняются |
| Проверка формата | версия, повторный и пустой ID, неизвестный тип и гараж, отрицательный и нечисловой пробег, пустое имя, пустые списки |
| Домен (DDD) | `VehicleName` равен по содержимому; две машины с одним именем — разные сущности; правило гаражей при Add, Transfer и загрузке; гаражи меняются только через `World`; `VehicleFactory` |
| Контракт хранения | `FileWorldStorage` сохраняет и загружает через `IWorldStorage`; закрытый диалог отменяет операцию |
| ViewModel | загрузка восстанавливает ID; ошибка загрузки не меняет текущий мир; сообщение правила гаражей; отменённое сохранение не считается ошибкой; нет зависимостей от SQL, EF, DTO и диалогов |
| DI | `--storage=EF` → `EfWorldStorage`; `ADO` и `LocalDB` → `SqlWorldStorage`; `JSON` → `FileWorldStorage` |
| EF Core | TPH: вся иерархия в таблице `Vehicles` с колонкой `Type`; `GroupId` — shadow-ключ на `Groups`; `OfType<Boat>()` даёт фильтр по `Type` в SQL; две миграции по порядку; снимок миграций совпадает с моделью |

Конец вывода:

```text
PASS: DI: --storage=EF -> EfWorldStorage
PASS: DI: --storage=ADO -> SqlWorldStorage
PASS: DI: --storage=LocalDB -> SqlWorldStorage
PASS: DI: --storage=JSON -> FileWorldStorage
PASS: EF: TPH maps the whole hierarchy to Vehicles with a Type discriminator
PASS: EF: garage membership is a shadow foreign key to Groups
PASS: EF: OfType<Boat>() becomes a Type filter in SQL
PASS: EF: two migrations in order
PASS: EF: the migrations snapshot matches the model
(LocalDB round trip skipped: run with --localdb on Windows.)

73 checks passed.
```

## Ещё не выполнено

- `Setup-LocalDB.cmd` (`dotnet ef database update`) и демонстрация по `DEMO_ET.md`.
- `dotnet run --project Vehicles.Checks -- --localdb`: сохранение и загрузка во временной базе LocalDB,
  EF ↔ ADO.NET; ожидается 78 проверок.
