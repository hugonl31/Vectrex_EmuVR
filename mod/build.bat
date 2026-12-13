@echo off
rem VectrexStereo.dll (Vectrex for EmuVR, mod 0.41.5) from src\ - the C# compiler of the .NET Framework 4 (part of Windows).
rem Usage:  build.bat "<your EmuVR 1.0.13 folder, with MelonLoader 0.6.1 installed>"
rem Writes bin\VectrexStereo.dll. Only reads the EmuVR folder. See BUILD.md.
setlocal
set EVR=%~1
if "%EVR%"=="" (echo Usage: build.bat "C:\path\to\EmuVR_1.0.13" & exit /b 1)
set M=%EVR%\EmuVR_Data\Managed
set ML=%EVR%\MelonLoader\net35
if not exist "%M%\UnityEngine.CoreModule.dll" (echo No EmuVR_Data\Managed in "%EVR%" & exit /b 1)
if not exist "%ML%\MelonLoader.dll" (echo No MelonLoader\net35\MelonLoader.dll in "%EVR%" - install MelonLoader 0.6.1 first & exit /b 1)
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set OUT=%~dp0bin
if not exist "%OUT%" mkdir "%OUT%"
"%CSC%" /nologo /target:library /out:"%OUT%\VectrexStereo.dll" /r:"%ML%\MelonLoader.dll" /r:"%ML%\0Harmony.dll" /r:"%M%\UnityEngine.dll" /r:"%M%\UnityEngine.CoreModule.dll" /r:"%M%\UnityEngine.ImageConversionModule.dll" /r:"%M%\UnityEngine.AssetBundleModule.dll" /r:"%M%\UnityEngine.XRModule.dll" /r:"%M%\UnityEngine.VRModule.dll" /r:"%M%\UnityEngine.PhysicsModule.dll" /r:"%M%\UnityEngine.AudioModule.dll" "%~dp0src\VectrexStereo.cs" "%~dp0src\VectrexOverlays.cs" "%~dp0src\VectrexOverlayTest.cs" "%~dp0src\VectrexLightSurvey.cs" "%~dp0src\VectrexPostProbe.cs" "%~dp0src\VectrexCase.cs" "%~dp0src\GlassCut.cs" "%~dp0src\GlassCutCad.cs" "%~dp0src\VectrexCadTest.cs" "%~dp0src\VectrexMass.cs" "%~dp0src\VectrexMatte.cs" "%~dp0src\VectrexRaw.cs" "%~dp0src\VectrexBand.cs" "%~dp0src\VectrexMask.cs" "%~dp0src\VectrexAbs.cs" "%~dp0src\VectrexInner.cs" "%~dp0src\VectrexPlug.cs" "%~dp0src\VectrexMotor.cs" "%~dp0src\VectrexGlass.cs" "%~dp0src\VectrexHold.cs" "%~dp0src\VectrexPeelBake.cs" "%~dp0src\VectrexWear.cs" "%~dp0src\VectrexReflOcc.cs" "%~dp0src\VectrexBay.cs" "%~dp0src\VectrexAutoPlug.cs" "%~dp0src\VectrexOverlayRefresh.cs" "%~dp0src\VectrexLabelLoading.cs" "%~dp0src\VectrexSystemsOnly.cs" "%~dp0src\VectrexNoVolBar.cs" "%~dp0src\VectrexMenuFace.cs" "%~dp0src\VectrexSpinUp.cs" "%~dp0src\VectrexCableRoute.cs" "%~dp0src\VectrexImagerClean.cs" "%~dp0src\VectrexImagerStart.cs" 
exit /b %ERRORLEVEL%
