#!/usr/bin/env bash
# 失落灵关 · 游戏设计工作台 —— Linux / macOS 启动脚本
# 只使用本机 Node.js，不联网下载任何运行期资源。

set -euo pipefail
cd "$(dirname "$0")"

if ! command -v node >/dev/null 2>&1; then
  echo "[错误] 没有找到 Node.js。请先安装 Node.js 18 或更高版本。" >&2
  exit 1
fi

echo "[1/4] Node.js $(node -v)"

if [ ! -d node_modules ]; then
  echo "[2/4] 首次运行，正在安装依赖..."
  npm install
else
  echo "[2/4] 依赖已就绪"
fi

if [ ! -f dist/index.html ]; then
  echo "[3/4] 正在构建生产版本..."
  npm run build
else
  echo "[3/4] 已存在构建产物"
fi

echo "[4/4] 启动本地服务：http://127.0.0.1:4173/"
exec npm run preview
