@echo off
SET GIT_MERGE_AUTOEDIT=no

rem echo.
rem echo git stash push -u -m "Subtree Pull Temp"
rem git stash push -u -m "Subtree Pull Temp"

for /f "delims=" %%r in (subtree-repos.txt) do (
    echo.
    echo Pulling repository: %%r
    echo git subtree pull --prefix src/%%r https://github.com/TSSArt/%%r main --squash
    git subtree pull --prefix src/%%r https://github.com/TSSArt/%%r main --squash
)

rem echo.
rem echo git stash pop
rem git stash pop
