@echo off
cd /d "%~dp0"
echo Building SaveRetry. This does not touch your SPT folder.
dotnet build src\SaveRetry.csproj -c Release
if errorlevel 1 goto fail
if not exist "READY-TO-INSTALL\SaveRetry" mkdir "READY-TO-INSTALL\SaveRetry"
copy /y "src\bin\Release\SaveRetry\SaveRetry.dll" "READY-TO-INSTALL\SaveRetry\SaveRetry.dll"
if errorlevel 1 goto fail
if not exist "release" mkdir "release"
if exist "release\pkg" rmdir /s /q "release\pkg"
mkdir "release\pkg\SPT_Runtime\user\mods\SaveRetry"
copy /y "READY-TO-INSTALL\SaveRetry\SaveRetry.dll" "release\pkg\SPT_Runtime\user\mods\SaveRetry\" >nul
if exist "release\SaveRetry-0.1.0.zip" del "release\SaveRetry-0.1.0.zip"
tar -a -c -f "release\SaveRetry-0.1.0.zip" -C "release\pkg" SPT_Runtime
rmdir /s /q "release\pkg"
if errorlevel 1 goto fail
echo.
echo DONE: %~dp0READY-TO-INSTALL\SaveRetry\SaveRetry.dll
echo Release zip: %~dp0release\SaveRetry-0.1.0.zip
pause
exit /b
:fail
echo.
echo BUILD FAILED
pause
