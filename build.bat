@echo off
cd /d "%~dp0"
echo Building Dertihair (Release)...
dotnet build Dertihair.sln -c Release
if errorlevel 1 (
  echo.
  echo BUILD FAILED. Copy the error text above and send it to the developer.
  pause
  exit /b 1
)
echo.
echo Done! Ready-to-use files are in the "dist" folder:
echo   Dertihair.exe  (launcher - start this one)
echo   Dertihair.exe.config
echo   Dertihair.App.exe
echo Keep these three files together.
pause
