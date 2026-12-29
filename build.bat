@echo off
rem Builds PawsOff.exe with the C# compiler that ships with Windows. No SDK needed.
setlocal
set "RESULT=1"
pushd "%~dp0"
set "CSC=%WINDIR%/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%/Microsoft.NET/Framework/v4.0.30319/csc.exe"
if not exist "%CSC%" goto nocompiler
if not exist "src/PawsOff.cs" goto nosource
"%CSC%" /nologo /codepage:65001 /optimize+ /target:winexe /out:PawsOff.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "src/PawsOff.cs"
if errorlevel 1 goto failed
set "RESULT=0"
echo PawsOff.exe is ready.
echo   PawsOff.exe            lock, asks for a password on first run
echo   PawsOff.exe /camera    take a test photo
echo   PawsOff.exe /password  change the password
goto end
:nocompiler
echo C# compiler not found - "%CSC%"
goto end
:nosource
echo src/PawsOff.cs not found in "%CD%"
goto end
:failed
echo Build failed. See the errors above.
:end
popd
if not defined CI pause
exit /b %RESULT%
