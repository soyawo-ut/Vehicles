@echo off
dotnet run --project "%~dp0Vehicles.WpfApp\Vehicles.WpfApp.csproj" -- --storage=EF
if errorlevel 1 pause
