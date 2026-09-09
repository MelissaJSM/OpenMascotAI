@echo off
setlocal
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
cd /d "%~dp0"
set UNITY_API=C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Data\PluginAPI
cl /nologo /utf-8 /std:c++17 /EHsc /O2 /W3 /LD /I "%UNITY_API%" OmaDComp.cpp /link d3d11.lib dxgi.lib dcomp.lib user32.lib /OUT:OmaDComp.dll
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
copy /Y OmaDComp.dll ..\..\Assets\Plugins\x86_64\OmaDComp.dll >nul
echo BUILD OK (copied to Assets\Plugins\x86_64)
