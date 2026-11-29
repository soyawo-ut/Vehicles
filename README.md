# Vehicles — Lecture 07: EF Core, SOLID и DDD

Основа: ветка `homework-06` (коммит `c02f7e0`, Lecture 06: JSON, XML, LocalDB и DI).
Эта работа — ветка `homework-07`. Мир прежний: Car, Boat, AmphibiousCar, два гаража,
Move, CrazyAction с реакциями, расчёты Sequential / Parallel / Tühista, MVVM, Repository<T>.

## Задание лекции 07 → где сделано

| Требование | Где в коде |
|---|---|
| EF Core-реализация того же контракта хранения | `Vehicles.Storage.Ef/EfWorldStorage.cs : IWorldStorage` |
| Сохраняются ID, конкретный тип, изменяемые поля и группы | таблица `Vehicles`: `Id`, `Type`, `Odometer`, `GroupId`, `SortOrder` |
| При запуске выбирается EF или ADO.NET через DI | `Vehicles.WpfApp/Services/StorageSetup.cs`, `--storage=EF` / `--storage=ADO` |
| Выбранный маппинг наследования и объяснение | TPH, раздел «Наследование» ниже, `WorldContext.cs` |
| Миграции и инструкция для LocalDB | `Vehicles.Storage.Ef/Migrations/`, `Setup-LocalDB.cmd`, раздел «LocalDB» |
| Мир и членство в группах сохраняются одной операцией | транзакция в `EfWorldStorage.SaveAsync` и `SqlWorldStorage.SaveAsync` |
| При загрузке восстанавливаются типы, хранилища и реакции | `World.Restore` (общий путь для JSON, XML, ADO.NET, EF) |
| Один SOLID-рефакторинг «до / после» | раздел «SOLID» |
| Правило, которое защищает доменный метод | правило гаражей в `World.Add` / `World.Transfer` |
| Entity, value object, граница агрегата | раздел «DDD» |
| ViewModel без SQL, EF-конфигурации и копий правил | `MainViewModel.cs`, плюс проверка в `Vehicles.Checks` |

## Запуск на Windows

1. Установить .NET 10 SDK и Visual Studio с разработкой WPF для .NET 10.
2. Распаковать весь архив и открыть `Vehicles.slnx`. NuGet восстановит пакеты
   (EF Core 10.0.5, Microsoft.Data.SqlClient, DI).
3. Один раз подготовить базу — раздел «LocalDB».
4. Запуск: `Run-EF.cmd`, `Run-ADO.cmd`, `Run-JSON.cmd`, `Run-XML.cmd`
   или F5 у `Vehicles.WpfApp` (режим из `appsettings.json`, по умолчанию `EF`).
   Аргумент `--storage=...` важнее файла настроек. Старое имя `LocalDB` тоже работает и значит ADO.NET.

Верхняя строка окна показывает, что выбрал DI, например `DI: IWorldStorage → EfWorldStorage (EF Core)`.
`Save world` / `Load world` работают с выбранной реализацией. `Export JSON` / `Export XML`
работают в любом режиме.

## LocalDB: подготовка один раз

1. В Visual Studio Installer установить компонент **SQL Server Express LocalDB**. Проверка:

```powershell
sqllocaldb info
sqllocaldb start MSSQLLocalDB
```

   Если экземпляра нет: `sqllocaldb create MSSQLLocalDB`.
2. Дважды нажать `Setup-LocalDB.cmd`. Он выполняет то же, что эти команды из папки решения:

```powershell
dotnet tool restore
dotnet ef migrations list  --project Vehicles.Storage.Ef --startup-project Vehicles.Storage.Ef
dotnet ef database update  --project Vehicles.Storage.Ef --startup-project Vehicles.Storage.Ef
```

   `dotnet tool restore` ставит `dotnet-ef 10.0.5` из `.config/dotnet-tools.json`.
   `database update` создаёт базу `VehiclesUniverse` и применяет обе миграции.
