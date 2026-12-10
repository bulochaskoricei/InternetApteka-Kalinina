@echo off
chcp 65001 >nul
if exist "%~dp0Готовое приложение\InternetApteka.exe" (
  start "" "%~dp0Готовое приложение\InternetApteka.exe"
) else if exist "%~dp0bin\Release\net8.0-windows\InternetApteka.exe" (
  start "" "%~dp0bin\Release\net8.0-windows\InternetApteka.exe"
) else (
  echo Build the project first: dotnet build InternetApteka.sln -c Release
  pause
)
