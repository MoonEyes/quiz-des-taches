@echo off
rem Double-clic apres un clone : installe les dependances, compile le mod, l'installe dans le jeu.
rem Optionnel : Installer.bat "D:\chemin\vers\Among Us"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0installateur\tout-installer.ps1" %*
pause
