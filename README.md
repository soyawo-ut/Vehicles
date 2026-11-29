# Vehicles — Lecture 06

Основа: `soyawo-ut/Vehicles`, PR №1, ветка `vol3`, коммит
`522c2c938c2f21682c1b494b5be404425844b55e`.

Проект продолжает Vehicles: Car, Boat, AmphibiousCar, два гаража, Move,
сигналы при добавлении, мигание при удалении и расчёты Sequential / Parallel / Tühista.
В исходном PR не было MVVM, Repository<T> и CrazyAction — здесь они добавлены.

## Запуск на Windows

1. Установить .NET 10 SDK и средства разработки WPF в Visual Studio с поддержкой .NET 10.
2. Распаковать весь архив. Открыть `Vehicles.slnx`.
3. Назначить `Vehicles.WpfApp` запускаемым проектом и запустить. NuGet восстановит зависимости.
4. По умолчанию выбран JSON. Для другого режима изменить `Storage` в
   `Vehicles.WpfApp/appsettings.json` на `XML` или `LocalDB` и перезапустить.

Альтернатива без открытия IDE: `Run-JSON.cmd`, `Run-XML.cmd`, `Run-LocalDB.cmd`.
Эти скрипты запускают `dotnet run` с аргументом `--storage=...`.
Аргумент запуска имеет приоритет над appsettings.json.

Верхняя строка окна показывает фактически выбранную через DI реализацию.
`Save world` и `Load world` работают с ней. `Export JSON` и `Export XML`
сохраняют текущий мир в оба файловых формата независимо от основного режима.
Для загрузки XML нужно запустить XML-режим, для JSON — JSON-режим.

## LocalDB: подготовка один раз

1. В Visual Studio Installer установить компонент **SQL Server Express LocalDB**.
2. В терминале Windows выполнить:

```powershell
sqllocaldb info
sqllocaldb info MSSQLLocalDB
sqllocaldb start MSSQLLocalDB
```

Если экземпляра MSSQLLocalDB нет, создать: `sqllocaldb create MSSQLLocalDB`.
Если команда не найдена, проверить установку LocalDB и PATH.

3. В Visual Studio открыть **View → SQL Server Object Explorer**.
   Подключиться к `(localdb)\MSSQLLocalDB` с Windows Authentication.
4. Открыть **New Query** на этом сервере, вставить весь `Data/Setup.sql` и выполнить.
   Скрипт создаёт базу `VehiclesWorld` и таблицы `WorldInfo`, `Groups`, `Vehicles`.
   Повторный запуск не удаляет существующие таблицы или записи.
5. Проверить ConnectionString в `Vehicles.WpfApp/appsettings.json`:

```text
Server=(localdb)\MSSQLLocalDB;Database=VehiclesWorld;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=15;
```

В JSON обратный слеш записывается дважды. Если экземпляр называется иначе,
заменить его имя в ConnectionString и подключиться к нему при выполнении SQL-скрипта.
6. Запустить `Run-LocalDB.cmd`. Добавить транспорт, изменить пробег и гараж.
   Нажать `Save world`, закрыть окно,
   снова запустить этот режим и нажать `Load world`.

В базе хранится **один снимок мира**. Следующее Save world заменяет снимок целиком
в транзакции. Экспорт JSON/XML также доступен в LocalDB-режиме: можно сравнить
состояние базы и файлов. Load до первого Save сообщает, что сохранённого мира нет.

## Что хранится

- Версия формата: 1.
- Группы `cars` / Car garage и `boats` / Boat garage.
- Для каждого транспорта: Guid ID, Type, Make, Model, Odometer и GroupId.
- Отображаемое имя вычисляется как Make + Model; отдельных изменяемых полей имени нет.
- Порядок транспорта внутри гаража сохраняется, в SQL для этого есть SortOrder.
- Журнал, команды, окна, вычислительные отчёты и подписки на события не сериализуются.

`Change garage` переносит выбранный транспорт в другой гараж. Гаражи — группы,
поэтому перенос доступен для всех трёх типов. `CrazyAction` добавляет инициатору
1 км. Другие участники того же гаража реагируют: Boat подаёт Signal,
Car и AmphibiousCar вызывают BlinkLights. Другой гараж не реагирует.
Это новые правила поведения, добавленные для задания; в исходном PR CrazyAction нет.

## Архитектура и краткое объяснение кода

| Файл | Назначение |
|---|---|
| Vehicles.Core/Vehicle.cs | Постоянный ID, пробег, уведомление UI и событие CrazyActionPerformed |
| Vehicles.Core/Repository.cs | Repository<T>, наблюдаемая коллекция и события добавления/удаления |
| Vehicles.Core/World.cs | Два репозитория, перенос и подписки на реакции |
| Vehicles.Core/Storage/WorldDto.cs | Данные без UI, проверка формата и восстановление реальных типов |
| Vehicles.Core/Storage/IWorldStorage.cs | Общий SaveAsync / LoadAsync |
| Vehicles.Core/Storage/FileStorage.cs | System.Text.Json, XmlSerializer и запись через временный файл |
| Vehicles.Storage/SqlWorldStorage.cs | ADO.NET, параметры, транзакции и связанные таблицы |
| Vehicles.WpfApp/ViewModels/MainViewModel.cs | Команды, выбор, IsBusy, ошибки, замена мира и расчёты |
| Vehicles.WpfApp/Services/WorldFileExport.cs | Экспорт текущего снимка в любой из двух файловых форматов |
| Vehicles.WpfApp/App.xaml.cs | Регистрация IWorldStorage и построение зависимостей через DI |
| Vehicles.WpfApp/MainWindow.xaml | Привязки интерфейса к ViewModel |
| Data/Setup.sql | Создание LocalDB-базы и таблиц |

При загрузке сначала читается DTO, затем проверяются версия, типы, ID,
названия, конечность и диапазон пробега, ссылки на группы. Только после создания
полного нового World заменяется текущий мир. Старые подписки освобождаются.
При ошибке исходные объекты и коллекции остаются на месте, сообщение выводится
в строке состояния и журнале. Полное исключение отправляется в Trace.

На время I/O и вычислений редактирование отключается. Для расчётов доступна отмена.
Выход блокируется до завершения операции, чтобы не прервать сохранение.
SQL-сохранение использует одну транзакцию для метаданных, групп и транспорта;
SQL-загрузка читает согласованный снимок в транзакции.

## Проверки

```powershell
dotnet build Vehicles.slnx
dotnet run --project Vehicles.Checks
```

Консольные проверки охватывают JSON/XML round trip, ID и конкретные типы,
CrazyAction и перенос групп, отмену записи, неправильные данные и сохранение
текущего мира при ошибке загрузки в ViewModel. Это самостоятельный проверочный
проект без стороннего тестового фреймворка.

Сборка выполняется и в Linux благодаря EnableWindowsTargeting; запуск самого
окна WPF и SQL Server LocalDB требует Windows. Результат проверки в этой работе
указан в `VALIDATION.md`. Инструкция демонстрации преподавателю — `DEMO_ET.md`.
