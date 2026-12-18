@echo off
REM 失落灵关 · 游戏设计工作台 —— Windows 一键启动
REM 只使用本机 Node.js，不联网下载任何运行期资源。
REM 本文件保持纯 ASCII，避免中文路径在 cmd 下出现编码问题。

setlocal
cd /d "%~dp0"

where node >nul 2>nul
if errorlevel 1 (
  echo [错误] 没有找到 Node.js。请先安装 Node.js 18 或更高版本：https://nodejs.org/
  pause
  exit /b 1
)

for /f "tokens=*" %%v in ('node -v') do set NODE_VERSION=%%v
echo [1/4] Node.js %NODE_VERSION%

if not exist "node_modules" (
  echo [2/4] 首次运行，正在安装依赖...
  call npm install
  if errorlevel 1 (
    echo [错误] 依赖安装失败。
    pause
    exit /b 1
  )
) else (
  echo [2/4] 依赖已就绪
)

if not exist "dist\index.html" (
  echo [3/4] 正在构建生产版本...
  call npm run build
  if errorlevel 1 (
    echo [错误] 构建失败。
    pause
    exit /b 1
  )
) else (
  echo [3/4] 已存在构建产物
)

echo [4/4] 启动本地服务：http://127.0.0.1:4173/
start "" "http://127.0.0.1:4173/"
call npm run preview

endlocal
