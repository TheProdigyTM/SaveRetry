@echo off
cd /d "%~dp0"
echo Building SaveRetry. This does not touch your SPT folder.
dotnet build src\SaveRetry.csproj -c Release
if errorlevel 1 goto fail
if not exist "READY-TO-INSTALL\SaveRetry" mkdir "READY-TO-INSTALL\SaveRetry"
copy /y "src\bin\Release\SaveRetry\SaveRetry.dll" "READY-TO-INSTALL\SaveRetry\SaveRetry.dll"
if errorlevel 1 goto fail
if not exist "release" mkdir "release"
powershell -NoProfile -Command "$t=Join-Path $env:TEMP 'SaveRetry-pkg'; if(Test-Path $t){Remove-Item $t -Recurse -Force}; $d=Join-Path $t 'SPT_Runtime\user\mods\SaveRetry'; New-Item -ItemType Directory -Path $d -Force | Out-Null; Copy-Item 'READY-TO-INSTALL\SaveRetry\SaveRetry.dll' $d; Compress-Archive -Path (Join-Path $t 'SPT_Runtime') -DestinationPath 'release\SaveRetry-0.1.0.zip' -Force; Remove-Item $t -Recurse -Force"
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