3. Проверка: **View → SQL Server Object Explorer → (localdb)\MSSQLLocalDB → VehiclesUniverse**.
   Таблицы `WorldInfo`, `Groups`, `Vehicles`, `__EFMigrationsHistory`; в `WorldInfo` одна строка (`Id = 1`, `HasSnapshot = 0`).
4. Посмотреть SQL до применения:
   `dotnet ef migrations script --idempotent --project Vehicles.Storage.Ef --startup-project Vehicles.Storage.Ef --output Data/Schema.sql`.
5. Другой сервер или имя базы: поменять `ConnectionString` в `Vehicles.WpfApp/appsettings.json`
   и выполнить `dotnet ef database update ... --connection "Server=...;Database=...;..."`.

Схему теперь создают только миграции: `Data/Setup.sql` из HW06 удалён, ADO.NET работает
с теми же таблицами. Старая база HW06 `VehiclesWorld` не трогается — у новой другое имя.
Load до первого Save сообщает, что сохранённого мира в базе ещё нет.

### Миграции

| Миграция | Что делает |
|---|---|
| `20261129153000_InitialCreate` | `Groups`, `WorldInfo` (+ строка `Id = 1`), `Vehicles`: TPH с колонкой `Type`, FK `GroupId → Groups.Id` (Restrict), уникальный `SortOrder`, CHECK для `Odometer >= 0`, `Type` и `Id` групп |
| `20261129154500_AddSnapshotSavedAt` | `WorldInfo.SavedAtUtc datetime2 NULL`: уже существующая строка остаётся и получает `NULL`; обе реализации заполняют поле при Save |

Порядок работы: меняем модель → `dotnet ef migrations add Имя` → читаем `Up` / `Down` →
`dotnet ef database update`. Меняющийся мир сохраняется через `SaveChanges`, а не новыми миграциями.

## Хранение

Контракт один (`Vehicles.Core/Storage/IWorldStorage.cs`):

```csharp
public interface IWorldStorage
{
    Task SaveAsync(World world, CancellationToken token = default);
    Task<World> LoadAsync(CancellationToken token = default);
}
```

| Режим | Реализация |
|---|---|
| EF Core | `EfWorldStorage` + `WorldContext`, `IDbContextFactory<WorldContext>` (новый контекст на каждую операцию) |
| ADO.NET | `SqlWorldStorage`: свои параметризованные SQL-команды по тем же таблицам |
| JSON / XML | `FileWorldStorage` (спрашивает путь) + формат `JsonWorldFile` / `XmlWorldFile` |

- В базе хранится **один снимок мира**. Save заменяет его целиком в одной транзакции.
  EF: `BeginTransaction` → `ExecuteUpdate` строки `WorldInfo` (она блокирует строку, два Save не смешиваются)
  → `ExecuteDelete` транспорта → группы → `Add` каждого транспорта с `GroupId` и `SortOrder` → `SaveChanges` → `Commit`.
  ADO.NET делает то же самое своими SQL-командами.
- Load читает `WorldInfo`, `Groups`, `Vehicles` в транзакции Serializable, затем `World.Restore`
  заново раскладывает транспорт по гаражам через доменные правила и подключает реакции CrazyAction.
  При любой ошибке текущий мир в окне не меняется.
- Хранится: Guid `Id`, тип, `Make`, `Model`, `Odometer`, гараж, порядок; версия формата 1 и время сохранения.
  Не хранятся журнал, команды, отчёты расчётов и подписки на события.
- EF и ADO.NET используют одну базу: сохранить в EF и загрузить в ADO.NET — тот же мир, и наоборот.
- В Debug-запуске EF пишет выполненный SQL в окно Output Visual Studio (`LogTo`).

## Наследование: выбран TPH

```text
Vehicle (abstract) ─┬─ Car ── AmphibiousCar
                    └─ Boat
```

Таблица `Vehicles` (пример):

| Id | Type | Make | Model | Odometer | GroupId | SortOrder |
|---|---|---|---|---|---|---|
| …1c76 | Car | Honda | crv | 10 | cars | 0 |
| …5bd4 | Boat | boat | one | 0 | boats | 1 |
| …993a | AmphibiousCar | amphi | one | 11 | boats | 2 |

