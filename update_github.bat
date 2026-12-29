@echo off
echo Syncing HAPSync to GitHub...
git add -A
git commit -m "Add HAP load importer, mechanical auto-fixes, ASHRAE defaults, and updated docs"
git push origin main
echo.
echo Done! Please press any key to exit.
pause
