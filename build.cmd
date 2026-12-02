@echo off
rem Builds every project, then runs the test runner (exit code = failed tests).
cd /d "%~dp0"
dotnet build ZKidzTrainerHub.sln -c Release -nologo -v q || exit /b 1
dotnet run --project tests\Hub.Tests -c Release --no-build