Почему TPH (Table Per Hierarchy):

- у Car, Boat и AmphibiousCar нет собственных данных: они отличаются поведением
  (`Drive` / `Swim`, реакция на CrazyAction), поэтому в общей таблице нет пустых NULL-колонок;
- гараж читается одним запросом по одной таблице, без JOIN; внешний ключ `GroupId`
  и уникальный `SortOrder` работают для всех типов сразу;
- колонка `Type` уже была в ADO.NET-схеме HW06, поэтому обе реализации используют одну таблицу.

TPT дал бы таблицы `Cars`, `Boats`, `AmphibiousCars` только с `Id` и JOIN на каждую загрузку
(для AmphibiousCar — три таблицы). TPC скопировал бы `Make`, `Model`, `Odometer`, `GroupId`
в три таблицы, весь мир собирался бы через `UNION ALL`, а один уникальный `SortOrder` на все таблицы не сделать.

При загрузке EF читает `Type` и создаёт нужный класс: `AmphibiousCar` → `new AmphibiousCar(make, model)`.
`db.Vehicles.OfType<Boat>()` превращается в `WHERE [v].[Type] = N'Boat'`.

## SOLID: рефакторинг «до / после»

**До (HW06).** Контракт с путём к файлу и проверка режима во ViewModel:

```csharp
public interface IWorldStorage
{
    Task SaveAsync(WorldDto world, string path, CancellationToken token = default);
    Task<WorldDto> LoadAsync(string path, CancellationToken token = default);
}

// MainViewModel.Save
var path = info.Mode == "LocalDB" ? "" : dialogs.ChooseSave();
if (path is null) return;
await storage.SaveAsync(WorldMapper.Capture(world), path);
```

`SqlWorldStorage` получал `path`, который ему не нужен (**I**). Чтобы добавить EF,
пришлось бы менять `if` во ViewModel, иначе EF-режим открыл бы диалог файла (**O**).
ViewModel знал про режимы, диалоги и DTO (**S**, **D**).

**После (HW07).**

```csharp
public interface IWorldStorage
{
    Task SaveAsync(World world, CancellationToken token = default);
    Task<World> LoadAsync(CancellationToken token = default);
}

// MainViewModel.Save
await storage.SaveAsync(world);

// Путь нужен только файлам: адаптер в WPF-слое
public sealed class FileWorldStorage(IWorldFile file, IFileDialogs dialogs) : IWorldStorage
```

EF Core добавлен без единой правки во ViewModel; режим выбирается только в `StorageSetup` (DI).
Любая реализация `IWorldStorage` подставляется на то же место (**L**): проверки гоняют одинаковый
сценарий через разные хранилища.

Ещё три небольших рефакторинга:

- `VehicleFactory` — одно место знает конкретные типы (раньше `switch` был и во ViewModel, и в `WorldMapper`);
- `VehicleName` — правило имени (1–100 символов) было скопировано во ViewModel и `WorldMapper`, теперь оно только в value object;
- `Repository<T>.Add` / `Remove` стали `internal`: обойти правила `World` вызовом `CarGarage.Add(...)` больше нельзя.

## DDD

| Понятие | В этом проекте |
|---|---|
| Общий язык | «гараж» = `Repository<Vehicle>` внутри `World` (`cars`, `boats`); «Change garage» = `World.Transfer` |
| Entity | `Vehicle` (Car, Boat, AmphibiousCar): личность — `Id`. Два «Honda CR-V» — две разные машины; пробег меняется, `Id` остаётся и после Save/Load |
| Value object | `VehicleName(Make, Model)`: без `Id`, сравнивается по содержимому, неизменяемый, сам проверяет имя |
| Агрегат и корень | `World` (корень) + `CarGarage`, `BoatGarage` и транспорт в них. Граница — то, что сохраняется и загружается одним снимком в одной транзакции; членство в гаражах меняется только через `World.Add` / `Remove` / `Transfer` |
| Инварианты | ID уникален в мире; каждый транспорт стоит ровно в одном гараже; правило гаражей |
| Persistence ignorance | у `Vehicle` нет полей `GroupId` и `SortOrder`: это shadow-свойства EF; `GroupRow` и `WorldInfoRow` — строки хранилища, не домен |

