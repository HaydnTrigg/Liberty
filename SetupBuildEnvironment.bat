mkdir Build
"%ProgramFiles%\CMake\bin\cmake.exe" -S %~dp0 -B Build\windows-msvc-x86-debug --preset "windows-msvc-x86-debug"
"%ProgramFiles%\CMake\bin\cmake.exe" -S %~dp0 -B Build\windows-msvc-x64-debug --preset "windows-msvc-x64-debug"
del /f /q $Liberty.slnx
del /f /q $Liberty-windows-clang-x86-debug.slnx
del /f /q $Liberty-windows-clang-x64-debug.slnx
del /f /q $Liberty-windows-msvc-x86-debug.slnx
mklink $Liberty-windows-msvc-x86-debug.slnx Build\windows-msvc-x86-debug\Liberty.slnx
del /f /q $Liberty-windows-msvc-x64-debug.slnx
mklink $Liberty-windows-msvc-x64-debug.slnx Build\windows-msvc-x64-debug\Liberty.slnx
