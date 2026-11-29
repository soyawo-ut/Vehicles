# Проверка решения

Основа: PR №1, vol3, commit 522c2c938c2f21682c1b494b5be404425844b55e.
Среда проверки: Linux, .NET SDK 10.0.404.

## Выполнено

- dotnet build Vehicles.slnx -m:1: успешно, 0 предупреждений, 0 ошибок.
- dotnet run --project Vehicles.Checks: 39 проверок пройдены.
- git diff --check: замечаний нет.

Лог автоматических проверок приведён ниже.
Сборка включает компиляцию XAML и WPF-проекта с EnableWindowsTargeting.
Она не заменяет проверку работающего окна.

## Не проверено выполнением

- Работа окна WPF и привязок на Windows.
- Создание базы SQL Server LocalDB, SQL-транзакции и восстановление из реальной базы.
- Закрытие и повторный запуск GUI для демонстрации.

Для этих проверок использовать README.md и DEMO_ET.md на Windows.
SQL-код скомпилирован; успешное выполнение SQL здесь не заявляется.

```text
PASS: JsonWorldStorage: exact state round trip
PASS: JsonWorldStorage: runtime subtype
PASS: JsonWorldStorage: CrazyAction changes restored state
PASS: JsonWorldStorage: only same-group peer reacts once
PASS: JsonWorldStorage: transfer reconnects subscriptions once
PASS: JsonWorldStorage: cancelled save fails
PASS: JsonWorldStorage: cancelled save preserves file
PASS: JsonWorldStorage: malformed file rejected
PASS: JsonWorldStorage: missing file rejected
PASS: XmlWorldStorage: exact state round trip
PASS: XmlWorldStorage: runtime subtype
PASS: XmlWorldStorage: CrazyAction changes restored state
PASS: XmlWorldStorage: only same-group peer reacts once
PASS: XmlWorldStorage: transfer reconnects subscriptions once
PASS: XmlWorldStorage: cancelled save fails
PASS: XmlWorldStorage: cancelled save preserves file
PASS: XmlWorldStorage: malformed file rejected
PASS: XmlWorldStorage: missing file rejected
PASS: validation: version
PASS: validation: duplicate ID
PASS: validation: empty ID
PASS: validation: unknown type
PASS: validation: unknown group
PASS: validation: negative state
PASS: validation: nonfinite state
PASS: validation: empty name
PASS: validation: null list
PASS: validation: null item
PASS: ViewModel command completes
PASS: ViewModel: load restores ID
PASS: ViewModel: independent garage selections
PASS: ViewModel command completes
PASS: ViewModel: invalid DTO preserves exact live world
PASS: ViewModel: understandable load failure
PASS: ViewModel command completes
PASS: ViewModel: I/O failure preserves world
PASS: ViewModel: world still usable after failed load
PASS: ViewModel command completes
PASS: ViewModel: old-world subscriptions disposed

39 checks passed.
```
