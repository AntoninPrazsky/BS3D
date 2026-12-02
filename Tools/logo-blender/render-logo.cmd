@echo off
rem Builds the logo's Blender scene with build_logo.py and renders it. With no arguments: the scene and a 2048 px
rem still, both into out\ beside this file. With arguments: exactly what they say, e.g.
rem   render-logo.cmd --render out\logo-4096.png --width 4096
rem   render-logo.cmd --movie out\logo.mp4 --width 1920 --backdrop 1 --glow 0.6
rem The arguments are listed in README.md. Blender 4.2 LTS is the version this was made and checked with, so it is
rem the one looked for first; failing that, a blender.exe on the PATH.
setlocal
set "BLENDER=%ProgramFiles%\Blender Foundation\Blender 4.2\blender.exe"
if not exist "%BLENDER%" set "BLENDER="
for /f "delims=" %%B in ('where blender 2^>nul') do if not defined BLENDER set "BLENDER=%%B"
if not defined BLENDER echo Blender was not found: install Blender 4.2 LTS, or put a blender.exe on the PATH.
if not defined BLENDER exit /b 1
set ARGS=%*
if "%~1"=="" set ARGS=--blend "%~dp0out\bs3d-logo.blend" --render "%~dp0out\bs3d-logo-2048.png"
"%BLENDER%" --background --factory-startup --python "%~dp0build_logo.py" -- %ARGS%
