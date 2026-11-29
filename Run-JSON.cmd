@echo off
dotnet run --project "%~dp0Vehicles.WpfApp\Vehicles.WpfApp.csproj" -- --storage=JSON
if errorlevel 1 pause
