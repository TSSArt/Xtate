@echo off

if #%1==# (
   for /f "delims=" %%r in (subtree-repos.txt) do if not #%%r==# start "%%r - Pushing" "%~f0" %%r
   exit /B 0
)

SET GIT_MERGE_AUTOEDIT=no

echo Pushing repository: %1
echo git subtree push --prefix src/%1 https://github.com/TSSArt/%1 main
git subtree push --prefix src/%1 https://github.com/TSSArt/%1 main
