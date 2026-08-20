@echo off
setlocal
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
cd /d "%~dp0"
cl /nologo /utf-8 /std:c++17 /EHsc /O2 /W3 /LD LuciaToastListener.cpp /link WindowsApp.lib /OUT:LuciaToastListener.dll
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
echo BUILD OK
