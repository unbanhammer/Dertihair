@echo off
cd /d "%~dp0"
echo Building Anushair (Release)...
dotnet build Anushair.sln -c Release
if errorlevel 1 (
  echo.
  echo BUILD FAILED. Copy the error text above and send it to the developer.
  pause
  exit /b 1
)
echo.
echo Done! Ready-to-use files are in the "dist" folder:
echo   Anushair.exe  (launcher - start this one)
echo   Anushair.exe.config
echo   Anushair.App.exe
echo Keep these three files together.
pause
