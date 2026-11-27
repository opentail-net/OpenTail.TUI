@echo off
rem Pushes one package to nuget.org. Pack first with pack-nuget.ps1, then name the exact file:
rem   publish_nuget.bat artifacts\nuget\OpenTail.TUI.<version>.nupkg
rem The API key comes from NUGET_API_KEY (set it in this window). It is never stored in this file.
rem Pushing is public, so the file is named explicitly and nothing is pushed by default.
if "%~1"=="" (
  echo Usage: publish_nuget.bat PATH-TO-NUPKG
  exit /b 1
)
if "%NUGET_API_KEY%"=="" (
  echo Set NUGET_API_KEY first, for example: set NUGET_API_KEY=...
  exit /b 1
)
dotnet nuget push "%~1" --api-key "%NUGET_API_KEY%" --source https://api.nuget.org/v3/index.json
