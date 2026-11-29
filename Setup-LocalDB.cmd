@echo off
rem Creates or updates the VehiclesUniverse database in LocalDB from the EF Core migrations.
rem The same schema is used by both the EF Core and the ADO.NET storage.
cd /d "%~dp0"
sqllocaldb start MSSQLLocalDB
dotnet tool restore || goto :error
dotnet ef migrations list --project Vehicles.Storage.Ef --startup-project Vehicles.Storage.Ef
dotnet ef database update --project Vehicles.Storage.Ef --startup-project Vehicles.Storage.Ef || goto :error
echo.
echo Database VehiclesUniverse is ready.
pause
exit /b 0
:error
echo.
echo Setup failed. See the message above and README.md.
pause
exit /b 1