**Правило, которое защищает доменный метод:** в Car garage стоит только то, что умеет ездить
(`IDriveable`), в Boat garage — только то, что умеет плавать (`ISwimmable`). Проверка —
`World.Accepts`, её вызывают `World.Add` и `World.Transfer` до любого изменения. Поэтому правило
одинаково для кнопки Add, кнопки Change garage и загрузки из JSON, XML, ADO.NET и EF
(все они проходят через `World.Restore` → `Add`).

- Car → Change garage: «Honda CR-V cannot swim, so the Boat garage does not accept it.» — ничего не двигается.
- AmphibiousCar умеет и то и другое, поэтому переходит между гаражами.
- `Data/rule-violation.json` (лодка в Car garage) не загружается, текущий мир остаётся.

Это новое поведение по сравнению с HW06, где Change garage работал для любого типа.
`world.json` и `world.xml` из HW06 правилу соответствуют и загружаются как раньше.

## Файлы

| Файл | Назначение |
|---|---|
| `Vehicles.Core/Vehicle.cs`, `Car.cs`, `Boat.cs`, `AmphibiousCar.cs` | Entity и иерархия транспорта |
| `Vehicles.Core/VehicleName.cs` | Value object имени |
| `Vehicles.Core/VehicleFactory.cs` | Создание конкретного типа по имени типа |
| `Vehicles.Core/World.cs` | Корень агрегата: гаражи, правило гаражей, реакции, `Restore` |
| `Vehicles.Core/Repository.cs` | Гараж в памяти (наблюдаемая коллекция) |
| `Vehicles.Core/Storage/IWorldStorage.cs` | Контракт `IWorldStorage` и формат файла `IWorldFile` |
| `Vehicles.Core/Storage/WorldDto.cs`, `WorldFiles.cs` | DTO, проверка формата, JSON и XML |
| `Vehicles.Storage/SqlWorldStorage.cs` | ADO.NET: параметры, транзакции, связанные таблицы |
| `Vehicles.Storage.Ef/WorldContext.cs` | DbContext и Fluent API: TPH, ключи, FK, индексы, CHECK |
| `Vehicles.Storage.Ef/EfWorldStorage.cs` | EF Core-реализация контракта |
| `Vehicles.Storage.Ef/DesignTimeWorldContextFactory.cs` | Контекст для `dotnet ef` без запуска окна |
| `Vehicles.Storage.Ef/EfStorageRegistration.cs` | `AddDbContextFactory` и регистрация EF-хранилища |
| `Vehicles.Storage.Ef/Migrations/` | Две миграции и снимок модели |
| `Vehicles.WpfApp/Services/StorageSetup.cs` | Выбор режима и регистрация в DI |
| `Vehicles.WpfApp/Services/FileWorldStorage.cs` | Адаптер «формат файла + диалог» |
| `Vehicles.WpfApp/ViewModels/MainViewModel.cs` | Команды, выбор, IsBusy, сообщения |
| `Vehicles.Checks/` | Консольные проверки без стороннего тестового фреймворка |

## Проверки

```powershell
dotnet build Vehicles.slnx
dotnet run --project Vehicles.Checks
dotnet run --project Vehicles.Checks -- --localdb
```

Без аргумента база не нужна: проверяются домен, файлы, ViewModel, выбор реализации через DI
и EF-модель (TPH, shadow FK, SQL фильтра по типу, список миграций, совпадение снимка миграций с моделью).
С `--localdb` создаётся временная база из миграций: EF сохраняет — ADO.NET читает и наоборот,
после чего база удаляется. Что проверено в этой работе, а что нет — `VALIDATION.md`.
Демонстрация преподавателю — `DEMO_ET.md`.

Если проверка «EF: the migrations snapshot matches the model» не пройдёт, выполнить
`dotnet ef migrations add SyncModel --project Vehicles.Storage.Ef --startup-project Vehicles.Storage.Ef`,
затем `Setup-LocalDB.cmd`.
